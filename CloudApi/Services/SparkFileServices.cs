using System.Security.Cryptography;
using CloudApi.Models;
using Microsoft.Data.Sqlite;

namespace CloudApi.Services;

public sealed class SparkFileException : Exception
{
    public SparkFileException(string message)
        : base(message)
    {
    }
}

public interface IBackupService
{
    Task InitializeAsync();
    Task<UserBackupRecord> UploadAsync(long customerId, string originalFileName, Stream fileStream);
    Task<UserBackupRecord?> GetLatestAsync(long customerId);
    string GetFilePath(UserBackupRecord record);
}

public sealed class BackupService : IBackupService
{
    private readonly string _databasePath;
    private readonly string _directory;
    private readonly long _maxFileSizeBytes;
    private readonly ILogger<BackupService> _logger;

    public BackupService(IWebHostEnvironment environment, IConfiguration configuration, ILogger<BackupService> logger)
    {
        var db = configuration["Releases:DatabasePath"];
        var dbValue = string.IsNullOrWhiteSpace(db) ? "data/cloudapi.db" : db;
        _databasePath = Path.IsPathRooted(dbValue) ? dbValue : Path.Combine(environment.ContentRootPath, dbValue);
        var dir = configuration["Spark:BackupDirectory"];
        var dirValue = string.IsNullOrWhiteSpace(dir) ? "backups" : dir;
        _directory = Path.IsPathRooted(dirValue) ? dirValue : Path.Combine(environment.ContentRootPath, dirValue);
        _maxFileSizeBytes = configuration.GetValue<long>("Spark:BackupMaxFileSizeBytes", 200L * 1024 * 1024);
        _logger = logger;
    }

