using ImportArticles.Api.Contracts;
using ImportArticles.Api.Domain;

namespace ImportArticles.Api.Services;

public static class LandedCost
{
    /// <summary>The unit price of the highest tier the quantity reaches. Tiers must start at quantity 1.</summary>
    public static decimal UnitPriceFor(IEnumerable<PriceTier> tiers, int quantity) =>
        tiers.Where(t => t.MinQuantity <= quantity)
            .OrderByDescending(t => t.MinQuantity)
            .Select(t => t.UnitPriceInr)
            .FirstOrDefault();

    public static LandedCostQuote Quote(Article product, LandedCostSettings rates, int quantity)
    {
        var air = Costs(product, rates, quantity, byAir: true);
        var sea = Costs(product, rates, quantity, byAir: false);

        var lines = new List<LandedCostLine>
        {
            Line("CNY invoice amount", air.Invoice, sea.Invoice),
            Line("Freight, clearance & delivery", air.Freight, sea.Freight),
            Line("Insurance", air.Insurance, sea.Insurance),
            Line("CIF value", air.Cif, sea.Cif),
            Line("Basic customs duty", air.BasicDuty, sea.BasicDuty),
            Line("SWS", air.Sws, sea.Sws),
            Line("Billing value", air.Billing, sea.Billing),
            Line("IGST (GST)", air.Igst, sea.Igst),
            Line("Fixed order cost", air.FixedOrder, sea.FixedOrder),
            Line("Total payable", air.TotalPayable, sea.TotalPayable),
            Line("Supplier payment", air.Invoice, sea.Invoice),
            Line("Cost till doorstep", air.CostTillDoorstep, sea.CostTillDoorstep),
            Line("GST bill", air.Igst, sea.Igst),
            Line("Total cost", air.TotalPayable, sea.TotalPayable),
        };

        return new LandedCostQuote(
            quantity,
            UnitPriceFor(product.PriceTiers, quantity),
            PerUnit(air.TotalPayable, quantity),
            PerUnit(sea.TotalPayable, quantity),
            lines);
    }

    private static CostBreakdown Costs(Article product, LandedCostSettings rates, int quantity, bool byAir)
    {
        var invoice = quantity * product.FactoryPriceCny * rates.InrPerCny;
        var freight = byAir
            ? quantity * product.WeightKgPerUnit * rates.AirRatePerKgInr
            : quantity * product.CbmPerUnit * rates.SeaRatePerCbmInr;
        var insurance = invoice * rates.InsurancePercent / 100m;
        var cif = invoice + freight + insurance;
        var basicDuty = cif * rates.BasicDutyPercent / 100m;
        var sws = basicDuty * rates.SwsPercentOfBasicDuty / 100m;
        var billing = cif + basicDuty + sws;
        var igst = billing * rates.IgstPercent / 100m;
        var fixedOrder = rates.FixedOrderCostInr;
        var totalPayable = billing + igst + fixedOrder;
        var costTillDoorstep = totalPayable - invoice - igst;

        return new CostBreakdown(invoice, freight, insurance, cif, basicDuty, sws, billing, igst, fixedOrder, totalPayable, costTillDoorstep);
    }

    private static LandedCostLine Line(string label, decimal air, decimal sea) =>
        new(label, RoundUp(air), RoundUp(sea));

    private static decimal PerUnit(decimal total, int quantity) => RoundUp(total / quantity);

    private static decimal RoundUp(decimal amount) => Math.Ceiling(amount);

    private sealed record CostBreakdown(
        decimal Invoice,
        decimal Freight,
        decimal Insurance,
        decimal Cif,
        decimal BasicDuty,
        decimal Sws,
        decimal Billing,
        decimal Igst,
        decimal FixedOrder,
        decimal TotalPayable,
        decimal CostTillDoorstep);
}
