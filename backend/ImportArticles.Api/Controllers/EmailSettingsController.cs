using ImportArticles.Api.Contracts;
using ImportArticles.Api.Domain;
using ImportArticles.Api.Security;
using ImportArticles.Api.Services;
using Microsoft.AspNetCore.Mvc;

namespace ImportArticles.Api.Controllers;

[ApiController]
[Route("api/admin/email")]
[RequiresPermission(Permissions.EmailManage)]
public class EmailSettingsController(EmailSettingsService settings, IEmailSender sender, AuditService audit, ILogger<EmailSettingsController> logger) : ControllerBase
{
    private string ActorId => User.FindFirst(System.IdentityModel.Tokens.Jwt.JwtRegisteredClaimNames.Sub)?.Value ?? "";

    [HttpGet]
    public async Task<ActionResult<EmailSettingsDto>> Get(CancellationToken ct) =>
        Ok(ToDto(await settings.GetAsync(ct)));

    [HttpPut]
    public async Task<ActionResult<EmailSettingsDto>> Update(UpdateEmailSettingsRequest request, CancellationToken ct)
    {
        if (request.Port is < 1 or > 65535)
            return BadRequest(new { error = "Port must be between 1 and 65535." });

        var current = await settings.GetAsync(ct);
        var updated = new EmailSettings
        {
            Host = request.Host.Trim(),
            Port = request.Port,
            EnableSsl = request.EnableSsl,
            UserName = request.UserName.Trim(),
            // A blank password keeps the stored one, so the UI never has to send it back.
            Password = string.IsNullOrWhiteSpace(request.Password) ? current.Password : request.Password.Trim(),
            FromAddress = request.FromAddress.Trim(),
            FromName = string.IsNullOrWhiteSpace(request.FromName) ? "Import Articles" : request.FromName.Trim(),
            ConsoleFallback = request.ConsoleFallback,
        };

        var saved = await settings.UpdateAsync(updated, ct);
        await audit.RecordAsync(ActorId, "email.update", updated.Host,
            $"port={updated.Port} ssl={updated.EnableSsl} consoleFallback={updated.ConsoleFallback}", ct);
        return Ok(ToDto(saved));
    }

    [HttpPost("test")]
    public async Task<IActionResult> SendTest(SendTestEmailRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.To) || !request.To.Contains('@'))
            return BadRequest(new { error = "Enter a valid email address to send the test to." });

        try
        {
            await sender.SendTestAsync(request.To.Trim(), ct);
            return Ok(new { message = $"Test email sent to {request.To.Trim()}." });
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.Net.Mail.SmtpException)
        {
            logger.LogWarning(ex, "Test email to {To} failed", request.To);
            return BadRequest(new { error = ex.Message });
        }
    }

    private static EmailSettingsDto ToDto(EmailSettings s) => new(
        Host: s.Host,
        Port: s.Port,
        EnableSsl: s.EnableSsl,
        UserName: s.UserName,
        HasPassword: !string.IsNullOrEmpty(s.Password),
        FromAddress: s.FromAddress,
        FromName: s.FromName,
        ConsoleFallback: s.ConsoleFallback,
        Ready: !string.IsNullOrWhiteSpace(s.Host) && !string.IsNullOrWhiteSpace(s.UserName),
        UpdatedAt: s.UpdatedAt == default ? null : s.UpdatedAt);
}
