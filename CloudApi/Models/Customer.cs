namespace CloudApi.Models;

// 客户账号：不是网站登录账号，是 Avalonia 客户端注册后用来调云端接口的账号。
// 网站上没有客户登录页，CloudWeb 登录页只给管理员用。
// PasswordHash 绝不返回给任何接口，包括管理员列表。
public sealed class CustomerRecord
{
    public long Id { get; set; }
    public string Username { get; set; } = "";
    public string PasswordHash { get; set; } = "";
    public string CompanyName { get; set; } = "";
    public string Country { get; set; } = "";
    public string JobTitle { get; set; } = "";
    public string Phone { get; set; } = "";
    public string? AuthStartDate { get; set; }
    public string? AuthEndDate { get; set; }
    public string Status { get; set; } = "Normal";
    public string Source { get; set; } = "Client";
    public string GroupName { get; set; } = "";
    public DateTimeOffset? LastLoginAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

public sealed class CustomerDto
{
    public long Id { get; set; }
    public string Username { get; set; } = "";
    public string CompanyName { get; set; } = "";
    public string Country { get; set; } = "";
    public string JobTitle { get; set; } = "";
    public string Phone { get; set; } = "";
    public string? AuthStartDate { get; set; }
    public string? AuthEndDate { get; set; }
    public string Status { get; set; } = "Normal";
    public string Source { get; set; } = "Client";
    public string GroupName { get; set; } = "";
    public DateTimeOffset? LastLoginAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

public sealed class CreateCustomerRequest
{
    public string Username { get; set; } = "";
    public string Password { get; set; } = "";
    public string CompanyName { get; set; } = "";
    public string Country { get; set; } = "";
    public string JobTitle { get; set; } = "";
    public string Phone { get; set; } = "";
    public string? AuthStartDate { get; set; }
    public string? AuthEndDate { get; set; }
    public string GroupName { get; set; } = "";
}

public sealed class UpdateCustomerRequest
{
    // 用户名一旦创建就不能改，改了登录名会乱，所以更新接口里没有 Username。
    public string CompanyName { get; set; } = "";
    public string Country { get; set; } = "";
    public string JobTitle { get; set; } = "";
    public string Phone { get; set; } = "";
    public string? AuthStartDate { get; set; }
    public string? AuthEndDate { get; set; }
    public string GroupName { get; set; } = "";
}

public sealed class ResetCustomerPasswordRequest
{
    public string NewPassword { get; set; } = "";
}

public sealed class SetCustomerStatusRequest
{
    public string Status { get; set; } = "";
}

public sealed class CustomerAuthResponse
{
    public string Token { get; set; } = "";
    public DateTimeOffset ExpiresAt { get; set; }
    public CustomerDto Customer { get; set; } = new();
}

public sealed class PagedResult<T>
{
    public List<T> Items { get; set; } = new();
    public long Total { get; set; }
    public int Page { get; set; }
    public int PageSize { get; set; }
}
