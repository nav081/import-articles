using System.Net;
using System.Net.Mail;
using ImportArticles.Api.Domain;

namespace ImportArticles.Api.Services;

public interface IEmailSender
{
    Task SendPasswordResetOtpAsync(string toEmail, string displayName, string otp, int expiryMinutes, CancellationToken ct);

    /// <summary>Sends a plain test message so an admin can confirm the mail settings work.</summary>
    Task SendTestAsync(string toEmail, CancellationToken ct);
}

/// <summary>Sends mail using the SMTP settings stored in the admin panel.</summary>
public class SmtpEmailSender(EmailSettingsService settings, ILogger<SmtpEmailSender> logger) : IEmailSender
{
    public async Task SendPasswordResetOtpAsync(string toEmail, string displayName, string otp, int expiryMinutes, CancellationToken ct)
    {
        var smtp = await settings.GetAsync(ct);
        if (string.IsNullOrWhiteSpace(smtp.Host) || string.IsNullOrWhiteSpace(smtp.UserName))
        {
            if (!smtp.ConsoleFallback)
                throw new InvalidOperationException("Email is not configured. Ask an admin to set it up in the admin panel.");

            logger.LogWarning("Email is not configured. Password reset code for {Email}: {Otp}", toEmail, otp);
            return;
        }

        var body = $"Hi {displayName},\n\n" +
                   $"Your password reset code is {otp}. It expires in {expiryMinutes} minutes.\n\n" +
                   "If you did not request a reset, you can ignore this email.";
        await SendAsync(smtp, toEmail, "Your password reset code", body, ct);
    }

    public async Task SendTestAsync(string toEmail, CancellationToken ct)
    {
        var smtp = await settings.GetAsync(ct);
        if (string.IsNullOrWhiteSpace(smtp.Host) || string.IsNullOrWhiteSpace(smtp.UserName))
            throw new InvalidOperationException("Enter the mail server host and username before sending a test.");

        await SendAsync(smtp, toEmail, "Test email from Import Articles",
            "This is a test message. Your mail settings are working.", ct);
    }

    private static async Task SendAsync(EmailSettings smtp, string toEmail, string subject, string body, CancellationToken ct)
    {
        using var message = new MailMessage
        {
            From = new MailAddress(string.IsNullOrWhiteSpace(smtp.FromAddress) ? smtp.UserName : smtp.FromAddress, smtp.FromName),
            Subject = subject,
            Body = body,
        };
        message.To.Add(toEmail);

        using var client = new SmtpClient(smtp.Host, smtp.Port)
        {
            EnableSsl = smtp.EnableSsl,
            Credentials = new NetworkCredential(smtp.UserName, smtp.Password),
        };
        await client.SendMailAsync(message, ct);
    }
}
