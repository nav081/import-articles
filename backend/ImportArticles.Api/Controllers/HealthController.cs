using ImportArticles.Api.Contracts;
using ImportArticles.Api.Data;
using Microsoft.AspNetCore.Mvc;
using MongoDB.Bson;
using MongoDB.Driver;

namespace ImportArticles.Api.Controllers;

[ApiController]
[Route("api/health")]
public class HealthController(AppDb db, ILogger<HealthController> logger) : ControllerBase
{
    /// <summary>Anonymous status check. Returns 503 when the database cannot be reached so monitors can alert on it.</summary>
    [HttpGet]
    public async Task<ActionResult<HealthDto>> Get(CancellationToken ct)
    {
        var database = "up";
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(TimeSpan.FromSeconds(3));
            await db.Database.RunCommandAsync<BsonDocument>(new BsonDocument("ping", 1), cancellationToken: timeout.Token);
        }
        catch (Exception ex) when (ex is MongoException or OperationCanceledException or InvalidOperationException)
        {
            logger.LogWarning(ex, "Health check could not reach the database");
            database = "down";
        }

        var healthy = database == "up";
        var dto = new HealthDto(healthy ? "ok" : "degraded", "up", database, DateTime.UtcNow);
        return healthy ? Ok(dto) : StatusCode(StatusCodes.Status503ServiceUnavailable, dto);
    }
}
