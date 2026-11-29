using ImportArticles.Api.Domain;
using ImportArticles.Api.Services;
using MongoDB.Driver;

namespace ImportArticles.Api.Data;

/// <summary>Demo catalogue for development. Runs only when Seed:SampleContent is on and no articles exist yet.</summary>
public static class SampleContent
{
    private const string Origin = "Shenzhen, Guangdong, China";

    public static async Task SeedAsync(AppDb db, CancellationToken ct)
    {
        if (await db.Articles.CountDocumentsAsync(FilterDefinition<Article>.Empty, cancellationToken: ct) > 0)
            return;

        var accessories = await CategoryAsync(db, "electronics-accessories", "Electronics Accessories", ct);
        var sourcing = await CategoryAsync(db, "sourcing-guides", "Sourcing Guides", ct);
        var landedCost = await CategoryAsync(db, "landed-cost", "Landed Cost", ct);

        var products = new[]
        {
            Priced(accessories, "Alcohol Cleaning Kit for Mobile Devices", "Non-woven alcohol wipes for cleaning phone screens and lenses.",
                11852, factoryCny: 0.3m, weightKg: 0.002m, hs: "38089400", tiers: [(1, 1189m), (50, 25m), (100, 13m)],
                attributes: ["Material: Non-woven fabric", "Weight: 2 grams", "Package size: 4x4 cm and 5x5 cm", "Brand: Jin Haicheng"],
                supplierName: "Shenzhen Jinhai Cheng Digital Accessories Co., Ltd."),
            Priced(accessories, "Magnetic Three-in-One Stylus Pen for Tablets", "Magnetic stylus with tip replacement for tablets.",
                126094, factoryCny: 2m, weightKg: 0.01m, hs: "96081000", tiers: [(1, 1227m), (50, 62m), (100, 50m)],
                attributes: ["Weight: 10 g"]),
            Priced(accessories, "Apple Pencil Replacement Nib", "Replacement nibs for stylus pens, sold in bulk.",
                72284, factoryCny: 1m, weightKg: 0.001m, hs: "96081000", tiers: [(1, 1204m), (50, 34m), (100, 25m)],
                attributes: ["Weight: 1 g"]),
            Priced(accessories, "115-in-1 Precision Screwdriver Set", "Multi-bit precision screwdriver kit for phone and laptop repair.",
                36229, factoryCny: 9m, weightKg: 0.38m, hs: "82059000", tiers: [(1, 1107m), (50, 225m), (100, 216m)],
                attributes: ["Weight: 380 g"]),
            Priced(accessories, "Category 5E Twisted Pair Network Cable 1.5m", "Cat5e patch cable for home and office networks.",
                21147, factoryCny: 1m, weightKg: 0.018m, hs: "85444290", tiers: [(1, 945m), (50, 63m), (100, 54m)],
                attributes: ["Length: 1.5 m", "Weight: 18 g"]),
            Priced(accessories, "HD Computer Camera with Built-in Microphone", "USB webcam with HD video and a built-in microphone.",
                12008, factoryCny: 60m, weightKg: 0.1m, hs: "85258990", tiers: [(1, 2531m), (50, 1373m), (100, 1361m)],
                attributes: ["Weight: 100 g"]),
            Priced(accessories, "Type-C to 3.5mm Audio Adapter", "USB-C to 3.5mm headphone adapter with audio decoding.",
                56839, factoryCny: 3m, weightKg: 0.06m, hs: "85183000", tiers: [(1, 635m), (50, 71m), (100, 62m)],
                attributes: ["Weight: 60 g"]),
            Priced(accessories, "Yiteng In-Ear Wired Headphones with Microphone", "Wired in-ear earphones with inline microphone.",
                14872, factoryCny: 3m, weightKg: 0.035m, hs: "85183000", tiers: [(1, 1235m), (50, 71m), (100, 59m)],
                attributes: ["Weight: 35 g"]),
        };

        var articles = new[]
        {
            Plain(sourcing, "Source Products from China: Factory Prices & India Landed Cost",
                "How to buy directly from Chinese factories and know the real cost of goods delivered to India.",
                """
                Buying from China can cut your product cost sharply, but the factory price is only part of what you pay. Freight, customs duty, IGST and clearance fees all add to the final landed cost.

                Start by checking the factory price in yuan, then convert it to rupees at today's rate. Ask the supplier for the exact weight and volume per unit, because these drive the shipping cost.

                Choose sea freight for bulk orders where the 45 to 50 day transit is acceptable, and air freight for smaller, time-sensitive orders.
                """),
            Plain(landedCost, "How to Calculate Landed Cost for Imports from China to India",
                "A step-by-step guide to the invoice, freight, insurance, duty and GST that make up landed cost.",
                """
                Landed cost is the total you pay to get goods to your doorstep in India. It is made up of the invoice value, freight and insurance (together the CIF value), basic customs duty with its surcharge, and IGST on the billing value.

                Divide the total by the quantity to get a per-piece cost. The price drops as the quantity rises because the fixed order costs are shared across more pieces.
                """),
        };

        await db.Articles.InsertManyAsync(products.Concat(articles), cancellationToken: ct);
    }

    private static async Task<Category> CategoryAsync(AppDb db, string slug, string name, CancellationToken ct)
    {
        var existing = await db.Categories.Find(c => c.Slug == slug).FirstOrDefaultAsync(ct);
        if (existing != null) return existing;

        var category = new Category { Name = name, Slug = slug };
        await db.Categories.InsertOneAsync(category, cancellationToken: ct);
        return category;
    }

    private static Article Priced(
        Category category, string title, string summary, int soldCount, decimal factoryCny, decimal weightKg, string hs,
        (int MinQuantity, decimal Price)[] tiers, string[] attributes, string supplierName = "")
    {
        var article = Base(category, title, summary, soldCount);
        article.Tags = ["landed cost", "China sourcing"];
        article.PriceTiers = tiers.Select(t => new PriceTier { MinQuantity = t.MinQuantity, UnitPriceInr = t.Price }).ToList();
        article.Attributes = attributes.ToList();
        article.FactoryPriceCny = factoryCny;
        article.WeightKgPerUnit = weightKg;
        article.CbmPerUnit = 0.001m;
        article.HsCode = hs;
        article.SupplierName = supplierName;
        article.SupplierLocation = Origin;
        article.Content = $"{summary}\n\nIFC sources, inspects and delivers this product door-to-door in India with customs duty paid.";
        return article;
    }

    private static Article Plain(Category category, string title, string summary, string content)
    {
        var article = Base(category, title, summary, 0);
        article.Content = content.Trim();
        article.Tags = ["sourcing", "landed cost"];
        return article;
    }

    private static Article Base(Category category, string title, string summary, int soldCount)
    {
        var now = DateTime.UtcNow;
        return new Article
        {
            Title = title,
            Slug = Slug.From(title),
            Summary = summary,
            CategoryId = category.Id,
            CategoryName = category.Name,
            CategorySlug = category.Slug,
            SoldCount = soldCount,
            Status = ArticleStatus.Published,
            AuthorName = "Administrator",
            CreatedAt = now,
            UpdatedAt = now,
            PublishedAt = now,
        };
    }
}
