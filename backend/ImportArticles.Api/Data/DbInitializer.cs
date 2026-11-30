using ImportArticles.Api.Domain;
using ImportArticles.Api.Options;
using ImportArticles.Api.Security;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using MongoDB.Bson;
using MongoDB.Driver;

namespace ImportArticles.Api.Data;

public class DbInitializer(AppDb db, IPasswordHasher<AppUser> hasher, IOptions<SeedOptions> seed, ILogger<DbInitializer> logger)
{
    private static readonly string[] LegacyProductPermissions = ["plans.manage", "products.manage"];

    private static readonly (string Name, string Slug, string Description)[] DefaultCategories =
    [
        ("Sourcing Guides", "sourcing-guides", "How to find and vet reliable suppliers"),
        ("Import Regulations", "import-regulations", "Customs, duties and compliance rules"),
        ("Shipping & Logistics", "shipping-logistics", "Freight options, lead times and incoterms"),
        ("Landed Cost", "landed-cost", "Calculating the true cost of imported goods"),
        ("Supplier Tips", "supplier-tips", "Negotiation, quality control and payments"),
    ];

    public async Task InitializeAsync(CancellationToken ct = default)
    {
        await db.Users.Indexes.CreateOneAsync(new CreateIndexModel<AppUser>(
            Builders<AppUser>.IndexKeys.Ascending(u => u.Email),
            new CreateIndexOptions { Unique = true }), cancellationToken: ct);
        await db.Categories.Indexes.CreateOneAsync(new CreateIndexModel<Category>(
            Builders<Category>.IndexKeys.Ascending(c => c.Slug),
            new CreateIndexOptions { Unique = true }), cancellationToken: ct);
        await db.Articles.Indexes.CreateOneAsync(new CreateIndexModel<Article>(
            Builders<Article>.IndexKeys.Ascending(a => a.Slug),
            new CreateIndexOptions { Unique = true }), cancellationToken: ct);
        await db.Articles.Indexes.CreateOneAsync(new CreateIndexModel<Article>(
            Builders<Article>.IndexKeys.Ascending(a => a.Status).Descending(a => a.PublishedAt)), cancellationToken: ct);
        await db.Orders.Indexes.CreateOneAsync(new CreateIndexModel<Order>(
            Builders<Order>.IndexKeys.Ascending(o => o.UserId)), cancellationToken: ct);

        foreach (var (roleName, (description, permissions)) in Permissions.DefaultRoles)
        {
            // SetOnInsert keeps permissions an admin has already customised.
            await db.Roles.UpdateOneAsync(
                Builders<RoleDef>.Filter.Eq(r => r.Name, roleName),
                Builders<RoleDef>.Update
                    .SetOnInsert(r => r.Description, description)
                    .SetOnInsert(r => r.Permissions, permissions.ToList()),
                new UpdateOptions { IsUpsert = true }, ct);
        }

        // Existing databases keep their stored roles, so add permissions introduced after first seed.
        await db.Roles.UpdateOneAsync(
            Builders<RoleDef>.Filter.Eq(r => r.Name, Permissions.AdminRoleName),
            Builders<RoleDef>.Update.AddToSet(r => r.Permissions, Permissions.PaymentsManage),
            cancellationToken: ct);
        await db.Roles.UpdateOneAsync(
            Builders<RoleDef>.Filter.Eq(r => r.Name, Permissions.AdminRoleName),
            Builders<RoleDef>.Update.AddToSet(r => r.Permissions, Permissions.LandedCostManage),
            cancellationToken: ct);
        await db.Roles.UpdateOneAsync(
            Builders<RoleDef>.Filter.Eq(r => r.Name, Permissions.AdminRoleName),
            Builders<RoleDef>.Update.AddToSet(r => r.Permissions, Permissions.EmailManage),
            cancellationToken: ct);
        await db.Roles.UpdateOneAsync(
            Builders<RoleDef>.Filter.Eq(r => r.Name, Permissions.AdminRoleName),
            Builders<RoleDef>.Update.AddToSet(r => r.Permissions, Permissions.OrdersRefund)
                .AddToSet(r => r.Permissions, Permissions.AuditView),
            cancellationToken: ct);

        // plans.manage and products.manage are replaced by articles.write (authoring) and landed_cost.manage (rates).
        foreach (var legacy in LegacyProductPermissions)
        {
            await db.Roles.UpdateManyAsync(
                Builders<RoleDef>.Filter.AnyEq(r => r.Permissions, legacy),
                Builders<RoleDef>.Update
                    .AddToSet(r => r.Permissions, Permissions.ArticlesWrite),
                cancellationToken: ct);
            await db.Roles.UpdateManyAsync(
                Builders<RoleDef>.Filter.AnyEq(r => r.Permissions, legacy),
                Builders<RoleDef>.Update
                    .AddToSet(r => r.Permissions, Permissions.LandedCostManage),
                cancellationToken: ct);
            await db.Roles.UpdateManyAsync(
                Builders<RoleDef>.Filter.AnyEq(r => r.Permissions, legacy),
                Builders<RoleDef>.Update.Pull(r => r.Permissions, legacy),
                cancellationToken: ct);
        }

        if (await db.Categories.CountDocumentsAsync(FilterDefinition<Category>.Empty, cancellationToken: ct) == 0)
        {
            await db.Categories.InsertManyAsync(DefaultCategories.Select(c => new Category
            {
                Name = c.Name, Slug = c.Slug, Description = c.Description
            }), cancellationToken: ct);
        }

        await MigrateProductsToArticlesAsync(ct);
        if (seed.Value.SampleContent)
            await SampleContent.SeedAsync(db, ct);

        await SeedAdminAsync(ct);
    }

