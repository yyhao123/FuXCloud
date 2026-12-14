using System.Net;
using System.Net.Mail;

namespace CloudApi.Services;

// QQ 邮箱发件：用 System.Net.Mail 内置实现，不引第三方邮件库。
// 注意：QQ 的密码字段填的是邮箱授权码，不是 QQ 登录密码。
// QQ 465 端口是隐式 SSL，SmtpClient 不支持隐式 SSL，所以默认用 587 + STARTTLS，
// QQ 同样支持 587；如果以后换服务商，改配置里的 Host/Port 即可。
public interface IEmailSender
{
    bool IsConfigured { get; }
    Task SendVerificationCodeAsync(string toEmail, string code, int expiresMinutes);
}

public sealed class SmtpEmailSender : IEmailSender
{
    private readonly string _host;
    private readonly int _port;
    private readonly bool _enableSsl;
    private readonly string _username;
    private readonly string _password;
    private readonly string _from;
    private readonly ILogger<SmtpEmailSender> _logger;

    public SmtpEmailSender(IConfiguration configuration, ILogger<SmtpEmailSender> logger)
    {
        _host = configuration["Spark:Smtp:Host"] ?? "smtp.qq.com";
        _port = configuration.GetValue<int>("Spark:Smtp:Port", 587);
        _enableSsl = configuration.GetValue<bool>("Spark:Smtp:EnableSsl", true);
        _username = configuration["Spark:Smtp:Username"] ?? "";
        _password = configuration["Spark:Smtp:Password"] ?? "";
        _from = configuration["Spark:Smtp:From"] ?? "";
        _logger = logger;
    }

    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(_host)
        && !string.IsNullOrWhiteSpace(_username)
        && !string.IsNullOrWhiteSpace(_password);

    public async Task SendVerificationCodeAsync(string toEmail, string code, int expiresMinutes)
    {
        var from = string.IsNullOrWhiteSpace(_from) ? _username : _from;
        using var message = new MailMessage
        {
            From = new MailAddress(from),
            Subject = "Spark 注册验证码",
            Body = $"您的注册验证码是 {code}，{expiresMinutes} 分钟内有效，请勿转发给他人。",
            IsBodyHtml = false,
        };
        message.To.Add(new MailAddress(toEmail));

        using var client = new SmtpClient(_host, _port)
        {
            EnableSsl = _enableSsl,
            Credentials = new NetworkCredential(_username, _password),
            DeliveryMethod = SmtpDeliveryMethod.Network,
        };

        try
        {
            await client.SendMailAsync(message);
        }
        catch (Exception ex)
        {
            // 只记“发失败了”，绝不记验证码本身，日志里不能出现验证码。
            _logger.LogWarning(ex, "验证码邮件发送失败，收件人：{Email}", toEmail);
            throw;
        }
    }
}
