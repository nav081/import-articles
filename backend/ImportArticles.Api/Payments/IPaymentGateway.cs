using ImportArticles.Api.Domain;

namespace ImportArticles.Api.Payments;

/// <summary>
/// Gateway-agnostic contract. Redirect gateways (Stripe, PayPal) return a URL the browser
/// is sent to; Razorpay returns an order id that the browser passes to Razorpay Checkout.
/// Every gateway verifies payment on the server before the order is marked paid.
/// </summary>
public interface IPaymentGateway
{
    string Name { get; }
    string DisplayName { get; }
    bool SupportsCurrency(string currency);
    bool HasCredentials(PaymentSettings settings);
    Task<CheckoutResult> CreateCheckoutAsync(PaymentSettings settings, Order order, string successUrl, string cancelUrl, CancellationToken ct);
    Task<PaymentConfirmation> ConfirmAsync(PaymentSettings settings, Order order, ConfirmPaymentRequest request, CancellationToken ct);
    /// <summary>Refunds <paramref name="amount"/> of the captured payment and returns the gateway's refund id.</summary>
    Task<string> RefundAsync(PaymentSettings settings, Order order, decimal amount, CancellationToken ct);
}

public sealed record CheckoutResult(string Type, string? RedirectUrl, string? GatewayOrderId, string? KeyId);

public sealed record PaymentConfirmation(bool Paid, string? PaymentId);

public sealed record ConfirmPaymentRequest(string? PaymentId, string? Signature);

public class PaymentException(string message) : Exception(message);

public static class MinorUnits
{
    public static long From(decimal amount) => (long)Math.Round(amount * 100m, MidpointRounding.AwayFromZero);
}
