using ImportArticles.Api.Domain;
using ImportArticles.Api.Options;
using Microsoft.Extensions.Options;
using MongoDB.Driver;

namespace ImportArticles.Api.Data;

public class AppDb
{
    public AppDb(IOptions<MongoOptions> options)
    {
        var settings = options.Value;
        if (string.IsNullOrWhiteSpace(settings.ConnectionString))
            throw new InvalidOperationException("Mongo:ConnectionString is not set. Use your MongoDB Atlas connection string.");

        var client = new MongoClient(settings.ConnectionString);
        Database = client.GetDatabase(settings.Database);
        var database = Database;

        Users = database.GetCollection<AppUser>("users");
        Roles = database.GetCollection<RoleDef>("roles");
        Categories = database.GetCollection<Category>("categories");
        Articles = database.GetCollection<Article>("articles");
        LandedCostSettings = database.GetCollection<LandedCostSettings>("landed_cost_settings");
        Orders = database.GetCollection<Order>("orders");
        PaymentSettings = database.GetCollection<PaymentSettings>("payment_settings");
        EmailSettings = database.GetCollection<EmailSettings>("email_settings");
        AuditLog = database.GetCollection<AuditEntry>("audit_log");
    }

    public IMongoDatabase Database { get; }
    public IMongoCollection<AppUser> Users { get; }
    public IMongoCollection<RoleDef> Roles { get; }
    public IMongoCollection<Category> Categories { get; }
    public IMongoCollection<Article> Articles { get; }
    public IMongoCollection<LandedCostSettings> LandedCostSettings { get; }
    public IMongoCollection<Order> Orders { get; }
    public IMongoCollection<PaymentSettings> PaymentSettings { get; }
    public IMongoCollection<EmailSettings> EmailSettings { get; }
    public IMongoCollection<AuditEntry> AuditLog { get; }
}
