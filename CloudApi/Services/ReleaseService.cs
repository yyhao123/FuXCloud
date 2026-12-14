using CloudApi.Models;
using Microsoft.Data.Sqlite;
using NuGet.Versioning;

namespace CloudApi.Services;

public sealed class InvalidReleaseException : Exception
{
    public InvalidReleaseException(string message) : base(message)
    {
    }
}

public sealed class DuplicateReleaseException : Exception
{
    public DuplicateReleaseException(string message) : base(message)
    {
    }
}

public interface IReleaseService
{
    Task InitializeAsync();
    Task<ReleaseRecord> CreateAsync(
        string app,
        string version,
        string platform,
        string channel,
        string releaseNotes,
        bool isMandatory,
        bool isPublished,
        string originalFileName,
        Stream fileStream);
    Task<ReleaseDto?> GetLatestAsync(string app, string platform, string channel);
    Task<ReleaseRecord?> GetByIdAsync(long id);
    Task<IReadOnlyList<ReleaseDto>> ListAsync(string? app, string? platform);
    Task<ReleaseDto?> SetPublishedAsync(long id, bool isPublished);
    Task<bool> DeleteAsync(long id);
    string GetFilePath(ReleaseRecord record);
    ReleaseDto ToDto(ReleaseRecord record);
}

public sealed class ReleaseService : IReleaseService
{
    // 第一阶段只支持 Windows x64。以后加平台时，在这里和前端下拉框里
    // 各加一行，并把对应的安装包后缀加进 AllowedExtensions 即可。
    public static readonly string[] AllowedPlatforms = ["windows-x64"];
    public static readonly string[] AllowedExtensions = [".exe", ".msi", ".zip"];

    private readonly string _databasePath;
    private readonly string _releasesDirectory;
    private readonly long _maxFileSizeBytes;
    private readonly ILogger<ReleaseService> _logger;

    public ReleaseService(IWebHostEnvironment environment, IConfiguration configuration, ILogger<ReleaseService> logger)
    {
        _databasePath = ResolvePath(environment, configuration["Releases:DatabasePath"], "data/cloudapi.db");
        _releasesDirectory = ResolvePath(environment, configuration["Releases:Directory"], "releases");
        _maxFileSizeBytes = configuration.GetValue<long>("Releases:MaxFileSizeBytes", 500L * 1024 * 1024);
        _logger = logger;
    }

    private static string ResolvePath(IWebHostEnvironment environment, string? configured, string defaultRelative)
    {
        var value = string.IsNullOrWhiteSpace(configured) ? defaultRelative : configured;
        return Path.IsPathRooted(value)
            ? value
            : Path.Combine(environment.ContentRootPath, value);
    }

