using System.Net.Mail;
using System.Security.Cryptography;
using CloudApi.Models;
using Microsoft.Data.Sqlite;

namespace CloudApi.Services;

public sealed class VerificationCodeException : Exception
{
    public VerificationCodeException(string message)
        : base(message)
    {
    }
}

public interface IVerificationCodeService
{
    Task InitializeAsync();
    Task SendAsync(string email);
    Task VerifyAsync(string email, string code);
}

public sealed class VerificationCodeService : IVerificationCodeService
{
    private readonly string _databasePath;
    private readonly IEmailSender _emailSender;
    private readonly int _expiresMinutes;
    private readonly int _cooldownSeconds;
    private readonly int _maxSendsPerHour;
    private readonly int _maxAttempts;
    private readonly ILogger<VerificationCodeService> _logger;

    public VerificationCodeService(
        IWebHostEnvironment environment,
        IConfiguration configuration,
        IEmailSender emailSender,
        ILogger<VerificationCodeService> logger)
    {
        var configured = configuration["Releases:DatabasePath"];
        var value = string.IsNullOrWhiteSpace(configured) ? "data/cloudapi.db" : configured;
        _databasePath = Path.IsPathRooted(value)
            ? value
            : Path.Combine(environment.ContentRootPath, value);
        _emailSender = emailSender;
        _expiresMinutes = configuration.GetValue<int>("Spark:VerificationCode:ExpiresMinutes", 10);
        _cooldownSeconds = configuration.GetValue<int>("Spark:VerificationCode:ResendCooldownSeconds", 60);
        _maxSendsPerHour = configuration.GetValue<int>("Spark:VerificationCode:MaxSendsPerHour", 5);
        _maxAttempts = configuration.GetValue<int>("Spark:VerificationCode:MaxAttempts", 5);
        _logger = logger;
    }

