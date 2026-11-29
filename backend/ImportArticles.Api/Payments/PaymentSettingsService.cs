using ImportArticles.Api.Data;
using ImportArticles.Api.Domain;
using ImportArticles.Api.Security;
using MongoDB.Driver;

namespace ImportArticles.Api.Payments;

/// <summary>Reads and writes gateway credentials that admins manage from the admin panel. Secrets are encrypted at rest.</summary>
public class PaymentSettingsService(AppDb db, IEnumerable<IPaymentGateway> gateways, SecretProtector protector)
{
    public IReadOnlyList<IPaymentGateway> All => gateways.ToList();

    public IPaymentGateway? Find(string? name) =>
        gateways.FirstOrDefault(g => g.Name == name?.ToLowerInvariant());

    public async Task<PaymentSettings> GetAsync(string gateway, CancellationToken ct = default)
    {
        var stored = await db.PaymentSettings.Find(s => s.Gateway == gateway).FirstOrDefaultAsync(ct);
        if (stored is null) return new PaymentSettings { Gateway = gateway };

        stored.SecretKey = protector.Unprotect(stored.EncryptedSecret);
        return stored;
    }

    /// <summary>Gateways that are enabled, have credentials, and accept the currency.</summary>
    public async Task<IReadOnlyList<IPaymentGateway>> AvailableAsync(string currency, CancellationToken ct = default)
    {
        var result = new List<IPaymentGateway>();
        foreach (var gateway in gateways)
        {
            if (!gateway.SupportsCurrency(currency)) continue;
            var settings = await GetAsync(gateway.Name, ct);
            if (settings.Enabled && gateway.HasCredentials(settings)) result.Add(gateway);
        }
        return result;
    }

    public async Task<PaymentSettings> UpdateAsync(string gateway, PaymentSettings settings, CancellationToken ct = default)
    {
        settings.Gateway = gateway;
        settings.UpdatedAt = DateTime.UtcNow;
        var document = new PaymentSettings
        {
            Gateway = gateway,
            Enabled = settings.Enabled,
            PublicKey = settings.PublicKey,
            Environment = settings.Environment,
            EncryptedSecret = protector.Protect(settings.SecretKey),
            UpdatedAt = settings.UpdatedAt
        };
        await db.PaymentSettings.ReplaceOneAsync(
            s => s.Gateway == gateway,
            document,
            new ReplaceOptions { IsUpsert = true },
            ct);
        return settings;
    }
}
