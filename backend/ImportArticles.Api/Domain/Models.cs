using MongoDB.Bson.Serialization.Attributes;

namespace ImportArticles.Api.Domain;

public class AppUser
{
    [BsonId] public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Email { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public string PasswordHash { get; set; } = "";
    public List<string> Roles { get; set; } = [];
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public List<UserAddress> Addresses { get; set; } = [];

    /// <summary>HMAC of the latest reset OTP. The code itself is never stored.</summary>
    public string? PasswordResetOtpHash { get; set; }
    public DateTime? PasswordResetOtpExpiresAt { get; set; }
    public DateTime? PasswordResetRequestedAt { get; set; }
    public int PasswordResetAttempts { get; set; }
}

/// <summary>A delivery address saved by a member. Orders keep their own copy.</summary>
public class UserAddress
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Label { get; set; } = "";
    public string FullName { get; set; } = "";
    public string Phone { get; set; } = "";
    public string Line1 { get; set; } = "";
    public string Line2 { get; set; } = "";
    public string City { get; set; } = "";
    public string State { get; set; } = "";
    public string Pincode { get; set; } = "";
    public bool IsDefault { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public class RoleDef
{
    [BsonId] public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    public List<string> Permissions { get; set; } = [];
}

public class Category
{
    [BsonId] public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = "";
    public string Slug { get; set; } = "";
    public string Description { get; set; } = "";
}

public static class ArticleStatus
{
    public const string Draft = "Draft";
    public const string InReview = "InReview";
    public const string Published = "Published";
}

public class ArticleImage
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Url { get; set; } = "";
    public int SortOrder { get; set; }
}

/// <summary>Unit price in INR once the buyer orders at least <see cref="MinQuantity"/> pieces.</summary>
public class PriceTier
{
    public int MinQuantity { get; set; } = 1;
    public decimal UnitPriceInr { get; set; }
}

public class FaqItem
{
    public string Question { get; set; } = "";
    public string Answer { get; set; } = "";
}

/// <summary>
/// Every catalogue entry. An entry with <see cref="PriceTiers"/> is also sold on its page (landed-cost quote and checkout);
/// an entry without them is a plain article.
/// </summary>
[BsonIgnoreExtraElements]
public class Article
{
    [BsonId] public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Title { get; set; } = "";
    public string Slug { get; set; } = "";
    public string Summary { get; set; } = "";
    public string Content { get; set; } = "";
    public string CategoryId { get; set; } = "";
    public string CategoryName { get; set; } = "";
    public string CategorySlug { get; set; } = "";
    public List<string> Tags { get; set; } = [];
    public List<ArticleImage> Images { get; set; } = [];
    public List<PriceTier> PriceTiers { get; set; } = [];
    /// <summary>Display lines such as "Material: Non-woven fabric".</summary>
    public List<string> Attributes { get; set; } = [];
    public List<FaqItem> Faqs { get; set; } = [];
    public string SupplierName { get; set; } = "";
    public string SupplierLocation { get; set; } = "";
    public string HsCode { get; set; } = "";
    /// <summary>Inputs for the landed-cost breakdown. Not shown directly to buyers.</summary>
    public decimal WeightKgPerUnit { get; set; }
    public decimal CbmPerUnit { get; set; }
    /// <summary>Per-product freight rates. Null uses the global landed-cost rate.</summary>
    public decimal? SeaRatePerCbmInr { get; set; }
    public decimal? AirRatePerKgInr { get; set; }
    public int SoldCount { get; set; }
    public string Status { get; set; } = ArticleStatus.Draft;
    public string AuthorId { get; set; } = "";
    public string AuthorName { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? PublishedAt { get; set; }
}

/// <summary>Admin-managed rates behind the landed-cost breakdown. A single document keyed by <see cref="Id"/>.</summary>
public class LandedCostSettings
{
    [BsonId] public string Id { get; set; } = LandedCostSettingsId;
    public const string LandedCostSettingsId = "default";
    public decimal InrPerCny { get; set; } = 15.4m;
    public decimal BasicDutyPercent { get; set; } = 20m;
    public decimal SwsPercentOfBasicDuty { get; set; } = 10m;
    public decimal IgstPercent { get; set; } = 18m;
    public decimal InsurancePercent { get; set; } = 1.125m;
    public decimal FixedOrderCostInr { get; set; } = 900m;
    public decimal AirRatePerKgInr { get; set; } = 11500m;
    public decimal SeaRatePerCbmInr { get; set; } = 20000m;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>Admin-managed credentials for one payment gateway. Keys are stored per gateway in MongoDB.</summary>
public class PaymentSettings
{
    [BsonId] public string Gateway { get; set; } = "";
    public bool Enabled { get; set; }
    /// <summary>Razorpay key id or PayPal client id. Unused by Stripe.</summary>
    public string PublicKey { get; set; } = "";
    /// <summary>Stripe secret key, Razorpay key secret or PayPal client secret. Decrypted in memory only.</summary>
    [BsonIgnore] public string SecretKey { get; set; } = "";
    /// <summary>The secret as stored in MongoDB, encrypted with the Encryption:Key app setting.</summary>
    public string EncryptedSecret { get; set; } = "";
    /// <summary>PayPal only: "sandbox" or "live".</summary>
    public string Environment { get; set; } = "sandbox";
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>Admin-managed outgoing mail settings used for password reset codes. A single document keyed by <see cref="Id"/>.</summary>
public class EmailSettings
{
    [BsonId] public string Id { get; set; } = EmailSettingsId;
    public const string EmailSettingsId = "default";
    public string Host { get; set; } = "smtp.gmail.com";
    public int Port { get; set; } = 587;
    public bool EnableSsl { get; set; } = true;
    public string UserName { get; set; } = "";
    /// <summary>Decrypted in memory only. Never returned to the admin UI.</summary>
    [BsonIgnore] public string Password { get; set; } = "";
    /// <summary>The password as stored in MongoDB, encrypted with the Encryption:Key app setting.</summary>
    public string EncryptedPassword { get; set; } = "";
    public string FromAddress { get; set; } = "";
    public string FromName { get; set; } = "Import Articles";
    /// <summary>When on, codes are written to the API log if SMTP is not set up yet. Turn off in production.</summary>
    public bool ConsoleFallback { get; set; } = true;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}

public static class OrderStatus
{
    public const string Pending = "Pending";
    public const string Paid = "Paid";
    public const string Processing = "Processing";
    public const string Shipped = "Shipped";
    public const string Delivered = "Delivered";
    public const string Cancelled = "Cancelled";
    public const string Refunded = "Refunded";

