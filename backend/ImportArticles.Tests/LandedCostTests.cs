using ImportArticles.Api.Domain;
using ImportArticles.Api.Services;
using Xunit;

namespace ImportArticles.Tests;

public class LandedCostTests
{
    [Fact]
    public void UnitPriceUsesHighestTierReached()
    {
        var tiers = new List<PriceTier>
        {
            new() { MinQuantity = 1, UnitPriceInr = 1189m },
            new() { MinQuantity = 50, UnitPriceInr = 25m },
            new() { MinQuantity = 100, UnitPriceInr = 13m },
        };

        Assert.Equal(1189m, LandedCost.UnitPriceFor(tiers, 1));
        Assert.Equal(1189m, LandedCost.UnitPriceFor(tiers, 49));
        Assert.Equal(25m, LandedCost.UnitPriceFor(tiers, 50));
        Assert.Equal(13m, LandedCost.UnitPriceFor(tiers, 500));
    }

    [Fact]
    public void QuoteMatchesWorkedExampleForHundredPiecesBySea()
    {
        var article = new Article
        {
            WeightKgPerUnit = 0.001m,
            CbmPerUnit = 0.0001m, // 100 pcs × 0.0001 CBM × ₹20,000 = ₹200 sea freight, as in the example
            PriceTiers = [new PriceTier { MinQuantity = 1, UnitPriceInr = 1189m }, new PriceTier { MinQuantity = 100, UnitPriceInr = 13m }],
        };

        var quote = LandedCost.Quote(article, new LandedCostSettings(), 100);

        Assert.Equal(13m, quote.LandedPerUnitSea);
        Assert.Equal(1300m, quote.Lines.Single(l => l.Label == "Total cost").Sea);
        Assert.Equal(1300m, quote.Lines.Single(l => l.Label == "Total payable").Sea);
        Assert.Equal(200m, quote.Lines.Single(l => l.Label == "Freight, clearance & delivery").Sea);
    }

    [Fact]
    public void BreakdownTotalEqualsTierTimesQuantityForAnyTier()
    {
        var article = new Article
        {
            CbmPerUnit = 0.0001m,
            WeightKgPerUnit = 0.001m,
            PriceTiers = [new PriceTier { MinQuantity = 1, UnitPriceInr = 1189m }],
        };

        var quote = LandedCost.Quote(article, new LandedCostSettings(), 1);

        Assert.Equal(1189m, quote.Lines.Single(l => l.Label == "Total payable").Sea);
        Assert.Equal(1189m, quote.LandedPerUnitSea);
    }

    [Fact]
    public void OrderTotalIsFullLandedCostWhenTierCannotCoverFixedCost()
    {
        var article = new Article
        {
            CbmPerUnit = 0.0001m,
            WeightKgPerUnit = 0.001m,
            PriceTiers = [new PriceTier { MinQuantity = 1, UnitPriceInr = 6m }],
        };

        var quote = LandedCost.Quote(article, new LandedCostSettings(), 100);

        Assert.True(quote.OrderTotalInr > 600m);
        Assert.Equal(quote.Lines.Single(l => l.Label == "Total payable").Sea, quote.OrderTotalInr);
    }
}