    public async Task InitializeAsync()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_databasePath)!);
        Directory.CreateDirectory(_releasesDirectory);

        await using var connection = new SqliteConnection($"Data Source={_databasePath}");
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = """
            CREATE TABLE IF NOT EXISTS Releases (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                App TEXT NOT NULL,
                Version TEXT NOT NULL,
                Platform TEXT NOT NULL,
                Channel TEXT NOT NULL,
                ReleaseNotes TEXT NOT NULL DEFAULT '',
                IsMandatory INTEGER NOT NULL DEFAULT 0,
                IsPublished INTEGER NOT NULL DEFAULT 0,
                OriginalFileName TEXT NOT NULL,
                StoredFileName TEXT NOT NULL,
                FileSize INTEGER NOT NULL,
                Sha256 TEXT NOT NULL,
                DownloadKind TEXT NOT NULL DEFAULT 'file',
                StoreUrl TEXT,
                CreatedAt TEXT NOT NULL,
                PublishedAt TEXT,
                UNIQUE(App, Version, Platform, Channel)
            );
            """;
        await command.ExecuteNonQueryAsync();

        // MD5 列迁移：老库没有 Md5 列时补上，再给已上传的文件回填 MD5，
        // 否则老版本（如 AvaloniaApp 1.0.0.11）做 versionCheck 时没有 apkMd5。
        await using var pragma = connection.CreateCommand();
        pragma.CommandText = "PRAGMA table_info(Releases)";
        var hasMd5 = false;
        await using (var reader = await pragma.ExecuteReaderAsync())
        {
            while (await reader.ReadAsync())
            {
                if (reader.GetString(1) == "Md5")
                {
                    hasMd5 = true;
                }
            }
        }

        if (!hasMd5)
        {
            await using var alter = connection.CreateCommand();
            alter.CommandText = "ALTER TABLE Releases ADD COLUMN Md5 TEXT NOT NULL DEFAULT ''";
            await alter.ExecuteNonQueryAsync();
        }

        // 回填：只处理 Md5 为空且文件还在的记录，文件已丢的留空，
        // versionCheck 时这种记录会跳过 MD5 校验提示，不会因此崩掉。
        var toBackfill = await QueryAsync(
            "SELECT * FROM Releases WHERE Md5 IS NULL OR Md5 = ''");
        foreach (var record in toBackfill)
        {
            var path = GetFilePath(record);
            if (!File.Exists(path))
            {
                continue;
            }

            var (_, md5) = await SparkHelpers.ComputeHashesAsync(path);
            await using var update = connection.CreateCommand();
            update.CommandText = "UPDATE Releases SET Md5 = $md5 WHERE Id = $id";
            update.Parameters.AddWithValue("$md5", md5);
            update.Parameters.AddWithValue("$id", record.Id);
            await update.ExecuteNonQueryAsync();
        }

        _logger.LogInformation("版本库已就绪，数据库：{Database}，安装包目录：{Directory}", _databasePath, _releasesDirectory);
    }

    public async Task<ReleaseRecord> CreateAsync(
        string app,
        string version,
        string platform,
        string channel,
        string releaseNotes,
        bool isMandatory,
        bool isPublished,
        string originalFileName,
        Stream fileStream)
    {
        app = (app ?? "").Trim();
        version = (version ?? "").Trim();
        platform = (platform ?? "").Trim().ToLowerInvariant();
        channel = string.IsNullOrWhiteSpace(channel) ? "stable" : channel.Trim().ToLowerInvariant();

        if (app.Length == 0 || app.Length > 50)
        {
            throw new InvalidReleaseException("应用名不能为空，且不能超过 50 个字符。");
        }

        if (!NuGetVersion.TryParse(version, out _))
        {
            throw new InvalidReleaseException($"版本号格式不正确：{version}，请用 1.2.0 这样的格式。");
        }

        if (!AllowedPlatforms.Contains(platform))
        {
            throw new InvalidReleaseException($"不支持的平台：{platform}。第一阶段只支持 {string.Join("、", AllowedPlatforms)}。");
        }

        if (channel is not ("stable" or "beta"))
        {
            throw new InvalidReleaseException("渠道只能是 stable 或 beta。");
        }

        var extension = Path.GetExtension(originalFileName).ToLowerInvariant();
        if (!AllowedExtensions.Contains(extension))
        {
            throw new InvalidReleaseException($"不支持的文件类型：{extension}。第一阶段只支持 {string.Join("、", AllowedExtensions)}。");
        }

        // 先把文件流式写盘，同时不把整个文件读进内存。
        var storedFileName = $"{Guid.NewGuid():N}{extension}";
        var storedPath = Path.Combine(_releasesDirectory, storedFileName);
        await using (var target = File.Create(storedPath))
        {
            await fileStream.CopyToAsync(target);
        }

        var fileInfo = new FileInfo(storedPath);
        if (fileInfo.Length == 0)
        {
            File.Delete(storedPath);
            throw new InvalidReleaseException("安装包文件不能为空。");
        }

        if (fileInfo.Length > _maxFileSizeBytes)
        {
            File.Delete(storedPath);
            throw new InvalidReleaseException($"安装包超过大小上限 {_maxFileSizeBytes / 1024 / 1024} MB。");
        }

        // 写盘完成后再流式算 SHA256 + MD5，一次读文件算两个哈希，
        // MD5 是给 Spark versionCheck 的 apkMd5 用的，同样不把文件读进内存。
        var (sha256, md5) = await SparkHelpers.ComputeHashesAsync(storedPath);

        var now = DateTimeOffset.UtcNow;
        var record = new ReleaseRecord
        {
            App = app,
            Version = version,
            Platform = platform,
            Channel = channel,
            ReleaseNotes = releaseNotes ?? "",
            IsMandatory = isMandatory,
            IsPublished = isPublished,
            OriginalFileName = Path.GetFileName(originalFileName),
            StoredFileName = storedFileName,
            FileSize = fileInfo.Length,
            Sha256 = sha256,
            Md5 = md5,
            DownloadKind = "file",
            CreatedAt = now,
            PublishedAt = isPublished ? now : null,
        };

        try
        {
            await using var connection = new SqliteConnection($"Data Source={_databasePath}");
            await connection.OpenAsync();
            await using var command = connection.CreateCommand();
            command.CommandText = """
                INSERT INTO Releases
                    (App, Version, Platform, Channel, ReleaseNotes, IsMandatory, IsPublished,
                     OriginalFileName, StoredFileName, FileSize, Sha256, Md5, DownloadKind, StoreUrl, CreatedAt, PublishedAt)
                VALUES
                    ($app, $version, $platform, $channel, $notes, $mandatory, $published,
                     $original, $stored, $size, $sha256, $md5, $kind, NULL, $created, $publishedAt);
                SELECT last_insert_rowid();
                """;
            command.Parameters.AddWithValue("$app", record.App);
            command.Parameters.AddWithValue("$version", record.Version);
            command.Parameters.AddWithValue("$platform", record.Platform);
            command.Parameters.AddWithValue("$channel", record.Channel);
            command.Parameters.AddWithValue("$notes", record.ReleaseNotes);
            command.Parameters.AddWithValue("$mandatory", record.IsMandatory ? 1 : 0);
            command.Parameters.AddWithValue("$published", record.IsPublished ? 1 : 0);
            command.Parameters.AddWithValue("$original", record.OriginalFileName);
            command.Parameters.AddWithValue("$stored", record.StoredFileName);
            command.Parameters.AddWithValue("$size", record.FileSize);
            command.Parameters.AddWithValue("$sha256", record.Sha256);
            command.Parameters.AddWithValue("$md5", record.Md5);
            command.Parameters.AddWithValue("$kind", record.DownloadKind);
            command.Parameters.AddWithValue("$created", record.CreatedAt.ToString("o"));
            command.Parameters.AddWithValue("$publishedAt", record.PublishedAt?.ToString("o") ?? (object)DBNull.Value);
            var id = (long)(await command.ExecuteScalarAsync() ?? 0L);
            record.Id = id;
        }
        catch (SqliteException ex) when (ex.SqliteErrorCode == 19)
        {
            // 唯一约束冲突：同应用 + 同版本 + 同平台 + 同渠道已经存在。
            File.Delete(storedPath);
            throw new DuplicateReleaseException($"版本已存在：{app} {version} {platform} {channel}，请换一个版本号再上传。");
        }

        return record;
    }

    public async Task<ReleaseDto?> GetLatestAsync(string app, string platform, string channel)
    {
        var all = await QueryAsync(
            "SELECT * FROM Releases WHERE App = $app AND Platform = $platform AND Channel = $channel AND IsPublished = 1",
            ("$app", app), ("$platform", platform), ("$channel", channel));

        ReleaseRecord? latest = null;
        NuGetVersion? latestVersion = null;
        foreach (var record in all)
        {
            if (!NuGetVersion.TryParse(record.Version, out var parsed))
            {
                continue;
            }

            if (latestVersion is null || parsed > latestVersion)
            {
                latest = record;
                latestVersion = parsed;
            }
        }

        return latest is null ? null : ToDto(latest);
    }

    public async Task<ReleaseRecord?> GetByIdAsync(long id)
    {
        var all = await QueryAsync("SELECT * FROM Releases WHERE Id = $id", ("$id", id));
        return all.FirstOrDefault();
    }

    public async Task<IReadOnlyList<ReleaseDto>> ListAsync(string? app, string? platform)
    {
        var sql = "SELECT * FROM Releases WHERE 1 = 1";
        var parameters = new List<(string, object)>();
        if (!string.IsNullOrWhiteSpace(app))
        {
            sql += " AND App = $app";
            parameters.Add(("$app", app.Trim()));
        }

        if (!string.IsNullOrWhiteSpace(platform))
        {
            sql += " AND Platform = $platform";
            parameters.Add(("$platform", platform.Trim()));
        }

        sql += " ORDER BY CreatedAt DESC, Id DESC";
        var records = await QueryAsync(sql, parameters.ToArray());
        return records.Select(ToDto).ToList();
    }

    public async Task<ReleaseDto?> SetPublishedAsync(long id, bool isPublished)
    {
        var record = await GetByIdAsync(id);
        if (record is null)
        {
            return null;
        }

        var now = DateTimeOffset.UtcNow;
        await using var connection = new SqliteConnection($"Data Source={_databasePath}");
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = "UPDATE Releases SET IsPublished = $published, PublishedAt = $publishedAt WHERE Id = $id";
        command.Parameters.AddWithValue("$published", isPublished ? 1 : 0);
        command.Parameters.AddWithValue("$publishedAt", isPublished ? now.ToString("o") : (object)DBNull.Value);
        command.Parameters.AddWithValue("$id", id);
        await command.ExecuteNonQueryAsync();

        record.IsPublished = isPublished;
        record.PublishedAt = isPublished ? now : null;
        return ToDto(record);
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
        command.CommandText = "DELETE FROM Releases WHERE Id = $id";
        command.Parameters.AddWithValue("$id", id);
        await command.ExecuteNonQueryAsync();

        var path = GetFilePath(record);
        if (File.Exists(path))
        {
            File.Delete(path);
        }

        return true;
    }

    public string GetFilePath(ReleaseRecord record) => Path.Combine(_releasesDirectory, record.StoredFileName);

    public ReleaseDto ToDto(ReleaseRecord record) => new()
    {
        Id = record.Id,
        App = record.App,
        Version = record.Version,
        Platform = record.Platform,
        Channel = record.Channel,
        ReleaseNotes = record.ReleaseNotes,
        IsMandatory = record.IsMandatory,
        IsPublished = record.IsPublished,
        OriginalFileName = record.OriginalFileName,
        FileSize = record.FileSize,
        Sha256 = record.Sha256,
        Md5 = record.Md5,
        DownloadKind = record.DownloadKind,
        StoreUrl = record.StoreUrl,
        DownloadUrl = $"/api/releases/{record.Id}/download",
        CreatedAt = record.CreatedAt,
        PublishedAt = record.PublishedAt,
    };

    private async Task<List<ReleaseRecord>> QueryAsync(string sql, params (string Name, object Value)[] parameters)
    {
        var results = new List<ReleaseRecord>();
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
            results.Add(new ReleaseRecord
            {
                Id = reader.GetInt64(reader.GetOrdinal("Id")),
                App = reader.GetString(reader.GetOrdinal("App")),
                Version = reader.GetString(reader.GetOrdinal("Version")),
                Platform = reader.GetString(reader.GetOrdinal("Platform")),
                Channel = reader.GetString(reader.GetOrdinal("Channel")),
                ReleaseNotes = reader.GetString(reader.GetOrdinal("ReleaseNotes")),
                IsMandatory = reader.GetInt64(reader.GetOrdinal("IsMandatory")) == 1,
                IsPublished = reader.GetInt64(reader.GetOrdinal("IsPublished")) == 1,
                OriginalFileName = reader.GetString(reader.GetOrdinal("OriginalFileName")),
                StoredFileName = reader.GetString(reader.GetOrdinal("StoredFileName")),
                FileSize = reader.GetInt64(reader.GetOrdinal("FileSize")),
                Sha256 = reader.GetString(reader.GetOrdinal("Sha256")),
                Md5 = HasColumn(reader, "Md5") && !reader.IsDBNull(reader.GetOrdinal("Md5"))
                    ? reader.GetString(reader.GetOrdinal("Md5"))
                    : "",
                DownloadKind = reader.GetString(reader.GetOrdinal("DownloadKind")),
                StoreUrl = reader.IsDBNull(reader.GetOrdinal("StoreUrl")) ? null : reader.GetString(reader.GetOrdinal("StoreUrl")),
                CreatedAt = DateTimeOffset.Parse(reader.GetString(reader.GetOrdinal("CreatedAt"))),
                PublishedAt = reader.IsDBNull(reader.GetOrdinal("PublishedAt"))
                    ? null
                    : DateTimeOffset.Parse(reader.GetString(reader.GetOrdinal("PublishedAt"))),
            });
        }

        return results;
    }

    private static bool HasColumn(SqliteDataReader reader, string column)
    {
        for (var i = 0; i < reader.FieldCount; i++)
        {
            if (reader.GetName(i) == column)
            {
                return true;
            }
        }

        return false;
    }
}
