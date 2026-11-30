using ImportArticles.Api.Domain;
using Stripe.Checkout;

namespace ImportArticles.Api.Payments;

public class StripeGateway : IPaymentGateway
{
    public string Name => "stripe";
    public string DisplayName => "Stripe";
    public bool SupportsCurrency(string currency) => currency == "USD";
    public bool HasCredentials(PaymentSettings settings) => !string.IsNullOrWhiteSpace(settings.SecretKey);

    public async Task<CheckoutResult> CreateCheckoutAsync(PaymentSettings settings, Order order, string successUrl, string cancelUrl, CancellationToken ct)
    {
        var service = new SessionService(new Stripe.StripeClient(settings.SecretKey));
        var session = await service.CreateAsync(new SessionCreateOptions
        {
            Mode = "payment",
            SuccessUrl = successUrl,
            CancelUrl = cancelUrl,
            ClientReferenceId = order.Id,
            CustomerEmail = order.UserEmail,
            LineItems =
            [
                new SessionLineItemOptions
                {
                    Quantity = 1,
                    PriceData = new SessionLineItemPriceDataOptions
                    {
                        Currency = order.Currency.ToLowerInvariant(),
                        UnitAmount = MinorUnits.From(order.Amount),
                        ProductData = new SessionLineItemPriceDataProductDataOptions { Name = order.ArticleTitle },
                    },
                },
            ],
            Metadata = new Dictionary<string, string> { ["orderId"] = order.Id },
        }, cancellationToken: ct);

        return new CheckoutResult("redirect", session.Url, session.Id, null);
    }

    public async Task<PaymentConfirmation> ConfirmAsync(PaymentSettings settings, Order order, ConfirmPaymentRequest request, CancellationToken ct)
    {
        if (order.GatewayOrderId is null) throw new PaymentException("Stripe session was never created.");

        var service = new SessionService(new Stripe.StripeClient(settings.SecretKey));
        var session = await service.GetAsync(order.GatewayOrderId, cancellationToken: ct);
        var paid = session.PaymentStatus == "paid";
        return new PaymentConfirmation(paid, session.PaymentIntentId);
    }

    public async Task<string> RefundAsync(PaymentSettings settings, Order order, decimal amount, CancellationToken ct)
    {
        if (order.GatewayPaymentId is null) throw new PaymentException("This order has no Stripe payment to refund.");

        var service = new Stripe.RefundService(new Stripe.StripeClient(settings.SecretKey));
        var refund = await service.CreateAsync(new Stripe.RefundCreateOptions
        {
            PaymentIntent = order.GatewayPaymentId,
            Amount = MinorUnits.From(amount),
            Metadata = new Dictionary<string, string> { ["orderId"] = order.Id },
        }, cancellationToken: ct);
        return refund.Id;
    }
}
