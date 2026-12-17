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
        string product,
        string app,
        string version,
        string platform,
        string channel,
        string releaseNotes,
        string changelog,
        bool isMandatory,
        bool isPublished,
        string originalFileName,
        Stream fileStream);
    Task<ReleaseDto?> GetLatestAsync(string app, string platform, string channel);
    Task<ReleaseDto?> GetLatestByProductAsync(string product, string platform, string channel);
    Task<IReadOnlyList<ReleaseDto>> ListPublishedAsync(string? product, string? app, string? platform, string channel);
    Task<ReleaseDto?> UpdateAsync(long id, string? product, string? releaseNotes, string? changelog);
    Task<ReleaseRecord?> GetByIdAsync(long id);
    Task<IReadOnlyList<ReleaseDto>> ListAsync(string? app, string? platform, string? product = null);
    Task<ReleaseDto?> SetPublishedAsync(long id, bool isPublished);
    Task<bool> DeleteAsync(long id);
    string GetFilePath(ReleaseRecord record);
    ReleaseDto ToDto(ReleaseRecord record);
}

public sealed class ReleaseService : IReleaseService
{
    // 平台：Spark 桌面端 windows-x64；时光 Android 用 android、Windows 用 windows-x64。
    // 以后加平台时，在这里和前端下拉框里各加一行，并把后缀加进 AllowedExtensions。
    public static readonly string[] AllowedPlatforms = ["windows-x64", "android"];
    public static readonly string[] AllowedExtensions = [".exe", ".msi", ".zip", ".apk"];

    // 产品维度白名单。存量记录全部回填 spark，时光版本上传时传 shiguang。
    public static readonly string[] AllowedProducts = ["spark", "shiguang"];

