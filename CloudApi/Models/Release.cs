namespace CloudApi.Models;

// 数据库里的一行版本记录。StoredFileName 绝不返回给客户端，
// 对外只给 DownloadUrl + OriginalFileName + Sha256。
public sealed class ReleaseRecord
{
    public long Id { get; set; }
    public string App { get; set; } = "";
    public string Version { get; set; } = "";
    public string Platform { get; set; } = "";
    public string Channel { get; set; } = "stable";
    public string ReleaseNotes { get; set; } = "";
    public bool IsMandatory { get; set; }
    public bool IsPublished { get; set; }
    public string OriginalFileName { get; set; } = "";
    public string StoredFileName { get; set; } = "";
    public long FileSize { get; set; }
    public string Sha256 { get; set; } = "";

    // Spark versionCheck 要用 MD5（apkMd5，32 位 hex），
    // 老版本记录在启动时回填，见 ReleaseService.InitializeAsync。
    public string Md5 { get; set; } = "";

    // 第一阶段只有 file（安装包文件）。以后手机端商店链接用 store，
    // 到时再加 StoreUrl 字段，不用改表结构的大方向。
    public string DownloadKind { get; set; } = "file";
    public string? StoreUrl { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? PublishedAt { get; set; }
}

// 对外返回的版本信息，公开接口和管理列表都用它。
public sealed class ReleaseDto
{
    public long Id { get; set; }
    public string App { get; set; } = "";
    public string Version { get; set; } = "";
    public string Platform { get; set; } = "";
    public string Channel { get; set; } = "stable";
    public string ReleaseNotes { get; set; } = "";
    public bool IsMandatory { get; set; }
    public bool IsPublished { get; set; }
    public string OriginalFileName { get; set; } = "";
    public long FileSize { get; set; }
    public string Sha256 { get; set; } = "";
    public string Md5 { get; set; } = "";
    public string DownloadKind { get; set; } = "file";
    public string? StoreUrl { get; set; }
    public string DownloadUrl { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? PublishedAt { get; set; }
}

public sealed class LoginRequest
{
    public string Username { get; set; } = "";
    public string Password { get; set; } = "";
}

public sealed class LoginResponse
{
    public string Token { get; set; } = "";
    public DateTimeOffset ExpiresAt { get; set; }
    public string Username { get; set; } = "";
}

public sealed class PublishRequest
{
    public bool IsPublished { get; set; }
}
