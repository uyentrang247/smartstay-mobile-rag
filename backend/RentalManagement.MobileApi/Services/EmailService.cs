using System.Net;
using System.Net.Mail;
using RentalManagement.MobileApi.Data;
using RentalManagement.MobileApi.Models.Entities;

namespace RentalManagement.MobileApi.Services;

public interface IEmailSender
{
    /// <summary>false khi chưa cấu hình SMTP.</summary>
    bool IsConfigured { get; }
    Task SendAsync(string recipient, string subject, string body, CancellationToken cancellationToken);
}

/// <summary>Gửi email qua SMTP thật. Mật khẩu đặt bằng user-secrets "Smtp:Password", không commit.</summary>
public class SmtpEmailSender(IConfiguration configuration) : IEmailSender
{
    private static readonly TimeSpan SendTimeout = TimeSpan.FromSeconds(20);
    private readonly IConfigurationSection _smtp = configuration.GetSection("Smtp");

    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(_smtp["Host"]) &&
        !string.IsNullOrWhiteSpace(_smtp["FromEmail"]) &&
        !string.IsNullOrWhiteSpace(_smtp["Password"]);

    public async Task SendAsync(string recipient, string subject, string body, CancellationToken cancellationToken)
    {
        var from = _smtp["FromEmail"]!;
        using var client = new SmtpClient(_smtp["Host"], _smtp.GetValue("Port", 587))
        {
            EnableSsl = _smtp.GetValue("EnableSsl", true),
            Credentials = new NetworkCredential(from, _smtp["Password"])
        };
        using var message = new MailMessage(new MailAddress(from, _smtp["FromName"]), new MailAddress(recipient))
        {
            Subject = subject,
            Body = body
        };
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(SendTimeout);
        await client.SendMailAsync(message, timeout.Token);
    }
}

public static class EmailStatuses
{
    public const string Sent = "SENT";
    public const string Failed = "FAILED";
    public const string Skipped = "SKIPPED";
}

/// <summary>
/// Gửi email và luôn ghi lại kết quả vào EmailLogs. Lỗi SMTP không bao giờ ném ra ngoài,
/// và nội dung email (có mật khẩu tạm) không được lưu vào log.
/// </summary>
public class EmailService(AppDbContext db, IEmailSender sender, ILogger<EmailService> logger)
{
    public async Task<bool> SendAsync(User recipient, string subject, string body, CancellationToken cancellationToken = default)
    {
        var log = new EmailLog { UserId = recipient.Id, Recipient = recipient.Email, Subject = subject };
        if (!sender.IsConfigured)
        {
            log.Status = EmailStatuses.Skipped;
            log.Error = "Chưa cấu hình SMTP.";
        }
        else
        {
            try
            {
                await sender.SendAsync(recipient.Email, subject, body, cancellationToken);
                log.Status = EmailStatuses.Sent;
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Không gửi được email cho UserId={UserId}", recipient.Id);
                log.Status = EmailStatuses.Failed;
                log.Error = ex.Message;
            }
        }

        db.EmailLogs.Add(log);
        await db.SaveChangesAsync(CancellationToken.None);
        return log.Status == EmailStatuses.Sent;
    }
}
