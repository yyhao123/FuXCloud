using System.Net.Mail;
using CloudApi.Models;
using Microsoft.Data.Sqlite;

namespace CloudApi.Services;

public sealed class InvalidCustomerException : Exception
{
    public InvalidCustomerException(string message) : base(message)
    {
    }
}

public sealed class DuplicateCustomerException : Exception
{
    public DuplicateCustomerException(string message) : base(message)
    {
    }
}

public sealed class CustomerLoginFailedException : Exception
{
    public CustomerLoginFailedException(string message) : base(message)
    {
    }
}

public interface ICustomerService
{
    Task InitializeAsync();
    Task<CustomerRecord> CreateAsync(CreateCustomerRequest request, string source);
    Task<CustomerRecord?> GetByIdAsync(long id);
    Task<CustomerRecord?> GetByUsernameAsync(string username);
    Task<PagedResult<CustomerDto>> ListAsync(string? username, string? company, string? country, string? status, int page, int pageSize);
    Task<CustomerDto?> UpdateAsync(long id, UpdateCustomerRequest request);
    Task<bool> ResetPasswordAsync(long id, string newPassword);
    Task<CustomerDto?> SetStatusAsync(long id, string status);
    Task UpdateLastLoginAsync(long id);
    Task<CustomerRecord> ValidateLoginAsync(string username, string password);
    CustomerDto ToDto(CustomerRecord record);
}

public sealed class CustomerService : ICustomerService
{
    private readonly string _databasePath;
    private readonly ILogger<CustomerService> _logger;

    public CustomerService(IWebHostEnvironment environment, IConfiguration configuration, ILogger<CustomerService> logger)
    {
        var configured = configuration["Releases:DatabasePath"];
        var value = string.IsNullOrWhiteSpace(configured) ? "data/cloudapi.db" : configured;
        _databasePath = Path.IsPathRooted(value)
            ? value
            : Path.Combine(environment.ContentRootPath, value);
        _logger = logger;
    }

