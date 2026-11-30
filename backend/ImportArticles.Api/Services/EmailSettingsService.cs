using ImportArticles.Api.Data;
using ImportArticles.Api.Domain;
using ImportArticles.Api.Security;
using MongoDB.Driver;

namespace ImportArticles.Api.Services;

/// <summary>Reads and writes the mail server settings that admins manage from the admin panel. The password is encrypted at rest.</summary>
public class EmailSettingsService(AppDb db, SecretProtector protector)
{
    public async Task<EmailSettings> GetAsync(CancellationToken ct = default)
    {
        var stored = await db.EmailSettings.Find(s => s.Id == EmailSettings.EmailSettingsId).FirstOrDefaultAsync(ct);
        if (stored is null) return new EmailSettings();

        stored.Password = string.IsNullOrEmpty(stored.EncryptedPassword) ? "" : protector.Unprotect(stored.EncryptedPassword);
        return stored;
    }

    public async Task<EmailSettings> UpdateAsync(EmailSettings settings, CancellationToken ct = default)
    {
        var document = new EmailSettings
        {
            Host = settings.Host,
            Port = settings.Port,
            EnableSsl = settings.EnableSsl,
            UserName = settings.UserName,
            EncryptedPassword = protector.Protect(settings.Password),
            FromAddress = settings.FromAddress,
            FromName = settings.FromName,
            ConsoleFallback = settings.ConsoleFallback,
            UpdatedAt = DateTime.UtcNow,
        };
        await db.EmailSettings.ReplaceOneAsync(
            s => s.Id == EmailSettings.EmailSettingsId,
            document,
            new ReplaceOptions { IsUpsert = true },
            ct);
        settings.UpdatedAt = document.UpdatedAt;
        return settings;
    }
}
