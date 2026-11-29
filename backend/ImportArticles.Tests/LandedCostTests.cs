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
            FactoryPriceCny = 0.03m,
            WeightKgPerUnit = 0.001m,
            CbmPerUnit = 0.0001m, // 100 pcs × 0.0001 CBM × ₹20,000 = ₹200 sea freight, as in the example
            PriceTiers = [new PriceTier { MinQuantity = 1, UnitPriceInr = 1189m }],
        };

        var quote = LandedCost.Quote(article, new LandedCostSettings(), 100);

        Assert.Equal(13m, quote.LandedPerUnitSea);
        var total = quote.Lines.Single(l => l.Label == "Total cost");
        Assert.Equal(1256m, total.Sea);
        Assert.Equal(247m, quote.Lines.Single(l => l.Label == "CIF value").Sea);
        Assert.Equal(55m, quote.Lines.Single(l => l.Label == "IGST (GST)").Sea);
    }
}
