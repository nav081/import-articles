using ImportArticles.Api.Contracts;
using ImportArticles.Api.Data;
using ImportArticles.Api.Domain;
using ImportArticles.Api.Security;
using Microsoft.AspNetCore.Mvc;
using MongoDB.Driver;

namespace ImportArticles.Api.Controllers;

[ApiController]
[Route("api/admin/landed-cost")]
[RequiresPermission(Permissions.LandedCostManage)]
public class LandedCostSettingsController(AppDb db) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<LandedCostSettings>> Get(CancellationToken ct) =>
        Ok(await db.LandedCostSettings.Find(s => s.Id == LandedCostSettings.LandedCostSettingsId).FirstOrDefaultAsync(ct)
           ?? new LandedCostSettings());

    [HttpPut]
    public async Task<ActionResult<LandedCostSettings>> Update(LandedCostSettingsRequest request, CancellationToken ct)
    {
        if (request.InrPerCny <= 0) return BadRequest(new { error = "Exchange rate must be above zero." });
        var values = new[]
        {
            request.BasicDutyPercent, request.SwsPercentOfBasicDuty, request.IgstPercent, request.InsurancePercent,
            request.FixedOrderCostInr, request.AirRatePerKgInr, request.SeaRatePerCbmInr,
        };
        if (values.Any(v => v < 0)) return BadRequest(new { error = "Rates cannot be negative." });

        var settings = new LandedCostSettings
        {
            InrPerCny = request.InrPerCny,
            BasicDutyPercent = request.BasicDutyPercent,
            SwsPercentOfBasicDuty = request.SwsPercentOfBasicDuty,
            IgstPercent = request.IgstPercent,
            InsurancePercent = request.InsurancePercent,
            FixedOrderCostInr = request.FixedOrderCostInr,
            AirRatePerKgInr = request.AirRatePerKgInr,
            SeaRatePerCbmInr = request.SeaRatePerCbmInr,
            UpdatedAt = DateTime.UtcNow,
        };
        await db.LandedCostSettings.ReplaceOneAsync(
            s => s.Id == LandedCostSettings.LandedCostSettingsId, settings,
            new ReplaceOptions { IsUpsert = true }, ct);
        return Ok(settings);
    }
}
