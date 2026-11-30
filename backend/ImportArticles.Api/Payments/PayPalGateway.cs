using System.Globalization;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json.Nodes;
using ImportArticles.Api.Domain;

namespace ImportArticles.Api.Payments;

public class PayPalGateway(HttpClient http) : IPaymentGateway
{
    public string Name => "paypal";
    public string DisplayName => "PayPal";
    public bool SupportsCurrency(string currency) => currency == "USD";
    public bool HasCredentials(PaymentSettings settings) =>
        !string.IsNullOrWhiteSpace(settings.PublicKey) && !string.IsNullOrWhiteSpace(settings.SecretKey);

    private static string BaseUrl(PaymentSettings settings) =>
        settings.Environment.Equals("live", StringComparison.OrdinalIgnoreCase)
            ? "https://api-m.paypal.com"
            : "https://api-m.sandbox.paypal.com";

    public async Task<CheckoutResult> CreateCheckoutAsync(PaymentSettings settings, Order order, string successUrl, string cancelUrl, CancellationToken ct)
    {
        var baseUrl = BaseUrl(settings);
        var token = await GetAccessTokenAsync(settings, baseUrl, ct);
        var returnUrl = successUrl;

        using var request = new HttpRequestMessage(HttpMethod.Post, $"{baseUrl}/v2/checkout/orders")
        {
            Content = JsonContent.Create(new
            {
                intent = "CAPTURE",
                purchase_units = new[]
                {
                    new
                    {
                        reference_id = order.Id,
                        custom_id = order.Id,
                        description = order.ArticleTitle,
                        amount = new
                        {
                            currency_code = order.Currency,
                            value = order.Amount.ToString("F2", CultureInfo.InvariantCulture),
                        },
                    },
                },
                payment_source = new
                {
                    paypal = new
                    {
                        experience_context = new
                        {
                            return_url = returnUrl,
                            cancel_url = cancelUrl,
                            user_action = "PAY_NOW",
                        },
                    },
                },
            }),
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        using var response = await http.SendAsync(request, ct);
        var body = await response.Content.ReadAsStringAsync(ct);
        if (!response.IsSuccessStatusCode)
            throw new PaymentException($"PayPal could not create the order: {body}");

        var json = JsonNode.Parse(body)!;
        var id = json["id"]?.GetValue<string>() ?? throw new PaymentException("PayPal response did not include an order id.");
        var approveUrl = json["links"]?.AsArray()
            .FirstOrDefault(l => l?["rel"]?.GetValue<string>() is "payer-action" or "approve")?["href"]?.GetValue<string>()
            ?? throw new PaymentException("PayPal response did not include an approval link.");

        return new CheckoutResult("redirect", approveUrl, id, null);
    }

    public async Task<PaymentConfirmation> ConfirmAsync(PaymentSettings settings, Order order, ConfirmPaymentRequest request, CancellationToken ct)
    {
        if (order.GatewayOrderId is null) throw new PaymentException("PayPal order was never created.");

        var baseUrl = BaseUrl(settings);
        var token = await GetAccessTokenAsync(settings, baseUrl, ct);
        using var capture = new HttpRequestMessage(HttpMethod.Post, $"{baseUrl}/v2/checkout/orders/{order.GatewayOrderId}/capture")
        {
            Content = new StringContent("{}", Encoding.UTF8, "application/json"),
        };
        capture.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        capture.Headers.Add("PayPal-Request-Id", $"capture-{order.Id}");

        using var response = await http.SendAsync(capture, ct);
        var body = await response.Content.ReadAsStringAsync(ct);
        if (!response.IsSuccessStatusCode)
            throw new PaymentException($"PayPal payment was not completed: {body}");

        var json = JsonNode.Parse(body)!;
        if (json["status"]?.GetValue<string>() != "COMPLETED")
            return new PaymentConfirmation(false, null);

        var paymentId = json["purchase_units"]?[0]?["payments"]?["captures"]?[0]?["id"]?.GetValue<string>();
        return new PaymentConfirmation(true, paymentId);
    }

    public async Task<string> RefundAsync(PaymentSettings settings, Order order, decimal amount, CancellationToken ct)
    {
        if (order.GatewayPaymentId is null) throw new PaymentException("This order has no PayPal capture to refund.");

        var baseUrl = BaseUrl(settings);
        var token = await GetAccessTokenAsync(settings, baseUrl, ct);
        using var refund = new HttpRequestMessage(HttpMethod.Post, $"{baseUrl}/v2/payments/captures/{order.GatewayPaymentId}/refund")
        {
            Content = JsonContent.Create(new
            {
                amount = new
                {
                    value = amount.ToString("F2", CultureInfo.InvariantCulture),
                    currency_code = order.Currency,
                },
            }),
        };
        refund.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        refund.Headers.Add("PayPal-Request-Id", $"refund-{order.Id}");

        using var response = await http.SendAsync(refund, ct);
        var body = await response.Content.ReadAsStringAsync(ct);
        if (!response.IsSuccessStatusCode)
            throw new PaymentException($"PayPal refund failed: {body}");

        return JsonNode.Parse(body)?["id"]?.GetValue<string>()
            ?? throw new PaymentException("PayPal refund response did not include an id.");
    }

    private async Task<string> GetAccessTokenAsync(PaymentSettings settings, string baseUrl, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, $"{baseUrl}/v1/oauth2/token")
        {
            Content = new FormUrlEncodedContent([new KeyValuePair<string, string>("grant_type", "client_credentials")]),
        };
        var basic = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{settings.PublicKey}:{settings.SecretKey}"));
        request.Headers.Authorization = new AuthenticationHeaderValue("Basic", basic);

        using var response = await http.SendAsync(request, ct);
        var body = await response.Content.ReadAsStringAsync(ct);
        if (!response.IsSuccessStatusCode)
            throw new PaymentException($"PayPal authentication failed: {body}");

        return JsonNode.Parse(body)?["access_token"]?.GetValue<string>()
            ?? throw new PaymentException("PayPal access token missing.");
    }
}