    public async Task InitializeAsync()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_databasePath)!);
        await using var connection = new SqliteConnection($"Data Source={_databasePath}");
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = """
            CREATE TABLE IF NOT EXISTS Customers (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                Username TEXT NOT NULL UNIQUE,
                PasswordHash TEXT NOT NULL,
                CompanyName TEXT NOT NULL DEFAULT '',
                Country TEXT NOT NULL DEFAULT '',
                JobTitle TEXT NOT NULL DEFAULT '',
                Phone TEXT NOT NULL DEFAULT '',
                AuthStartDate TEXT,
                AuthEndDate TEXT,
                Status TEXT NOT NULL DEFAULT 'Normal',
                Source TEXT NOT NULL DEFAULT 'Client',
                GroupName TEXT NOT NULL DEFAULT '',
                LastLoginAt TEXT,
                CreatedAt TEXT NOT NULL,
                UpdatedAt TEXT NOT NULL
            );
            CREATE INDEX IF NOT EXISTS IX_Customers_Company ON Customers(CompanyName);
            CREATE INDEX IF NOT EXISTS IX_Customers_Country ON Customers(Country);
            CREATE INDEX IF NOT EXISTS IX_Customers_Status ON Customers(Status);
            """;
        await command.ExecuteNonQueryAsync();
        _logger.LogInformation("客户库已就绪，数据库：{Database}", _databasePath);
    }

    private static void ValidateCommon(CreateCustomerRequest request, bool requirePassword)
    {
        var username = (request.Username ?? "").Trim();
        if (username.Length == 0 || username.Length > 100)
        {
            throw new InvalidCustomerException("用户名不能为空，且不能超过 100 个字符。");
        }

        try
        {
            _ = new MailAddress(username);
        }
        catch
        {
            throw new InvalidCustomerException("用户名必须是邮箱格式。");
        }

        if (requirePassword)
        {
            if ((request.Password ?? "").Length < 8)
            {
                throw new InvalidCustomerException("密码至少 8 位。");
            }
        }

        if ((request.CompanyName ?? "").Length > 100
            || (request.Country ?? "").Length > 50
            || (request.JobTitle ?? "").Length > 50
            || (request.Phone ?? "").Length > 30
            || (request.GroupName ?? "").Length > 50)
        {
            throw new InvalidCustomerException("公司、国家、职务、电话或客户组字段过长。");
        }

        var start = ParseDate(request.AuthStartDate, "授权开始日期");
        var end = ParseDate(request.AuthEndDate, "授权结束日期");
        if (start is not null && end is not null && start > end)
        {
            throw new InvalidCustomerException("授权开始日期不能晚于授权结束日期。");
        }
    }

    private static DateOnly? ParseDate(string? value, string fieldName)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        if (!DateOnly.TryParse(value.Trim(), out var date))
        {
            throw new InvalidCustomerException($"{fieldName}格式不正确，请用 YYYY-MM-DD。");
        }

        return date;
    }

    private static string? NormalizeDate(string? value)
    {
        var date = ParseDate(value, "授权日期");
        return date?.ToString("yyyy-MM-dd");
    }

    public async Task<CustomerRecord> CreateAsync(CreateCustomerRequest request, string source)
    {
        ValidateCommon(request, requirePassword: true);
        var username = request.Username.Trim();
        var now = DateTimeOffset.UtcNow;
        var record = new CustomerRecord
        {
            Username = username,
            PasswordHash = PasswordHasher.Generate(request.Password),
            CompanyName = request.CompanyName ?? "",
            Country = request.Country ?? "",
            JobTitle = request.JobTitle ?? "",
            Phone = request.Phone ?? "",
            AuthStartDate = NormalizeDate(request.AuthStartDate),
            AuthEndDate = NormalizeDate(request.AuthEndDate),
            Status = "Normal",
            Source = source,
            GroupName = request.GroupName ?? "",
            CreatedAt = now,
            UpdatedAt = now,
        };

        try
        {
            await using var connection = new SqliteConnection($"Data Source={_databasePath}");
            await connection.OpenAsync();
            await using var command = connection.CreateCommand();
            command.CommandText = """
                INSERT INTO Customers
                    (Username, PasswordHash, CompanyName, Country, JobTitle, Phone,
                     AuthStartDate, AuthEndDate, Status, Source, GroupName, LastLoginAt, CreatedAt, UpdatedAt)
                VALUES
                    ($username, $hash, $company, $country, $job, $phone,
                     $start, $end, $status, $source, $group, NULL, $created, $updated);
                SELECT last_insert_rowid();
                """;
            command.Parameters.AddWithValue("$username", record.Username);
            command.Parameters.AddWithValue("$hash", record.PasswordHash);
            command.Parameters.AddWithValue("$company", record.CompanyName);
            command.Parameters.AddWithValue("$country", record.Country);
            command.Parameters.AddWithValue("$job", record.JobTitle);
            command.Parameters.AddWithValue("$phone", record.Phone);
            command.Parameters.AddWithValue("$start", record.AuthStartDate ?? (object)DBNull.Value);
            command.Parameters.AddWithValue("$end", record.AuthEndDate ?? (object)DBNull.Value);
            command.Parameters.AddWithValue("$status", record.Status);
            command.Parameters.AddWithValue("$source", record.Source);
            command.Parameters.AddWithValue("$group", record.GroupName);
            command.Parameters.AddWithValue("$created", record.CreatedAt.ToString("o"));
            command.Parameters.AddWithValue("$updated", record.UpdatedAt.ToString("o"));
            record.Id = (long)(await command.ExecuteScalarAsync() ?? 0L);
        }
        catch (SqliteException ex) when (ex.SqliteErrorCode == 19)
        {
            throw new DuplicateCustomerException($"用户名已存在：{username}，请换一个邮箱再注册。");
        }

        return record;
    }

    public async Task<CustomerRecord?> GetByIdAsync(long id)
    {
        var all = await QueryAsync("SELECT * FROM Customers WHERE Id = $id", ("$id", id));
        return all.FirstOrDefault();
    }

    public async Task<CustomerRecord?> GetByUsernameAsync(string username)
    {
        var all = await QueryAsync("SELECT * FROM Customers WHERE Username = $username", ("$username", username.Trim()));
        return all.FirstOrDefault();
    }

    public async Task<PagedResult<CustomerDto>> ListAsync(string? username, string? company, string? country, string? status, int page, int pageSize)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var where = new List<string>();
        var parameters = new List<(string, object)>();
        if (!string.IsNullOrWhiteSpace(username))
        {
            where.Add("Username LIKE $username");
            parameters.Add(("$username", $"%{username.Trim()}%"));
        }

        if (!string.IsNullOrWhiteSpace(company))
        {
            where.Add("CompanyName LIKE $company");
            parameters.Add(("$company", $"%{company.Trim()}%"));
        }

        if (!string.IsNullOrWhiteSpace(country))
        {
            where.Add("Country = $country");
            parameters.Add(("$country", country.Trim()));
        }

        if (!string.IsNullOrWhiteSpace(status))
        {
            where.Add("Status = $status");
            parameters.Add(("$status", status.Trim()));
        }

        var whereSql = where.Count == 0 ? "" : " WHERE " + string.Join(" AND ", where);

        long total;
        await using (var connection = new SqliteConnection($"Data Source={_databasePath}"))
        {
            await connection.OpenAsync();
            await using var command = connection.CreateCommand();
            command.CommandText = $"SELECT COUNT(*) FROM Customers{whereSql}";
            foreach (var (name, value) in parameters)
            {
                command.Parameters.AddWithValue(name, value);
            }

            total = (long)(await command.ExecuteScalarAsync() ?? 0L);
        }

        var offset = (page - 1) * pageSize;
        var records = await QueryAsync(
            $"SELECT * FROM Customers{whereSql} ORDER BY CreatedAt DESC, Id DESC LIMIT $limit OFFSET $offset",
            parameters.Concat(new[] { ("$limit", (object)pageSize), ("$offset", (object)offset) }).ToArray());

        return new PagedResult<CustomerDto>
        {
            Items = records.Select(ToDto).ToList(),
            Total = total,
            Page = page,
            PageSize = pageSize,
        };
    }

    public async Task<CustomerDto?> UpdateAsync(long id, UpdateCustomerRequest request)
    {
        var record = await GetByIdAsync(id);
        if (record is null)
        {
            return null;
        }

        // 复用创建时的字段校验，但不校验用户名和密码。
        ValidateCommon(new CreateCustomerRequest
        {
            Username = record.Username,
            Password = "placeholder-password",
            CompanyName = request.CompanyName,
            Country = request.Country,
            JobTitle = request.JobTitle,
            Phone = request.Phone,
            AuthStartDate = request.AuthStartDate,
            AuthEndDate = request.AuthEndDate,
            GroupName = request.GroupName,
        }, requirePassword: false);

        record.CompanyName = request.CompanyName ?? "";
        record.Country = request.Country ?? "";
        record.JobTitle = request.JobTitle ?? "";
        record.Phone = request.Phone ?? "";
        record.AuthStartDate = NormalizeDate(request.AuthStartDate);
        record.AuthEndDate = NormalizeDate(request.AuthEndDate);
        record.GroupName = request.GroupName ?? "";
        record.UpdatedAt = DateTimeOffset.UtcNow;

        await using var connection = new SqliteConnection($"Data Source={_databasePath}");
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = """
            UPDATE Customers SET
                CompanyName = $company, Country = $country, JobTitle = $job, Phone = $phone,
                AuthStartDate = $start, AuthEndDate = $end, GroupName = $group, UpdatedAt = $updated
            WHERE Id = $id
            """;
        command.Parameters.AddWithValue("$company", record.CompanyName);
        command.Parameters.AddWithValue("$country", record.Country);
        command.Parameters.AddWithValue("$job", record.JobTitle);
        command.Parameters.AddWithValue("$phone", record.Phone);
        command.Parameters.AddWithValue("$start", record.AuthStartDate ?? (object)DBNull.Value);
        command.Parameters.AddWithValue("$end", record.AuthEndDate ?? (object)DBNull.Value);
        command.Parameters.AddWithValue("$group", record.GroupName);
        command.Parameters.AddWithValue("$updated", record.UpdatedAt.ToString("o"));
        command.Parameters.AddWithValue("$id", id);
        await command.ExecuteNonQueryAsync();
        return ToDto(record);
    }

    public async Task<bool> ResetPasswordAsync(long id, string newPassword)
    {
        newPassword ??= "";
        if (newPassword.Length < 8)
        {
            throw new InvalidCustomerException("新密码至少 8 位。");
        }

        var record = await GetByIdAsync(id);
        if (record is null)
        {
            return false;
        }

        await using var connection = new SqliteConnection($"Data Source={_databasePath}");
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = "UPDATE Customers SET PasswordHash = $hash, UpdatedAt = $updated WHERE Id = $id";
        command.Parameters.AddWithValue("$hash", PasswordHasher.Generate(newPassword));
        command.Parameters.AddWithValue("$updated", DateTimeOffset.UtcNow.ToString("o"));
        command.Parameters.AddWithValue("$id", id);
        await command.ExecuteNonQueryAsync();
        return true;
    }

    public async Task<CustomerDto?> SetStatusAsync(long id, string status)
    {
        if (status is not ("Normal" or "Disabled"))
        {
            throw new InvalidCustomerException("状态只能是 Normal 或 Disabled。");
        }

        var record = await GetByIdAsync(id);
        if (record is null)
        {
            return null;
        }

        record.Status = status;
        record.UpdatedAt = DateTimeOffset.UtcNow;
        await using var connection = new SqliteConnection($"Data Source={_databasePath}");
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = "UPDATE Customers SET Status = $status, UpdatedAt = $updated WHERE Id = $id";
        command.Parameters.AddWithValue("$status", status);
        command.Parameters.AddWithValue("$updated", record.UpdatedAt.ToString("o"));
        command.Parameters.AddWithValue("$id", id);
        await command.ExecuteNonQueryAsync();
        return ToDto(record);
    }

    public async Task UpdateLastLoginAsync(long id)
    {
        await using var connection = new SqliteConnection($"Data Source={_databasePath}");
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = "UPDATE Customers SET LastLoginAt = $at, UpdatedAt = $updated WHERE Id = $id";
        command.Parameters.AddWithValue("$at", DateTimeOffset.UtcNow.ToString("o"));
        command.Parameters.AddWithValue("$updated", DateTimeOffset.UtcNow.ToString("o"));
        command.Parameters.AddWithValue("$id", id);
        await command.ExecuteNonQueryAsync();
    }

    public async Task<CustomerRecord> ValidateLoginAsync(string username, string password)
    {
        var record = await GetByUsernameAsync(username);
        if (record is null || !PasswordHasher.Verify(password, record.PasswordHash))
        {
            // 故意不区分是用户名错还是密码错。
            throw new CustomerLoginFailedException("用户名或密码不正确。");
        }

        if (record.Status != "Normal")
        {
            throw new CustomerLoginFailedException("账号已禁用，请联系管理员。");
        }

        if (record.AuthEndDate is not null
            && DateOnly.TryParse(record.AuthEndDate, out var end)
            && DateOnly.FromDateTime(DateTime.UtcNow) > end)
        {
            throw new CustomerLoginFailedException("授权已过期，请联系管理员。");
        }

        if (record.AuthStartDate is not null
            && DateOnly.TryParse(record.AuthStartDate, out var start)
            && DateOnly.FromDateTime(DateTime.UtcNow) < start)
        {
            throw new CustomerLoginFailedException("授权尚未开始，请联系管理员。");
        }

        return record;
    }

    public CustomerDto ToDto(CustomerRecord record) => new()
    {
        Id = record.Id,
        Username = record.Username,
        CompanyName = record.CompanyName,
        Country = record.Country,
        JobTitle = record.JobTitle,
        Phone = record.Phone,
        AuthStartDate = record.AuthStartDate,
        AuthEndDate = record.AuthEndDate,
        Status = record.Status,
        Source = record.Source,
        GroupName = record.GroupName,
        LastLoginAt = record.LastLoginAt,
        CreatedAt = record.CreatedAt,
        UpdatedAt = record.UpdatedAt,
    };

    private async Task<List<CustomerRecord>> QueryAsync(string sql, params (string Name, object Value)[] parameters)
    {
        var results = new List<CustomerRecord>();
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
            string? GetText(string column) =>
                reader.IsDBNull(reader.GetOrdinal(column)) ? null : reader.GetString(reader.GetOrdinal(column));

            results.Add(new CustomerRecord
            {
                Id = reader.GetInt64(reader.GetOrdinal("Id")),
                Username = reader.GetString(reader.GetOrdinal("Username")),
                PasswordHash = reader.GetString(reader.GetOrdinal("PasswordHash")),
                CompanyName = reader.GetString(reader.GetOrdinal("CompanyName")),
                Country = reader.GetString(reader.GetOrdinal("Country")),
                JobTitle = reader.GetString(reader.GetOrdinal("JobTitle")),
                Phone = reader.GetString(reader.GetOrdinal("Phone")),
                AuthStartDate = GetText("AuthStartDate"),
                AuthEndDate = GetText("AuthEndDate"),
                Status = reader.GetString(reader.GetOrdinal("Status")),
                Source = reader.GetString(reader.GetOrdinal("Source")),
                GroupName = reader.GetString(reader.GetOrdinal("GroupName")),
                LastLoginAt = GetText("LastLoginAt") is string lastLogin ? DateTimeOffset.Parse(lastLogin) : null,
                CreatedAt = DateTimeOffset.Parse(reader.GetString(reader.GetOrdinal("CreatedAt"))),
                UpdatedAt = DateTimeOffset.Parse(reader.GetString(reader.GetOrdinal("UpdatedAt"))),
            });
        }

        return results;
    }
}