    private static readonly IReadOnlyDictionary<string, string[]> Transitions = new Dictionary<string, string[]>
    {
        [Pending] = [Cancelled],
        [Paid] = [Processing, Cancelled],
        [Processing] = [Shipped, Cancelled],
        [Shipped] = [Delivered],
    };

    /// <summary>Admins move orders forward by hand. Paid is set only by the payment gateway and Refunded only by the refund endpoint.</summary>
    public static bool CanMove(string from, string to) =>
        Transitions.TryGetValue(from, out var next) && next.Contains(to);
}

public class Order
{
    [BsonId] public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string UserId { get; set; } = "";
    public string UserEmail { get; set; } = "";
    public string ArticleId { get; set; } = "";
    public string ArticleTitle { get; set; } = "";
    public int Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    /// <summary>Amount paid, GST included.</summary>
    public decimal Amount { get; set; }
    /// <summary>GST rate applied at checkout, from the landed-cost settings.</summary>
    public decimal TaxPercent { get; set; }
    /// <summary>GST portion of <see cref="Amount"/>. Not refunded.</summary>
    public decimal TaxAmount { get; set; }
    /// <summary>Amount returned to the customer on refund (Amount minus TaxAmount).</summary>
    public decimal? RefundAmount { get; set; }
    public string Currency { get; set; } = "INR";
    public string Gateway { get; set; } = "";
    public UserAddress? ShippingAddress { get; set; }
    public string Status { get; set; } = OrderStatus.Pending;
    public string? GatewayOrderId { get; set; }
    public string? GatewayPaymentId { get; set; }
    public string? GatewayRefundId { get; set; }
    public string? Carrier { get; set; }
    public string? TrackingNumber { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? PaidAt { get; set; }
    public DateTime? ShippedAt { get; set; }
    public DateTime? CancelledAt { get; set; }
    public DateTime? RefundedAt { get; set; }
    /// <summary>Set by the member. Only an admin with orders.refund can issue the refund.</summary>
    public RefundRequest? RefundRequest { get; set; }
}

public static class RefundRequestStatus
{
    public const string Requested = "Requested";
    public const string Rejected = "Rejected";
    public const string Refunded = "Refunded";
}

public class RefundRequest
{
    public string Status { get; set; } = RefundRequestStatus.Requested;
    public string Reason { get; set; } = "";
    public DateTime RequestedAt { get; set; } = DateTime.UtcNow;
    public DateTime? ReviewedAt { get; set; }
    public string? ReviewedById { get; set; }
    public string? ReviewNote { get; set; }
}

/// <summary>A record of an admin change: who did what, and when.</summary>
public class AuditEntry
{
    [BsonId] public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public DateTime At { get; set; } = DateTime.UtcNow;
    public string ActorId { get; set; } = "";
    public string ActorEmail { get; set; } = "";
    public string Action { get; set; } = "";
    public string Target { get; set; } = "";
    public string Details { get; set; } = "";
}
