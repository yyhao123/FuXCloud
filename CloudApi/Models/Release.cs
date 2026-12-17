namespace CloudApi.Models;

// 数据库里的一行版本记录。StoredFileName 绝不返回给客户端，
// 对外只给 DownloadUrl + OriginalFileName + Sha256。
public sealed class ReleaseRecord
{
    public long Id { get; set; }

    // 产品维度：spark（存量全部）/ shiguang（时光宣传网站下载与更新日志）。
    // 注意 App 是更细的应用名（EffectConsole / UnityRenderer / Shiguang），
    // Product 才是跨产品隔离的维度，两者不要混用。
    public string Product { get; set; } = "spark";
    public string App { get; set; } = "";
    public string Version { get; set; } = "";
    public string Platform { get; set; } = "";
    public string Channel { get; set; } = "stable";
    public string ReleaseNotes { get; set; } = "";

    // 面向用户的更新日志（官网 /changelog 展示）。与 ReleaseNotes 的区别：
    // ReleaseNotes 是客户端更新弹窗文案，Changelog 是官网长文案；
    // 上传时 Changelog 留空则自动用 ReleaseNotes 填充。
    public string Changelog { get; set; } = "";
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
    public string Product { get; set; } = "spark";
    public string App { get; set; } = "";
    public string Version { get; set; } = "";
    public string Platform { get; set; } = "";
    public string Channel { get; set; } = "stable";
    public string ReleaseNotes { get; set; } = "";
    public string Changelog { get; set; } = "";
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

// 管理端编辑已上传版本的文案（不重新上传文件）。字段为 null 表示不改。
public sealed class UpdateReleaseRequest
{
    public string? Product { get; set; }
    public string? ReleaseNotes { get; set; }
    public string? Changelog { get; set; }
}
