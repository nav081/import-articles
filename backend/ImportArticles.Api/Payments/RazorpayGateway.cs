using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json.Nodes;
using ImportArticles.Api.Domain;

namespace ImportArticles.Api.Payments;

public class RazorpayGateway(HttpClient http) : IPaymentGateway
{
    public string Name => "razorpay";
    public string DisplayName => "Razorpay";
    public bool SupportsCurrency(string currency) => currency == "INR";
    public bool HasCredentials(PaymentSettings settings) =>
        !string.IsNullOrWhiteSpace(settings.PublicKey) && !string.IsNullOrWhiteSpace(settings.SecretKey);

    public async Task<CheckoutResult> CreateCheckoutAsync(PaymentSettings settings, Order order, string successUrl, string cancelUrl, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "https://api.razorpay.com/v1/orders")
        {
            Content = JsonContent.Create(new
            {
                amount = MinorUnits.From(order.Amount),
                currency = order.Currency,
                receipt = order.Id,
                notes = new { orderId = order.Id, articleId = order.ArticleId },
            }),
        };
        var basic = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{settings.PublicKey}:{settings.SecretKey}"));
        request.Headers.Authorization = new AuthenticationHeaderValue("Basic", basic);

        using var response = await http.SendAsync(request, ct);
        var body = await response.Content.ReadAsStringAsync(ct);
        if (!response.IsSuccessStatusCode)
            throw new PaymentException($"Razorpay could not create the order: {body}");

        var gatewayOrderId = JsonNode.Parse(body)?["id"]?.GetValue<string>()
            ?? throw new PaymentException("Razorpay response did not include an order id.");

        return new CheckoutResult("razorpay", null, gatewayOrderId, settings.PublicKey);
    }

    public Task<PaymentConfirmation> ConfirmAsync(PaymentSettings settings, Order order, ConfirmPaymentRequest request, CancellationToken ct)
    {
        if (order.GatewayOrderId is null || request.PaymentId is null || request.Signature is null)
            throw new PaymentException("Missing Razorpay payment details.");

        // The signature proves the payment came from Razorpay for this exact order.
        var valid = RazorpaySignature.IsValid(order.GatewayOrderId, request.PaymentId, request.Signature, settings.SecretKey);
        if (!valid) throw new PaymentException("Razorpay payment signature is invalid.");

        return Task.FromResult(new PaymentConfirmation(true, request.PaymentId));
    }

    public async Task<string> RefundAsync(PaymentSettings settings, Order order, decimal amount, CancellationToken ct)
    {
        if (order.GatewayPaymentId is null) throw new PaymentException("This order has no Razorpay payment to refund.");

        using var request = new HttpRequestMessage(HttpMethod.Post, $"https://api.razorpay.com/v1/payments/{order.GatewayPaymentId}/refund")
        {
            Content = JsonContent.Create(new { amount = MinorUnits.From(amount), notes = new { orderId = order.Id } }),
        };
        var basic = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{settings.PublicKey}:{settings.SecretKey}"));
        request.Headers.Authorization = new AuthenticationHeaderValue("Basic", basic);

        using var response = await http.SendAsync(request, ct);
        var body = await response.Content.ReadAsStringAsync(ct);
        if (!response.IsSuccessStatusCode)
            throw new PaymentException($"Razorpay refund failed: {body}");

        return JsonNode.Parse(body)?["id"]?.GetValue<string>()
            ?? throw new PaymentException("Razorpay refund response did not include an id.");
    }
}