    public async Task InitializeAsync()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_databasePath)!);
        await using var connection = new SqliteConnection($"Data Source={_databasePath}");
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = """
            CREATE TABLE IF NOT EXISTS VerificationCodes (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                Email TEXT NOT NULL,
                CodeHash TEXT NOT NULL,
                ExpiresAt TEXT NOT NULL,
                Used INTEGER NOT NULL DEFAULT 0,
                Attempts INTEGER NOT NULL DEFAULT 0,
                CreatedAt TEXT NOT NULL
            );
            CREATE INDEX IF NOT EXISTS IX_VerificationCodes_Email ON VerificationCodes(Email);
            """;
        await command.ExecuteNonQueryAsync();
    }

    public async Task SendAsync(string email)
    {
        email = (email ?? "").Trim();
        try
        {
            _ = new MailAddress(email);
        }
        catch
        {
            throw new VerificationCodeException("邮箱格式不正确。");
        }

        if (!_emailSender.IsConfigured)
        {
            throw new VerificationCodeException("邮件服务未配置，请联系管理员。");
        }

        var now = DateTimeOffset.UtcNow;
        await using var connection = new SqliteConnection($"Data Source={_databasePath}");
        await connection.OpenAsync();

        // 60 秒内只能发一次，1 小时内最多 5 次，防止被刷邮箱。
        await using (var command = connection.CreateCommand())
        {
            command.CommandText = """
                SELECT COUNT(*) FROM VerificationCodes
                WHERE Email = $email AND CreatedAt >= $since
                """;
            command.Parameters.AddWithValue("$email", email);
            command.Parameters.AddWithValue("$since", now.AddSeconds(-_cooldownSeconds).ToString("o"));
            var recent = (long)(await command.ExecuteScalarAsync() ?? 0L);
            if (recent > 0)
            {
                throw new VerificationCodeException("发送太频繁，请 60 秒后再试。");
            }
        }

        await using (var command = connection.CreateCommand())
        {
            command.CommandText = """
                SELECT COUNT(*) FROM VerificationCodes
                WHERE Email = $email AND CreatedAt >= $since
                """;
            command.Parameters.AddWithValue("$email", email);
            command.Parameters.AddWithValue("$since", now.AddHours(-1).ToString("o"));
            var hourly = (long)(await command.ExecuteScalarAsync() ?? 0L);
            if (hourly >= _maxSendsPerHour)
            {
                throw new VerificationCodeException("发送次数过多，请 1 小时后再试。");
            }
        }

        // 6 位数字验证码，10 分钟有效。旧的未用验证码先作废，避免多个码同时有效。
        var code = RandomNumberGenerator.GetInt32(0, 1000000).ToString("D6");
        await using (var command = connection.CreateCommand())
        {
            command.CommandText = "UPDATE VerificationCodes SET Used = 1 WHERE Email = $email AND Used = 0";
            command.Parameters.AddWithValue("$email", email);
            await command.ExecuteNonQueryAsync();
        }

        await using (var command = connection.CreateCommand())
        {
            command.CommandText = """
                INSERT INTO VerificationCodes (Email, CodeHash, ExpiresAt, Used, Attempts, CreatedAt)
                VALUES ($email, $hash, $expires, 0, 0, $created)
                """;
            command.Parameters.AddWithValue("$email", email);
            command.Parameters.AddWithValue("$hash", PasswordHasher.Generate(code));
            command.Parameters.AddWithValue("$expires", now.AddMinutes(_expiresMinutes).ToString("o"));
            command.Parameters.AddWithValue("$created", now.ToString("o"));
            await command.ExecuteNonQueryAsync();
        }

        // 邮件发失败时，把刚写入的这条码也作废，否则用户拿不到码却占了一次名额。
        try
        {
            await _emailSender.SendVerificationCodeAsync(email, code, _expiresMinutes);
        }
        catch
        {
            await using var command = connection.CreateCommand();
            command.CommandText = """
                UPDATE VerificationCodes SET Used = 1
                WHERE Email = $email AND CreatedAt = $created
                """;
            command.Parameters.AddWithValue("$email", email);
            command.Parameters.AddWithValue("$created", now.ToString("o"));
            await command.ExecuteNonQueryAsync();
            throw new VerificationCodeException("验证码发送失败，请稍后再试。");
        }

        _logger.LogInformation("验证码已发送，收件人：{Email}", email);
    }

    public async Task VerifyAsync(string email, string code)
    {
        email = (email ?? "").Trim();
        code = (code ?? "").Trim();
        if (email.Length == 0 || code.Length == 0)
        {
            throw new VerificationCodeException("邮箱和验证码不能为空。");
        }

        await using var connection = new SqliteConnection($"Data Source={_databasePath}");
        await connection.OpenAsync();
        VerificationCodeRecord? record = null;
        await using (var selectCommand = connection.CreateCommand())
        {
            selectCommand.CommandText = """
                SELECT * FROM VerificationCodes
                WHERE Email = $email AND Used = 0
                ORDER BY CreatedAt DESC, Id DESC LIMIT 1
                """;
            selectCommand.Parameters.AddWithValue("$email", email);
            await using var reader = await selectCommand.ExecuteReaderAsync();
            if (await reader.ReadAsync())
            {
                record = new VerificationCodeRecord
                {
                    Id = reader.GetInt64(reader.GetOrdinal("Id")),
                    Email = reader.GetString(reader.GetOrdinal("Email")),
                    CodeHash = reader.GetString(reader.GetOrdinal("CodeHash")),
                    ExpiresAt = DateTimeOffset.Parse(reader.GetString(reader.GetOrdinal("ExpiresAt"))),
                    Used = reader.GetInt64(reader.GetOrdinal("Used")) == 1,
                    Attempts = (int)reader.GetInt64(reader.GetOrdinal("Attempts")),
                    CreatedAt = DateTimeOffset.Parse(reader.GetString(reader.GetOrdinal("CreatedAt"))),
                };
            }
        }

        if (record is null)
        {
            throw new VerificationCodeException("验证码不正确或已失效，请重新获取。");
        }

        if (record.Attempts >= _maxAttempts)
        {
            throw new VerificationCodeException("验证码尝试次数过多，请重新获取。");
        }

        if (DateTimeOffset.UtcNow > record.ExpiresAt)
        {
            throw new VerificationCodeException("验证码已过期，请重新获取。");
        }

        if (!PasswordHasher.Verify(code, record.CodeHash))
        {
            await using var attemptCommand = connection.CreateCommand();
            attemptCommand.CommandText = "UPDATE VerificationCodes SET Attempts = Attempts + 1 WHERE Id = $id";
            attemptCommand.Parameters.AddWithValue("$id", record.Id);
            await attemptCommand.ExecuteNonQueryAsync();
            throw new VerificationCodeException("验证码不正确。");
        }

        await using var usedCommand = connection.CreateCommand();
        usedCommand.CommandText = "UPDATE VerificationCodes SET Used = 1 WHERE Id = $id";
        usedCommand.Parameters.AddWithValue("$id", record.Id);
        await usedCommand.ExecuteNonQueryAsync();
    }
}
