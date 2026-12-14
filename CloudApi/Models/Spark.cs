namespace CloudApi.Models;

// Spark 统一外壳：所有 Spark 接口一律返回 HTTP 200，业务成败只看
// success + code。success 为 true 且 code 为 200 或 0 时客户端才认成功。
// 千万不要在这里返回 HTTP 401/403/404，那会让客户端在读到外壳前就报错。
// JSON 序列化默认是 camelCase，所以这里用 PascalCase 命名，
// 对外会变成 success、code、message、result、timestamp。
public sealed class SparkEnvelope
{
    public bool Success { get; set; }
    public int Code { get; set; }
    public string Message { get; set; } = "";
    public object? Result { get; set; }
    public long Timestamp { get; set; }

    public static SparkEnvelope Ok(string message, object? result = null) => new()
    {
        Success = true,
        Code = 200,
        Message = message,
        Result = result,
        Timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
    };

    public static SparkEnvelope Fail(int code, string message) => new()
    {
        Success = false,
        Code = code,
        Message = message,
        Result = null,
        Timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
    };

    // 永远 HTTP 200，只靠外壳里的 code 区分业务状态。
    public static IResult ToResult(SparkEnvelope envelope) => Results.Ok(envelope);
}

// 注册请求：字段名必须和规范一字不差，duties 对应客户表的 JobTitle，
// country 在规范里是国家代号（如 cn），直接存进 Country 字段。
public sealed class SparkRegisterRequest
{
    public string Username { get; set; } = "";
    public string Password { get; set; } = "";
    public string VerifyCode { get; set; } = "";
    public string Country { get; set; } = "";
    public string Company { get; set; } = "";
    public string Duties { get; set; } = "";
    public string Phone { get; set; } = "";
}

// 验证码记录：验证码明文绝不存库，只存 PBKDF2 哈希（复用 PasswordHasher）。
public sealed class VerificationCodeRecord
{
    public long Id { get; set; }
    public string Email { get; set; } = "";
    public string CodeHash { get; set; } = "";
    public DateTimeOffset ExpiresAt { get; set; }
    public bool Used { get; set; }
    public int Attempts { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}

// 用户备份：每个客户只保留最新一份，上传新备份成功后旧文件和旧记录一起删。
public sealed class UserBackupRecord
{
    public long Id { get; set; }
    public long CustomerId { get; set; }
    public string OriginalFileName { get; set; } = "";
    public string StoredFileName { get; set; } = "";
    public long FileSize { get; set; }
    public string Sha256 { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; }
}

// 灯库记录：第一版只预留查询接口，不预置数据；
// zip 文件存在服务器本地，查询时按请求里的 token 生成带 token 的绝对下载地址，
// 而不是把公开地址写死在库里，这样下载端才能验 token。
public sealed class FixtureLibraryRecord
{
    public long Id { get; set; }
    public string LibraryCode { get; set; } = "";
    public int VersionNo { get; set; }
    public string Status { get; set; } = "SUCCESS";
    public string OriginalFileName { get; set; } = "";
    public string StoredFileName { get; set; } = "";
    public long ZipSize { get; set; }
    public string Sha256 { get; set; } = "";
    public int ProductCount { get; set; }
    public int ImageCount { get; set; }
    public int WarningCount { get; set; }
    public string Remark { get; set; } = "";
    public string FinishTime { get; set; } = "";
    public bool IsPublished { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}

// 灯库查询返回的 result：字段名必须和规范一致，
// 包括 versionNo（数值型）、zipPath、finishTime（字符串）。
public sealed class FixtureLibraryResult
{
    public string Id { get; set; } = "";
    public string LibraryId { get; set; } = "";
    public int VersionNo { get; set; }
    public string Status { get; set; } = "SUCCESS";
    public string ZipPath { get; set; } = "";
    public string Sha256 { get; set; } = "";
    public long ZipSize { get; set; }
    public int ProductCount { get; set; }
    public int ImageCount { get; set; }
    public int WarningCount { get; set; }
    public string Remark { get; set; } = "";
    public string FinishTime { get; set; } = "";
}

// 版本检查返回的 result：字段名必须和规范一致，
// 即使是 Windows .zip 包，字段也叫 apkPath、apkMd5、apkVersion，这是历史命名。
public sealed class VersionCheckResult
{
    public string Id { get; set; } = "";
    public string ApkPath { get; set; } = "";
    public string ApkMd5 { get; set; } = "";
    public string ApkVersion { get; set; } = "";
    public string UpgradeFlag { get; set; } = "0";
    public string ApkType { get; set; } = "";
    public string CreateBy { get; set; } = "admin";
    public string CreateTime { get; set; } = "";
}

// 技术支持链接：logUrl 是历史拼写，实际是 Logo 图标地址，绝不能改成 logoUrl。
public sealed class SupportLinkRecord
{
    public long Id { get; set; }
    public string PlatformName { get; set; } = "";
    public string LogUrl { get; set; } = "";
    public string PlatformUrl { get; set; } = "";
    public int SortIndex { get; set; }
    public bool IsPublished { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

public sealed class SupportLinkDto
{
    public string Id { get; set; } = "";
    public string PlatformName { get; set; } = "";
    public string LogUrl { get; set; } = "";
    public string PlatformUrl { get; set; } = "";
    public int SortIndex { get; set; }
    public bool IsPublished { get; set; }
}

public sealed class CreateSupportLinkRequest
{
    public string PlatformName { get; set; } = "";
    public string LogUrl { get; set; } = "";
    public string PlatformUrl { get; set; } = "";
    public int SortIndex { get; set; }
    public bool IsPublished { get; set; } = true;
}

public sealed class UpdateSupportLinkRequest
{
    public string PlatformName { get; set; } = "";
    public string LogUrl { get; set; } = "";
    public string PlatformUrl { get; set; } = "";
    public int SortIndex { get; set; }
    public bool IsPublished { get; set; } = true;
}

public sealed class CreateFixtureLibraryRequest
{
    public string LibraryCode { get; set; } = "";
    public int VersionNo { get; set; }
    public int ProductCount { get; set; }
    public int ImageCount { get; set; }
    public int WarningCount { get; set; }
    public string Remark { get; set; } = "";
    public string FinishTime { get; set; } = "";
    public bool IsPublished { get; set; } = true;
}
