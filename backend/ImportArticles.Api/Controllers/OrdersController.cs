using System.Security.Claims;
using System.IdentityModel.Tokens.Jwt;
using ImportArticles.Api.Contracts;
using ImportArticles.Api.Data;
using ImportArticles.Api.Domain;
using ImportArticles.Api.Options;
using ImportArticles.Api.Payments;
using ImportArticles.Api.Security;
using ImportArticles.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using MongoDB.Driver;

namespace ImportArticles.Api.Controllers;

[ApiController]
[Route("api")]
public class OrdersController(AppDb db, PaymentSettingsService payments, AccessService access, IOptions<FrontendOptions> frontend, ILogger<OrdersController> logger) : ControllerBase
{
    [HttpGet("payments/gateways")]
    public async Task<ActionResult<IReadOnlyList<string>>> ConfiguredGateways([FromQuery] string currency = "USD", CancellationToken ct = default) =>
        Ok((await payments.AvailableAsync(currency.ToUpperInvariant(), ct)).Select(g => g.Name).ToList());

    [HttpPost("orders")]
    [Authorize]
    public async Task<ActionResult<CheckoutResponse>> Create(CreateOrderRequest request, CancellationToken ct)
    {
        var gateway = payments.Find(request.Gateway);
        if (gateway is null) return BadRequest(new { error = "This payment option is not available." });

        var settings = await payments.GetAsync(gateway.Name, ct);
        if (!settings.Enabled || !gateway.HasCredentials(settings))
            return BadRequest(new { error = "This payment option is not available." });

        if (request.Quantity < 1 || request.Quantity > 1_000_000)
            return BadRequest(new { error = "Quantity must be between 1 and 1,000,000." });

        var article = await db.Articles.Find(a => a.Id == request.ArticleId && a.Status == ArticleStatus.Published).FirstOrDefaultAsync(ct);
        if (article is null || article.PriceTiers.Count == 0) return BadRequest(new { error = "This item is not available for purchase." });

        const string currency = "INR";
        if (!gateway.SupportsCurrency(currency))
            return BadRequest(new { error = $"{gateway.DisplayName} does not accept {currency} payments." });

        var unitPrice = LandedCost.UnitPriceFor(article.PriceTiers, request.Quantity);
        var userId = CurrentUserId();
        var profile = await access.GetProfileAsync(userId, ct);
        if (profile is null) return Unauthorized();

        var owner = await db.Users.Find(u => u.Id == userId).FirstOrDefaultAsync(ct);
        var address = owner?.Addresses.FirstOrDefault(a => a.Id == request.AddressId);
        if (address is null) return BadRequest(new { error = "Choose a delivery address before paying." });

        var order = new Order
        {
            UserId = userId,
            UserEmail = profile.Email,
            ArticleId = article.Id,
            ArticleTitle = article.Title,
            Quantity = request.Quantity,
            UnitPrice = unitPrice,
            Amount = decimal.Round(unitPrice * request.Quantity, 2),
            Currency = currency,
            Gateway = gateway.Name,
            ShippingAddress = address,
        };
        await db.Orders.InsertOneAsync(order, cancellationToken: ct);

        try
        {
            var returnBase = $"{frontend.Value.BaseUrl.TrimEnd('/')}/checkout";
            var checkout = await gateway.CreateCheckoutAsync(
                settings,
                order,
                successUrl: $"{returnBase}/return?orderId={order.Id}&gateway={gateway.Name}",
                cancelUrl: $"{returnBase}/cancel?orderId={order.Id}",
                ct);

            order.GatewayOrderId = checkout.GatewayOrderId;
            await db.Orders.ReplaceOneAsync(o => o.Id == order.Id, order, cancellationToken: ct);
            return Ok(new CheckoutResponse(order, checkout));
        }
        catch (PaymentException ex)
        {
            logger.LogWarning(ex, "Checkout failed for order {OrderId}", order.Id);
            await db.Orders.DeleteOneAsync(o => o.Id == order.Id, ct);
            return BadRequest(new { error = ex.Message });
        }
    }

    [HttpPost("orders/{id}/confirm")]
    [Authorize]
    public async Task<ActionResult<Order>> Confirm(string id, ConfirmPaymentRequest request, CancellationToken ct)
    {
        var order = await db.Orders.Find(o => o.Id == id).FirstOrDefaultAsync(ct);
        if (order is null) return NotFound();
        if (!await CanViewAsync(order, ct)) return Forbid();
        if (order.Status == OrderStatus.Paid) return Ok(order);

        var gateway = payments.Find(order.Gateway);
        if (gateway is null) return BadRequest(new { error = "Payment gateway is no longer available." });

        // Confirmation only needs credentials, so an order paid before a gateway was disabled can still complete.
        var settings = await payments.GetAsync(gateway.Name, ct);
        if (!gateway.HasCredentials(settings))
            return BadRequest(new { error = "Payment gateway is no longer available." });

        try
        {
            var result = await gateway.ConfirmAsync(settings, order, request, ct);
            if (!result.Paid) return BadRequest(new { error = "Payment has not been completed yet." });

            order.Status = OrderStatus.Paid;
            order.GatewayPaymentId = result.PaymentId;
            order.PaidAt = DateTime.UtcNow;
            await db.Orders.ReplaceOneAsync(o => o.Id == order.Id, order, cancellationToken: ct);
            return Ok(order);
        }
        catch (PaymentException ex)
        {
            logger.LogWarning(ex, "Payment confirmation failed for order {OrderId}", order.Id);
            return BadRequest(new { error = ex.Message });
        }
    }

    [HttpGet("orders/mine")]
    [Authorize]
    public async Task<ActionResult<IReadOnlyList<Order>>> Mine(CancellationToken ct) =>
        Ok(await db.Orders.Find(o => o.UserId == CurrentUserId()).SortByDescending(o => o.CreatedAt).ToListAsync(ct));

    [HttpGet("orders")]
    [RequiresPermission(Permissions.OrdersViewAll)]
    public async Task<ActionResult<IReadOnlyList<Order>>> ListAll([FromQuery] int limit = 200, CancellationToken ct = default) =>
        Ok(await db.Orders.Find(_ => true).SortByDescending(o => o.CreatedAt).Limit(Math.Clamp(limit, 1, 500)).ToListAsync(ct));

    private string CurrentUserId() => User.FindFirstValue(JwtRegisteredClaimNames.Sub) ?? "";

    private async Task<bool> CanViewAsync(Order order, CancellationToken ct)
    {
        if (order.UserId == CurrentUserId()) return true;
        var profile = await access.GetProfileAsync(CurrentUserId(), ct);
        return profile?.Permissions.Contains(Permissions.OrdersViewAll) == true;
    }
}