    public async Task InitializeAsync()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_databasePath)!);
        Directory.CreateDirectory(_directory);
        await using var connection = new SqliteConnection($"Data Source={_databasePath}");
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = """
            CREATE TABLE IF NOT EXISTS UserBackups (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                CustomerId INTEGER NOT NULL,
                OriginalFileName TEXT NOT NULL,
                StoredFileName TEXT NOT NULL,
                FileSize INTEGER NOT NULL,
                Sha256 TEXT NOT NULL,
                CreatedAt TEXT NOT NULL
            );
            CREATE INDEX IF NOT EXISTS IX_UserBackups_Customer ON UserBackups(CustomerId);
            """;
        await command.ExecuteNonQueryAsync();
    }

    public async Task<UserBackupRecord> UploadAsync(long customerId, string originalFileName, Stream fileStream)
    {
        var extension = Path.GetExtension(originalFileName).ToLowerInvariant();
        if (extension != ".zip")
        {
            throw new SparkFileException("备份文件必须是 .zip 格式。");
        }

        var storedFileName = $"{Guid.NewGuid():N}{extension}";
        var storedPath = Path.Combine(_directory, storedFileName);
        await using (var target = File.Create(storedPath))
        {
            await fileStream.CopyToAsync(target);
        }

        var fileInfo = new FileInfo(storedPath);
        if (fileInfo.Length == 0)
        {
            File.Delete(storedPath);
            throw new SparkFileException("备份文件不能为空。");
        }

        if (fileInfo.Length > _maxFileSizeBytes)
        {
            File.Delete(storedPath);
            throw new SparkFileException($"备份文件超过大小上限 {_maxFileSizeBytes / 1024 / 1024} MB。");
        }

        string sha256;
        await using (var input = File.OpenRead(storedPath))
        {
            sha256 = Convert.ToHexString(await SHA256.HashDataAsync(input)).ToLowerInvariant();
        }

        var now = DateTimeOffset.UtcNow;
        var record = new UserBackupRecord
        {
            CustomerId = customerId,
            OriginalFileName = Path.GetFileName(originalFileName),
            StoredFileName = storedFileName,
            FileSize = fileInfo.Length,
            Sha256 = sha256,
            CreatedAt = now,
        };

        // 先插新记录，再删旧记录和旧文件：新记录插失败时新文件要删掉，
        // 旧记录删失败时新备份已经生效，不会丢数据。
        try
        {
            await using var connection = new SqliteConnection($"Data Source={_databasePath}");
            await connection.OpenAsync();
            await using var command = connection.CreateCommand();
            command.CommandText = """
                INSERT INTO UserBackups (CustomerId, OriginalFileName, StoredFileName, FileSize, Sha256, CreatedAt)
                VALUES ($customer, $original, $stored, $size, $sha256, $created);
                SELECT last_insert_rowid();
                """;
            command.Parameters.AddWithValue("$customer", customerId);
            command.Parameters.AddWithValue("$original", record.OriginalFileName);
            command.Parameters.AddWithValue("$stored", storedFileName);
            command.Parameters.AddWithValue("$size", record.FileSize);
            command.Parameters.AddWithValue("$sha256", sha256);
            command.Parameters.AddWithValue("$created", now.ToString("o"));
            record.Id = (long)(await command.ExecuteScalarAsync() ?? 0L);
        }
        catch
        {
            File.Delete(storedPath);
            throw;
        }

        var old = await GetLatestBeforeAsync(customerId, record.Id);
        if (old is not null)
        {
            await using var connection = new SqliteConnection($"Data Source={_databasePath}");
            await connection.OpenAsync();
            await using var command = connection.CreateCommand();
            command.CommandText = "DELETE FROM UserBackups WHERE Id = $id";
            command.Parameters.AddWithValue("$id", old.Id);
            await command.ExecuteNonQueryAsync();
            var oldPath = GetFilePath(old);
            if (File.Exists(oldPath))
            {
                File.Delete(oldPath);
            }
        }

        _logger.LogInformation("用户备份已上传，客户：{CustomerId}，大小：{Size} 字节", customerId, record.FileSize);
        return record;
    }

    private async Task<UserBackupRecord?> GetLatestBeforeAsync(long customerId, long excludeId)
    {
        await using var connection = new SqliteConnection($"Data Source={_databasePath}");
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT * FROM UserBackups
            WHERE CustomerId = $customer AND Id != $exclude
            ORDER BY CreatedAt DESC, Id DESC LIMIT 1
            """;
        command.Parameters.AddWithValue("$customer", customerId);
        command.Parameters.AddWithValue("$exclude", excludeId);
        await using var reader = await command.ExecuteReaderAsync();
        if (!await reader.ReadAsync())
        {
            return null;
        }

        return ReadRecord(reader);
    }

    public async Task<UserBackupRecord?> GetLatestAsync(long customerId)
    {
        await using var connection = new SqliteConnection($"Data Source={_databasePath}");
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT * FROM UserBackups
            WHERE CustomerId = $customer
            ORDER BY CreatedAt DESC, Id DESC LIMIT 1
            """;
        command.Parameters.AddWithValue("$customer", customerId);
        await using var reader = await command.ExecuteReaderAsync();
        if (!await reader.ReadAsync())
        {
            return null;
        }

        return ReadRecord(reader);
    }

    public string GetFilePath(UserBackupRecord record) => Path.Combine(_directory, record.StoredFileName);

    private static UserBackupRecord ReadRecord(SqliteDataReader reader) => new()
    {
        Id = reader.GetInt64(reader.GetOrdinal("Id")),
        CustomerId = reader.GetInt64(reader.GetOrdinal("CustomerId")),
        OriginalFileName = reader.GetString(reader.GetOrdinal("OriginalFileName")),
        StoredFileName = reader.GetString(reader.GetOrdinal("StoredFileName")),
        FileSize = reader.GetInt64(reader.GetOrdinal("FileSize")),
        Sha256 = reader.GetString(reader.GetOrdinal("Sha256")),
        CreatedAt = DateTimeOffset.Parse(reader.GetString(reader.GetOrdinal("CreatedAt"))),
    };
}

public interface IFixtureLibraryService
{
    Task InitializeAsync();
    Task<FixtureLibraryRecord> CreateAsync(CreateFixtureLibraryRequest request, string originalFileName, Stream fileStream);
    Task<FixtureLibraryRecord?> GetLatestPublishedAsync(string libraryCode);
    Task<FixtureLibraryRecord?> GetByIdAsync(long id);
    Task<IReadOnlyList<FixtureLibraryRecord>> ListAsync();
    Task<bool> DeleteAsync(long id);
    string GetFilePath(FixtureLibraryRecord record);
}

public sealed class FixtureLibraryService : IFixtureLibraryService
{
    private readonly string _databasePath;
    private readonly string _directory;
    private readonly ILogger<FixtureLibraryService> _logger;

