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

    /// <summary>
    /// The tier price is the landed price per piece (duty paid, by sea), so the breakdown is worked backwards from
    /// tier × quantity. The supplier invoice is what remains after freight, insurance, duty, SWS, GST and the fixed order cost.
    /// If the tier cannot cover the fixed and freight costs, the order total is the full landed cost instead, so the
    /// charge always equals the breakdown total (<see cref="LandedCostQuote.OrderTotalInr"/>).
    /// </summary>
    public static LandedCostQuote Quote(Article product, LandedCostSettings rates, int quantity)
    {
        var unitPrice = UnitPriceFor(product.PriceTiers, quantity);
        var target = unitPrice * quantity;
        var seaRate = product.SeaRatePerCbmInr ?? rates.SeaRatePerCbmInr;
        var airRate = product.AirRatePerKgInr ?? rates.AirRatePerKgInr;
        var seaFreight = quantity * product.CbmPerUnit * seaRate;
        var airFreight = quantity * product.WeightKgPerUnit * airRate;
        var invoice = SupplierInvoiceFor(target, seaFreight, rates);

        var air = Costs(invoice, airFreight, rates);
        var sea = Costs(invoice, seaFreight, rates);

        var lines = new List<LandedCostLine>
        {
            Line("Supplier invoice amount", air.Invoice, sea.Invoice),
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
            unitPrice,
            PerUnit(air.TotalPayable, quantity),
            PerUnit(sea.TotalPayable, quantity),
            lines,
            RoundUp(sea.TotalPayable));
    }

    /// <summary>Inverts the cost chain in <see cref="Costs"/> so that the sea total equals the target.</summary>
    private static decimal SupplierInvoiceFor(decimal target, decimal seaFreight, LandedCostSettings rates)
    {
        var billing = (target - rates.FixedOrderCostInr) / (1 + rates.IgstPercent / 100m);
        var cif = billing / (1 + rates.BasicDutyPercent / 100m * (1 + rates.SwsPercentOfBasicDuty / 100m));
        var invoice = (cif - seaFreight) / (1 + rates.InsurancePercent / 100m);
        return Math.Max(0, invoice);
    }

    private static CostBreakdown Costs(decimal invoice, decimal freight, LandedCostSettings rates)
    {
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

    /// <summary>Rounds away decimal noise from the inversion so an exact total is not pushed up a rupee.</summary>
    private static decimal RoundUp(decimal amount) => Math.Ceiling(Math.Round(amount, 6));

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
