using ImportArticles.Api.Contracts;
using ImportArticles.Api.Data;
using ImportArticles.Api.Domain;
using ImportArticles.Api.Payments;
using ImportArticles.Api.Security;
using ImportArticles.Api.Services;
using Microsoft.AspNetCore.Mvc;
using MongoDB.Driver;

namespace ImportArticles.Api.Controllers;

[ApiController]
[Route("api/admin/analytics")]
[RequiresPermission(Permissions.OrdersViewAll)]
public class AnalyticsController(AppDb db, PaymentSettingsService payments, EmailSettingsService email) : ControllerBase
{
    private static readonly string[] RevenueStatuses = [OrderStatus.Paid, OrderStatus.Processing, OrderStatus.Shipped, OrderStatus.Delivered];

    [HttpGet]
    public async Task<ActionResult<AnalyticsDto>> Get(CancellationToken ct)
    {
        var orders = await db.Orders.Find(_ => true).ToListAsync(ct);
        var byStatus = orders.GroupBy(o => o.Status)
            .OrderBy(g => g.Key)
            .ToDictionary(g => g.Key, g => g.Count());

        var abandonedBefore = DateTime.UtcNow.AddHours(-1);
        var abandoned = orders.Count(o => o.Status == OrderStatus.Pending && o.CreatedAt < abandonedBefore);

        var warnings = new List<string>();

        var anyGatewayReady = false;
        foreach (var gateway in payments.All)
        {
            var settings = await payments.GetAsync(gateway.Name, ct);
            if (settings.Enabled && gateway.HasCredentials(settings)) anyGatewayReady = true;
        }
        if (!anyGatewayReady) warnings.Add("No payment gateway is enabled with keys. Customers cannot check out.");

        var smtp = await email.GetAsync(ct);
        if (string.IsNullOrWhiteSpace(smtp.Host) || string.IsNullOrWhiteSpace(smtp.UserName))
            warnings.Add("SMTP is not configured. Password reset emails will not be delivered.");
        if (smtp.ConsoleFallback)
            warnings.Add("Email console fallback is on. Reset codes are written to the server log. Turn it off once SMTP works.");

        return Ok(new AnalyticsDto(
            TotalOrders: orders.Count,
            OrdersByStatus: byStatus,
            Revenue: orders.Where(o => RevenueStatuses.Contains(o.Status)).Sum(o => o.Amount),
            Refunded: orders.Where(o => o.Status == OrderStatus.Refunded).Sum(o => o.Amount),
            AbandonedCheckouts: abandoned,
            Warnings: warnings));
    }
}
