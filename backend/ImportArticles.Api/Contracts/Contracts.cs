using ImportArticles.Api.Domain;
using ImportArticles.Api.Payments;

namespace ImportArticles.Api.Contracts;

public record RegisterRequest(string Email, string Password, string DisplayName);

public record LoginRequest(string Email, string Password);

public record UserDto(string Id, string Email, string DisplayName, bool IsActive, IReadOnlyList<string> Roles, IReadOnlyList<string> Permissions);

public record AuthResponse(string Token, UserDto User);

public record ForgotPasswordRequest(string Email);

public record ResetPasswordRequest(string Email, string Otp, string NewPassword);

public record ArticleRequest(
    string Title,
    string Summary,
    string Content,
    string CategoryId,
    List<string>? Tags,
    List<PriceTier>? PriceTiers,
    List<string>? Attributes,
    List<FaqItem>? Faqs,
    string SupplierName,
    string SupplierLocation,
    string HsCode,
    decimal WeightKgPerUnit,
    decimal CbmPerUnit,
    int SoldCount,
    decimal? SeaRatePerCbmInr = null,
    decimal? AirRatePerKgInr = null);

public record ListResponse<T>(IReadOnlyList<T> Items, long Total, int Page, int PageSize);

public record CategoryRequest(string Name, string Description);

public record CreateOrderRequest(string ArticleId, int Quantity, string Gateway, string AddressId);

public record AddressRequest(
    string Label,
    string FullName,
    string Phone,
    string Line1,
    string Line2,
    string City,
    string State,
    string Pincode,
    bool IsDefault);

public record LandedCostLine(string Label, decimal Air, decimal Sea);

public record LandedCostQuote(
    int Quantity,
    decimal UnitPriceInr,
    decimal LandedPerUnitAir,
    decimal LandedPerUnitSea,
    IReadOnlyList<LandedCostLine> Lines,
    decimal OrderTotalInr);

public record CompanyInfoDto(
    string Name,
    string Tagline,
    string Address,
    string Email,
    string Phone,
    string WhatsAppNumber,
    string GstNumber,
    string IecCode,
    string CertificateTitle,
    string CertificateNumber,
    string CopyrightHolder,
    int CopyrightYearFrom,
    decimal InrPerCny);

public record LandedCostSettingsRequest(
    decimal InrPerCny,
    decimal BasicDutyPercent,
    decimal SwsPercentOfBasicDuty,
    decimal IgstPercent,
    decimal InsurancePercent,
    decimal FixedOrderCostInr,
    decimal AirRatePerKgInr,
    decimal SeaRatePerCbmInr);

public record SitemapEntry(string Path, DateTime LastModified);

public record SitemapDto(IReadOnlyList<SitemapEntry> Pages, IReadOnlyList<SitemapEntry> Articles);

public record CheckoutResponse(Order Order, CheckoutResult Checkout);

public record UpdateUserRequest(string? DisplayName, List<string>? Roles, bool? IsActive);

public record RoleRequest(string Name, string Description, List<string> Permissions);

public record RoleDto(string Name, string Description, IReadOnlyList<string> Permissions);

public record PermissionDto(string Key, string Description);

public record PaymentGatewayDto(
    string Gateway,
    string DisplayName,
    bool Enabled,
    bool SupportsInr,
    bool SupportsUsd,
    string PublicKey,
    bool HasSecret,
    string SecretHint,
    string Environment,
    bool Ready,
    DateTime? UpdatedAt);

public record UpdatePaymentSettingsRequest(bool Enabled, string? PublicKey, string? SecretKey, string? Environment);

public record EmailSettingsDto(
    string Host,
    int Port,
    bool EnableSsl,
    string UserName,
    bool HasPassword,
    string FromAddress,
    string FromName,
    bool ConsoleFallback,
    bool Ready,
    DateTime? UpdatedAt);

public record UpdateEmailSettingsRequest(
    string Host,
    int Port,
    bool EnableSsl,
    string UserName,
    string? Password,
    string FromAddress,
    string FromName,
    bool ConsoleFallback);

public record SendTestEmailRequest(string To);

public record UpdateOrderStatusRequest(string Status, string? Carrier = null, string? TrackingNumber = null);

public record RefundRequestBody(string Reason);

public record RejectRefundBody(string? Note);

public record MemberRefundRequest(string Status, string Reason, DateTime RequestedAt, DateTime? ReviewedAt, string? ReviewNote);

/// <summary>What a member sees of their own order. Gateway payment and refund identifiers are not included.</summary>
public record MemberOrderDto(
    string Id,
    string ArticleTitle,
    int Quantity,
    decimal UnitPrice,
    decimal Amount,
    string Currency,
    string Gateway,
    string Status,
    UserAddress? ShippingAddress,
    string? Carrier,
    string? TrackingNumber,
    DateTime CreatedAt,
    bool CanDownloadInvoice,
    bool CanRequestRefund,
    MemberRefundRequest? RefundRequest);


public record AnalyticsDto(
    int TotalOrders,
    IReadOnlyDictionary<string, int> OrdersByStatus,
    decimal Revenue,
    decimal Refunded,
    int AbandonedCheckouts,
    IReadOnlyList<string> Warnings);

public record AuditEntryDto(string Id, DateTime At, string ActorEmail, string Action, string Target, string Details);

public record HealthDto(string Status, string Api, string Database, DateTime CheckedAt);

public record DashboardDto(long PublishedArticles, long ArticlesInReview, long Drafts, long Members, long PaidOrders, decimal Revenue);