    /// <summary>
    /// Moves documents from the retired products collection into articles. Ids are kept so existing orders still
    /// point at the right entry. The products collection is dropped once every document has been copied.
    /// </summary>
    private async Task MigrateProductsToArticlesAsync(CancellationToken ct)
    {
        var legacy = db.Database.GetCollection<BsonDocument>("products");
        var legacyDocs = await legacy.Find(FilterDefinition<BsonDocument>.Empty).ToListAsync(ct);
        if (legacyDocs.Count == 0) return;

        var articles = db.Database.GetCollection<BsonDocument>("articles");
        foreach (var doc in legacyDocs)
        {
            if (await articles.Find(Builders<BsonDocument>.Filter.Eq("_id", doc["_id"])).AnyAsync(ct)) continue;

            doc["Title"] = doc.GetValue("Name", "");
            doc["Content"] = doc.GetValue("Description", "");
            doc.Remove("Name");
            doc.Remove("Description");
            doc["Slug"] = await FreeSlugAsync(articles, doc.GetValue("Slug", "").AsString, ct);
            if (doc.GetValue("Status", "").AsString == ArticleStatus.Published && !doc.Contains("PublishedAt")
                && doc.TryGetValue("UpdatedAt", out var updatedAt))
                doc["PublishedAt"] = updatedAt;

            await articles.InsertOneAsync(doc, cancellationToken: ct);
        }

        await db.Database.DropCollectionAsync("products", ct);
        logger.LogInformation("Moved {Count} products into articles", legacyDocs.Count);
    }

    private static async Task<string> FreeSlugAsync(IMongoCollection<BsonDocument> articles, string slug, CancellationToken ct)
    {
        var candidate = slug;
        for (var counter = 2; await articles.Find(Builders<BsonDocument>.Filter.Eq("Slug", candidate)).AnyAsync(ct); counter++)
            candidate = $"{slug}-{counter}";
        return candidate;
    }

    private async Task SeedAdminAsync(CancellationToken ct)
    {
        var settings = seed.Value;
        if (string.IsNullOrWhiteSpace(settings.AdminEmail) || string.IsNullOrWhiteSpace(settings.AdminPassword))
            return;

        var email = settings.AdminEmail.Trim().ToLowerInvariant();
        var exists = await db.Users.Find(u => u.Email == email).AnyAsync(ct);
        if (exists) return;

        var admin = new AppUser
        {
            Email = email,
            DisplayName = "Administrator",
            Roles = [Permissions.AdminRoleName],
        };
        admin.PasswordHash = hasher.HashPassword(admin, settings.AdminPassword);
        await db.Users.InsertOneAsync(admin, cancellationToken: ct);
        logger.LogInformation("Seeded initial admin user {Email}", email);
    }
}
