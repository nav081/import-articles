using ImportArticles.Api.Data;
using ImportArticles.Api.Domain;
using MongoDB.Driver;

namespace ImportArticles.Api.Services;

/// <summary>Writes an entry to the audit log for every admin change to money, orders, people or content.</summary>
public class AuditService(AppDb db)
{
    public async Task RecordAsync(string actorId, string action, string target, string details, CancellationToken ct)
    {
        var actor = await db.Users.Find(u => u.Id == actorId).Project(u => u.Email).FirstOrDefaultAsync(ct);
        await db.AuditLog.InsertOneAsync(new AuditEntry
        {
            ActorId = actorId,
            ActorEmail = actor ?? "",
            Action = action,
            Target = target,
            Details = details,
        }, cancellationToken: ct);
    }
}