    public FixtureLibraryService(IWebHostEnvironment environment, IConfiguration configuration, ILogger<FixtureLibraryService> logger)
    {
        var db = configuration["Releases:DatabasePath"];
        var dbValue = string.IsNullOrWhiteSpace(db) ? "data/cloudapi.db" : db;
        _databasePath = Path.IsPathRooted(dbValue) ? dbValue : Path.Combine(environment.ContentRootPath, dbValue);
        var dir = configuration["Spark:FixtureDirectory"];
        var dirValue = string.IsNullOrWhiteSpace(dir) ? "fixture-libraries" : dir;
        _directory = Path.IsPathRooted(dirValue) ? dirValue : Path.Combine(environment.ContentRootPath, dirValue);
        _logger = logger;
    }

    public async Task InitializeAsync()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_databasePath)!);
        Directory.CreateDirectory(_directory);
        await using var connection = new SqliteConnection($"Data Source={_databasePath}");
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = """
            CREATE TABLE IF NOT EXISTS FixtureLibraries (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                LibraryCode TEXT NOT NULL,
                VersionNo INTEGER NOT NULL,
                Status TEXT NOT NULL DEFAULT 'SUCCESS',
                OriginalFileName TEXT NOT NULL,
                StoredFileName TEXT NOT NULL,
                ZipSize INTEGER NOT NULL,
                Sha256 TEXT NOT NULL,
                ProductCount INTEGER NOT NULL DEFAULT 0,
                ImageCount INTEGER NOT NULL DEFAULT 0,
                WarningCount INTEGER NOT NULL DEFAULT 0,
                Remark TEXT NOT NULL DEFAULT '',
                FinishTime TEXT NOT NULL DEFAULT '',
                IsPublished INTEGER NOT NULL DEFAULT 0,
                CreatedAt TEXT NOT NULL,
                UNIQUE(LibraryCode, VersionNo)
            );
            """;
        await command.ExecuteNonQueryAsync();
    }

    public async Task<FixtureLibraryRecord> CreateAsync(CreateFixtureLibraryRequest request, string originalFileName, Stream fileStream)
    {
        var code = (request.LibraryCode ?? "").Trim();
        if (code.Length == 0 || code.Length > 50)
        {
            throw new SparkFileException("灯库编码不能为空，且不能超过 50 个字符。");
        }

        if (request.VersionNo <= 0)
        {
            throw new SparkFileException("灯库版本号必须是正整数。");
        }

        if (Path.GetExtension(originalFileName).ToLowerInvariant() != ".zip")
        {
            throw new SparkFileException("灯库文件必须是 .zip 格式。");
        }

        var storedFileName = $"{Guid.NewGuid():N}.zip";
        var storedPath = Path.Combine(_directory, storedFileName);
        await using (var target = File.Create(storedPath))
        {
            await fileStream.CopyToAsync(target);
        }

        var fileInfo = new FileInfo(storedPath);
        if (fileInfo.Length == 0)
        {
            File.Delete(storedPath);
            throw new SparkFileException("灯库文件不能为空。");
        }

        string sha256;
        await using (var input = File.OpenRead(storedPath))
        {
            sha256 = Convert.ToHexString(await SHA256.HashDataAsync(input)).ToLowerInvariant();
        }

        var record = new FixtureLibraryRecord
        {
            LibraryCode = code,
            VersionNo = request.VersionNo,
            Status = "SUCCESS",
            OriginalFileName = Path.GetFileName(originalFileName),
            StoredFileName = storedFileName,
            ZipSize = fileInfo.Length,
            Sha256 = sha256,
            ProductCount = request.ProductCount,
            ImageCount = request.ImageCount,
            WarningCount = request.WarningCount,
            Remark = request.Remark ?? "",
            FinishTime = request.FinishTime ?? "",
            IsPublished = request.IsPublished,
            CreatedAt = DateTimeOffset.UtcNow,
        };

        try
        {
            await using var connection = new SqliteConnection($"Data Source={_databasePath}");
            await connection.OpenAsync();
            await using var command = connection.CreateCommand();
            command.CommandText = """
                INSERT INTO FixtureLibraries
                    (LibraryCode, VersionNo, Status, OriginalFileName, StoredFileName, ZipSize, Sha256,
                     ProductCount, ImageCount, WarningCount, Remark, FinishTime, IsPublished, CreatedAt)
                VALUES
                    ($code, $version, $status, $original, $stored, $size, $sha256,
                     $products, $images, $warnings, $remark, $finish, $published, $created);
                SELECT last_insert_rowid();
                """;
            command.Parameters.AddWithValue("$code", record.LibraryCode);
            command.Parameters.AddWithValue("$version", record.VersionNo);
            command.Parameters.AddWithValue("$status", record.Status);
            command.Parameters.AddWithValue("$products", record.ProductCount);
            command.Parameters.AddWithValue("$images", record.ImageCount);
            command.Parameters.AddWithValue("$warnings", record.WarningCount);
            command.Parameters.AddWithValue("$remark", record.Remark);
            command.Parameters.AddWithValue("$finish", record.FinishTime);
            command.Parameters.AddWithValue("$published", record.IsPublished ? 1 : 0);
            command.Parameters.AddWithValue("$original", record.OriginalFileName);
            command.Parameters.AddWithValue("$stored", storedFileName);
            command.Parameters.AddWithValue("$size", record.ZipSize);
            command.Parameters.AddWithValue("$sha256", sha256);
            command.Parameters.AddWithValue("$created", record.CreatedAt.ToString("o"));
            record.Id = (long)(await command.ExecuteScalarAsync() ?? 0L);
        }
        catch (SqliteException ex) when (ex.SqliteErrorCode == 19)
        {
            File.Delete(storedPath);
            throw new SparkFileException($"灯库版本已存在：{code} {request.VersionNo}，请换一个版本号再上传。");
        }

        return record;
    }

    public async Task<FixtureLibraryRecord?> GetLatestPublishedAsync(string libraryCode)
    {
        var all = await QueryAsync(
            "SELECT * FROM FixtureLibraries WHERE LibraryCode = $code AND IsPublished = 1 AND Status = 'SUCCESS' ORDER BY VersionNo DESC, Id DESC LIMIT 1",
            ("$code", libraryCode));
        return all.FirstOrDefault();
    }

    public async Task<FixtureLibraryRecord?> GetByIdAsync(long id)
    {
        var all = await QueryAsync("SELECT * FROM FixtureLibraries WHERE Id = $id", ("$id", id));
        return all.FirstOrDefault();
    }

    public async Task<IReadOnlyList<FixtureLibraryRecord>> ListAsync()
    {
        return await QueryAsync("SELECT * FROM FixtureLibraries ORDER BY CreatedAt DESC, Id DESC");
    }

    public async Task<bool> DeleteAsync(long id)
    {
        var record = await GetByIdAsync(id);
        if (record is null)
        {
            return false;
        }

        await using var connection = new SqliteConnection($"Data Source={_databasePath}");
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM FixtureLibraries WHERE Id = $id";
        command.Parameters.AddWithValue("$id", id);
        await command.ExecuteNonQueryAsync();

        var path = GetFilePath(record);
        if (File.Exists(path))
        {
            File.Delete(path);
        }

        return true;
    }

    public string GetFilePath(FixtureLibraryRecord record) => Path.Combine(_directory, record.StoredFileName);

    private async Task<List<FixtureLibraryRecord>> QueryAsync(string sql, params (string Name, object Value)[] parameters)
    {
        var results = new List<FixtureLibraryRecord>();
        await using var connection = new SqliteConnection($"Data Source={_databasePath}");
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        foreach (var (name, value) in parameters)
        {
            command.Parameters.AddWithValue(name, value);
        }

        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            results.Add(new FixtureLibraryRecord
            {
                Id = reader.GetInt64(reader.GetOrdinal("Id")),
                LibraryCode = reader.GetString(reader.GetOrdinal("LibraryCode")),
                VersionNo = (int)reader.GetInt64(reader.GetOrdinal("VersionNo")),
                Status = reader.GetString(reader.GetOrdinal("Status")),
                OriginalFileName = reader.GetString(reader.GetOrdinal("OriginalFileName")),
                StoredFileName = reader.GetString(reader.GetOrdinal("StoredFileName")),
                ZipSize = reader.GetInt64(reader.GetOrdinal("ZipSize")),
                Sha256 = reader.GetString(reader.GetOrdinal("Sha256")),
                ProductCount = (int)reader.GetInt64(reader.GetOrdinal("ProductCount")),
                ImageCount = (int)reader.GetInt64(reader.GetOrdinal("ImageCount")),
                WarningCount = (int)reader.GetInt64(reader.GetOrdinal("WarningCount")),
                Remark = reader.GetString(reader.GetOrdinal("Remark")),
                FinishTime = reader.GetString(reader.GetOrdinal("FinishTime")),
                IsPublished = reader.GetInt64(reader.GetOrdinal("IsPublished")) == 1,
                CreatedAt = DateTimeOffset.Parse(reader.GetString(reader.GetOrdinal("CreatedAt"))),
            });
        }

        return results;
    }
}

