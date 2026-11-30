using ImportArticles.Api.Contracts;
using ImportArticles.Api.Domain;
using ImportArticles.Api.Payments;
using ImportArticles.Api.Security;
using ImportArticles.Api.Services;
using Microsoft.AspNetCore.Mvc;

namespace ImportArticles.Api.Controllers;

[ApiController]
[Route("api/admin/payments")]
[RequiresPermission(Permissions.PaymentsManage)]
public class PaymentSettingsController(PaymentSettingsService payments, AuditService audit) : ControllerBase
{
    private string ActorId => User.FindFirst(System.IdentityModel.Tokens.Jwt.JwtRegisteredClaimNames.Sub)?.Value ?? "";

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<PaymentGatewayDto>>> List(CancellationToken ct)
    {
        var result = new List<PaymentGatewayDto>();
        foreach (var gateway in payments.All)
        {
            var settings = await payments.GetAsync(gateway.Name, ct);
            result.Add(ToDto(gateway, settings));
        }
        return Ok(result);
    }

    [HttpPut("{gateway}")]
    public async Task<ActionResult<PaymentGatewayDto>> Update(string gateway, UpdatePaymentSettingsRequest request, CancellationToken ct)
    {
        var impl = payments.Find(gateway);
        if (impl is null) return NotFound();

        var current = await payments.GetAsync(impl.Name, ct);
        var updated = new PaymentSettings
        {
            Gateway = impl.Name,
            Enabled = request.Enabled,
            PublicKey = request.PublicKey?.Trim() ?? current.PublicKey,
            // A blank secret keeps the stored one, so the UI never has to send it back.
            SecretKey = string.IsNullOrWhiteSpace(request.SecretKey) ? current.SecretKey : request.SecretKey.Trim(),
            Environment = NormalizeEnvironment(request.Environment, current.Environment),
        };

        if (updated.Enabled && !impl.HasCredentials(updated))
            return BadRequest(new { error = $"Add the {impl.DisplayName} keys before enabling it." });

        var saved = await payments.UpdateAsync(impl.Name, updated, ct);
        await audit.RecordAsync(ActorId, "payment.update", impl.Name,
            $"enabled={updated.Enabled} env={updated.Environment} keysChanged={!string.IsNullOrWhiteSpace(request.SecretKey)}", ct);
        return Ok(ToDto(impl, saved));
    }

    private static string NormalizeEnvironment(string? requested, string fallback) =>
        requested?.Trim().ToLowerInvariant() switch
        {
            "live" => "live",
            "sandbox" => "sandbox",
            _ => string.IsNullOrWhiteSpace(fallback) ? "sandbox" : fallback,
        };

    private static PaymentGatewayDto ToDto(IPaymentGateway gateway, PaymentSettings settings) => new(
        Gateway: gateway.Name,
        DisplayName: gateway.DisplayName,
        Enabled: settings.Enabled,
        SupportsInr: gateway.SupportsCurrency("INR"),
        SupportsUsd: gateway.SupportsCurrency("USD"),
        PublicKey: settings.PublicKey,
        HasSecret: !string.IsNullOrEmpty(settings.SecretKey),
        SecretHint: Mask(settings.SecretKey),
        Environment: settings.Environment,
        Ready: settings.Enabled && gateway.HasCredentials(settings),
        UpdatedAt: settings.UpdatedAt == default ? null : settings.UpdatedAt);

    private static string Mask(string secret) =>
        secret.Length <= 4 ? "" : $"••••{secret[^4..]}";
}