    public static bool IsProduct(string? value) =>
        value is not null && AllowedProducts.Contains(value.Trim().ToLowerInvariant());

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
                Product TEXT NOT NULL DEFAULT 'spark',
                App TEXT NOT NULL,
                Version TEXT NOT NULL,
                Platform TEXT NOT NULL,
                Channel TEXT NOT NULL,
                ReleaseNotes TEXT NOT NULL DEFAULT '',
                Changelog TEXT NOT NULL DEFAULT '',
                IsMandatory INTEGER NOT NULL DEFAULT 0,
                IsPublished INTEGER NOT NULL DEFAULT 0,
                OriginalFileName TEXT NOT NULL,
                StoredFileName TEXT NOT NULL,
                FileSize INTEGER NOT NULL,
                Sha256 TEXT NOT NULL,
                Md5 TEXT NOT NULL DEFAULT '',
                DownloadKind TEXT NOT NULL DEFAULT 'file',
                StoreUrl TEXT,
                CreatedAt TEXT NOT NULL,
                PublishedAt TEXT,
                UNIQUE(App, Version, Platform, Channel)
            );
            """;
        await command.ExecuteNonQueryAsync();

        // 幂等列迁移（本仓第一次真迁移，纪律见官网方案）：
        // 先查列存在性再 ALTER，重复启动不报错；存量行 Product 回填 spark，
        // Changelog 回填 ReleaseNotes，Md5 由下方逻辑回填文件哈希。
        var existingColumns = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        await using (var pragma = connection.CreateCommand())
        {
            pragma.CommandText = "PRAGMA table_info(Releases)";
            await using var reader = await pragma.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                existingColumns.Add(reader.GetString(1));
            }
        }

        foreach (var (column, definition) in new[]
        {
            ("Product", "TEXT NOT NULL DEFAULT 'spark'"),
            ("Changelog", "TEXT NOT NULL DEFAULT ''"),
            ("Md5", "TEXT NOT NULL DEFAULT ''"),
        })
        {
            if (existingColumns.Contains(column))
            {
                continue;
            }

            await using var alter = connection.CreateCommand();
            alter.CommandText = $"ALTER TABLE Releases ADD COLUMN {column} {definition}";
            await alter.ExecuteNonQueryAsync();
            _logger.LogInformation("Releases 表已补列 {Column}（幂等迁移）", column);
        }

        await using (var backfill = connection.CreateCommand())
        {
            backfill.CommandText =
                "UPDATE Releases SET Product = 'spark' WHERE Product IS NULL OR Product = '';" +
                "UPDATE Releases SET Changelog = ReleaseNotes WHERE (Changelog IS NULL OR Changelog = '') AND ReleaseNotes <> '';";
            await backfill.ExecuteNonQueryAsync();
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
        string product,
        string app,
        string version,
        string platform,
        string channel,
        string releaseNotes,
        string changelog,
        bool isMandatory,
        bool isPublished,
        string originalFileName,
        Stream fileStream)
    {
        product = string.IsNullOrWhiteSpace(product) ? "spark" : product.Trim().ToLowerInvariant();
        app = (app ?? "").Trim();
        version = (version ?? "").Trim();
        platform = (platform ?? "").Trim().ToLowerInvariant();
        channel = string.IsNullOrWhiteSpace(channel) ? "stable" : channel.Trim().ToLowerInvariant();

        if (!AllowedProducts.Contains(product))
        {
            throw new InvalidReleaseException($"不支持的产品：{product}。只能是 {string.Join("、", AllowedProducts)}。");
        }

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
            throw new InvalidReleaseException($"不支持的平台：{platform}。只支持 {string.Join("、", AllowedPlatforms)}。");
        }

        if (channel is not ("stable" or "beta"))
        {
            throw new InvalidReleaseException("渠道只能是 stable 或 beta。");
        }

        var extension = Path.GetExtension(originalFileName).ToLowerInvariant();
        if (!AllowedExtensions.Contains(extension))
        {
            throw new InvalidReleaseException($"不支持的文件类型：{extension}。只支持 {string.Join("、", AllowedExtensions)}。");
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
            Product = product,
            App = app,
            Version = version,
            Platform = platform,
            Channel = channel,
            ReleaseNotes = releaseNotes ?? "",
            Changelog = string.IsNullOrWhiteSpace(changelog) ? (releaseNotes ?? "") : changelog,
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
                    (Product, App, Version, Platform, Channel, ReleaseNotes, Changelog, IsMandatory, IsPublished,
                     OriginalFileName, StoredFileName, FileSize, Sha256, Md5, DownloadKind, StoreUrl, CreatedAt, PublishedAt)
                VALUES
                    ($product, $app, $version, $platform, $channel, $notes, $changelog, $mandatory, $published,
                     $original, $stored, $size, $sha256, $md5, $kind, NULL, $created, $publishedAt);
                SELECT last_insert_rowid();
                """;
            command.Parameters.AddWithValue("$product", record.Product);
            command.Parameters.AddWithValue("$app", record.App);
            command.Parameters.AddWithValue("$version", record.Version);
            command.Parameters.AddWithValue("$platform", record.Platform);
            command.Parameters.AddWithValue("$channel", record.Channel);
            command.Parameters.AddWithValue("$notes", record.ReleaseNotes);
            command.Parameters.AddWithValue("$changelog", record.Changelog);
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

        return PickLatest(all);
    }

    public async Task<ReleaseDto?> GetLatestByProductAsync(string product, string platform, string channel)
    {
        var all = await QueryAsync(
            "SELECT * FROM Releases WHERE Product = $product AND Platform = $platform AND Channel = $channel AND IsPublished = 1",
            ("$product", product.Trim().ToLowerInvariant()), ("$platform", platform), ("$channel", channel));
        return PickLatest(all);
    }

    // 公开列表：只返回已发布。官网下载页历史版本与更新日志页共用。
    public async Task<IReadOnlyList<ReleaseDto>> ListPublishedAsync(
        string? product, string? app, string? platform, string channel)
    {
        var sql = "SELECT * FROM Releases WHERE IsPublished = 1 AND Channel = $channel";
        var parameters = new List<(string, object)> { ("$channel", channel) };
        if (!string.IsNullOrWhiteSpace(product))
        {
            sql += " AND Product = $product";
            parameters.Add(("$product", product.Trim().ToLowerInvariant()));
        }

        if (!string.IsNullOrWhiteSpace(app))
        {
            sql += " AND App = $app";
            parameters.Add(("$app", app.Trim()));
        }

        if (!string.IsNullOrWhiteSpace(platform))
        {
            sql += " AND Platform = $platform";
            parameters.Add(("$platform", platform.Trim().ToLowerInvariant()));
        }

        sql += " ORDER BY COALESCE(PublishedAt, CreatedAt) DESC, Id DESC";
        var records = await QueryAsync(sql, parameters.ToArray());
        return records.Select(ToDto).ToList();
    }

    // 管理端编辑文案/产品归属，不动文件。null 字段保持原值。
    public async Task<ReleaseDto?> UpdateAsync(long id, string? product, string? releaseNotes, string? changelog)
    {
        var record = await GetByIdAsync(id);
        if (record is null)
        {
            return null;
        }

        if (product is not null)
        {
            var normalized = product.Trim().ToLowerInvariant();
            if (!AllowedProducts.Contains(normalized))
            {
                throw new InvalidReleaseException($"不支持的产品：{product}。只能是 {string.Join("、", AllowedProducts)}。");
            }

            record.Product = normalized;
        }

        if (releaseNotes is not null)
        {
            record.ReleaseNotes = releaseNotes;
        }

        if (changelog is not null)
        {
            record.Changelog = changelog;
        }

        await using var connection = new SqliteConnection($"Data Source={_databasePath}");
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText =
            "UPDATE Releases SET Product = $product, ReleaseNotes = $notes, Changelog = $changelog WHERE Id = $id";
        command.Parameters.AddWithValue("$product", record.Product);
        command.Parameters.AddWithValue("$notes", record.ReleaseNotes);
        command.Parameters.AddWithValue("$changelog", record.Changelog);
        command.Parameters.AddWithValue("$id", id);
        await command.ExecuteNonQueryAsync();
        return ToDto(record);
    }

    private ReleaseDto? PickLatest(List<ReleaseRecord> all)
    {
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

    public async Task<IReadOnlyList<ReleaseDto>> ListAsync(string? app, string? platform, string? product = null)
    {
        var sql = "SELECT * FROM Releases WHERE 1 = 1";
        var parameters = new List<(string, object)>();
        if (!string.IsNullOrWhiteSpace(product))
        {
            sql += " AND Product = $product";
            parameters.Add(("$product", product.Trim().ToLowerInvariant()));
        }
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
        Product = record.Product,
        App = record.App,
        Version = record.Version,
        Platform = record.Platform,
        Channel = record.Channel,
        ReleaseNotes = record.ReleaseNotes,
        Changelog = record.Changelog,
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
                Product = HasColumn(reader, "Product") && !reader.IsDBNull(reader.GetOrdinal("Product"))
                    ? reader.GetString(reader.GetOrdinal("Product"))
                    : "spark",
                App = reader.GetString(reader.GetOrdinal("App")),
                Version = reader.GetString(reader.GetOrdinal("Version")),
                Platform = reader.GetString(reader.GetOrdinal("Platform")),
                Channel = reader.GetString(reader.GetOrdinal("Channel")),
                ReleaseNotes = reader.GetString(reader.GetOrdinal("ReleaseNotes")),
                Changelog = HasColumn(reader, "Changelog") && !reader.IsDBNull(reader.GetOrdinal("Changelog"))
                    ? reader.GetString(reader.GetOrdinal("Changelog"))
                    : "",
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