public interface ISupportLinkService
{
    Task InitializeAsync();
    Task<SupportLinkRecord> CreateAsync(CreateSupportLinkRequest request);
    Task<IReadOnlyList<SupportLinkDto>> ListPublishedAsync();
    Task<IReadOnlyList<SupportLinkRecord>> ListAllAsync();
    Task<SupportLinkRecord?> UpdateAsync(long id, UpdateSupportLinkRequest request);
    Task<bool> DeleteAsync(long id);
    SupportLinkDto ToDto(SupportLinkRecord record);
}

public sealed class SupportLinkService : ISupportLinkService
{
    private readonly string _databasePath;

    public SupportLinkService(IWebHostEnvironment environment, IConfiguration configuration)
    {
        var db = configuration["Releases:DatabasePath"];
        var dbValue = string.IsNullOrWhiteSpace(db) ? "data/cloudapi.db" : db;
        _databasePath = Path.IsPathRooted(dbValue) ? dbValue : Path.Combine(environment.ContentRootPath, dbValue);
    }

    public async Task InitializeAsync()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_databasePath)!);
        await using var connection = new SqliteConnection($"Data Source={_databasePath}");
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = """
            CREATE TABLE IF NOT EXISTS SupportLinks (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                PlatformName TEXT NOT NULL,
                LogUrl TEXT NOT NULL,
                PlatformUrl TEXT NOT NULL,
                SortIndex INTEGER NOT NULL DEFAULT 0,
                IsPublished INTEGER NOT NULL DEFAULT 1,
                CreatedAt TEXT NOT NULL,
                UpdatedAt TEXT NOT NULL
            );
            """;
        await command.ExecuteNonQueryAsync();
    }

    private static void Validate(string platformName, string logUrl, string platformUrl)
    {
        if (string.IsNullOrWhiteSpace(platformName) || platformName.Trim().Length > 50)
        {
            throw new SparkFileException("平台名称不能为空，且不能超过 50 个字符。");
        }

        foreach (var (value, field) in new[] { (logUrl, "图标地址"), (platformUrl, "平台地址") })
        {
            if (!Uri.TryCreate((value ?? "").Trim(), UriKind.Absolute, out var uri)
                || (uri.Scheme != "http" && uri.Scheme != "https"))
            {
                throw new SparkFileException($"{field}必须是 http 或 https 绝对地址。");
            }
        }
    }

    public async Task<SupportLinkRecord> CreateAsync(CreateSupportLinkRequest request)
    {
        Validate(request.PlatformName, request.LogUrl, request.PlatformUrl);
        var now = DateTimeOffset.UtcNow;
        var record = new SupportLinkRecord
        {
            PlatformName = request.PlatformName.Trim(),
            LogUrl = request.LogUrl.Trim(),
            PlatformUrl = request.PlatformUrl.Trim(),
            SortIndex = request.SortIndex,
            IsPublished = request.IsPublished,
            CreatedAt = now,
            UpdatedAt = now,
        };

        await using var connection = new SqliteConnection($"Data Source={_databasePath}");
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO SupportLinks (PlatformName, LogUrl, PlatformUrl, SortIndex, IsPublished, CreatedAt, UpdatedAt)
            VALUES ($name, $log, $url, $sort, $published, $created, $updated);
            SELECT last_insert_rowid();
            """;
        command.Parameters.AddWithValue("$name", record.PlatformName);
        command.Parameters.AddWithValue("$log", record.LogUrl);
        command.Parameters.AddWithValue("$url", record.PlatformUrl);
        command.Parameters.AddWithValue("$sort", record.SortIndex);
        command.Parameters.AddWithValue("$published", record.IsPublished ? 1 : 0);
        command.Parameters.AddWithValue("$created", now.ToString("o"));
        command.Parameters.AddWithValue("$updated", now.ToString("o"));
        record.Id = (long)(await command.ExecuteScalarAsync() ?? 0L);
        return record;
    }

    public async Task<IReadOnlyList<SupportLinkDto>> ListPublishedAsync()
    {
        var all = await QueryAsync(
            "SELECT * FROM SupportLinks WHERE IsPublished = 1 ORDER BY SortIndex ASC, Id ASC");
        return all.Select(ToDto).ToList();
    }

    public async Task<IReadOnlyList<SupportLinkRecord>> ListAllAsync()
    {
        return await QueryAsync("SELECT * FROM SupportLinks ORDER BY SortIndex ASC, Id ASC");
    }

    public async Task<SupportLinkRecord?> UpdateAsync(long id, UpdateSupportLinkRequest request)
    {
        Validate(request.PlatformName, request.LogUrl, request.PlatformUrl);
        var record = (await QueryAsync("SELECT * FROM SupportLinks WHERE Id = $id", ("$id", id))).FirstOrDefault();
        if (record is null)
        {
            return null;
        }

        record.PlatformName = request.PlatformName.Trim();
        record.LogUrl = request.LogUrl.Trim();
        record.PlatformUrl = request.PlatformUrl.Trim();
        record.SortIndex = request.SortIndex;
        record.IsPublished = request.IsPublished;
        record.UpdatedAt = DateTimeOffset.UtcNow;

        await using var connection = new SqliteConnection($"Data Source={_databasePath}");
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = """
            UPDATE SupportLinks SET
                PlatformName = $name, LogUrl = $log, PlatformUrl = $url,
                SortIndex = $sort, IsPublished = $published, UpdatedAt = $updated
            WHERE Id = $id
            """;
        command.Parameters.AddWithValue("$name", record.PlatformName);
        command.Parameters.AddWithValue("$log", record.LogUrl);
        command.Parameters.AddWithValue("$url", record.PlatformUrl);
        command.Parameters.AddWithValue("$sort", record.SortIndex);
        command.Parameters.AddWithValue("$published", record.IsPublished ? 1 : 0);
        command.Parameters.AddWithValue("$updated", record.UpdatedAt.ToString("o"));
        command.Parameters.AddWithValue("$id", id);
        await command.ExecuteNonQueryAsync();
        return record;
    }

    public async Task<bool> DeleteAsync(long id)
    {
        await using var connection = new SqliteConnection($"Data Source={_databasePath}");
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM SupportLinks WHERE Id = $id";
        command.Parameters.AddWithValue("$id", id);
        return await command.ExecuteNonQueryAsync() > 0;
    }

    public SupportLinkDto ToDto(SupportLinkRecord record) => new()
    {
        Id = record.Id.ToString(),
        PlatformName = record.PlatformName,
        LogUrl = record.LogUrl,
        PlatformUrl = record.PlatformUrl,
        SortIndex = record.SortIndex,
        IsPublished = record.IsPublished,
    };

    private async Task<List<SupportLinkRecord>> QueryAsync(string sql, params (string Name, object Value)[] parameters)
    {
        var results = new List<SupportLinkRecord>();
        await using var connection = new SqliteConnection($"Data Source={_databasePath}");
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        foreach (var (name, value) in parameters)
        {
            command.Parameters.AddWithValue(name, value);
        }

        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            results.Add(new SupportLinkRecord
            {
                Id = reader.GetInt64(reader.GetOrdinal("Id")),
                PlatformName = reader.GetString(reader.GetOrdinal("PlatformName")),
                LogUrl = reader.GetString(reader.GetOrdinal("LogUrl")),
                PlatformUrl = reader.GetString(reader.GetOrdinal("PlatformUrl")),
                SortIndex = (int)reader.GetInt64(reader.GetOrdinal("SortIndex")),
                IsPublished = reader.GetInt64(reader.GetOrdinal("IsPublished")) == 1,
                CreatedAt = DateTimeOffset.Parse(reader.GetString(reader.GetOrdinal("CreatedAt"))),
                UpdatedAt = DateTimeOffset.Parse(reader.GetString(reader.GetOrdinal("UpdatedAt"))),
            });
        }

        return results;
    }
}
