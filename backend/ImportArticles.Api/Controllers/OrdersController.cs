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
public class OrdersController(
    AppDb db,
    PaymentSettingsService payments,
    AccessService access,
    AuditService audit,
    IOptions<FrontendOptions> frontend,
    IOptions<CompanyOptions> company,
    ILogger<OrdersController> logger) : ControllerBase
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

        var rates = await db.LandedCostSettings.Find(s => s.Id == LandedCostSettings.LandedCostSettingsId).FirstOrDefaultAsync(ct)
                    ?? new LandedCostSettings();
        var amount = LandedCost.Quote(article, rates, request.Quantity).OrderTotalInr;
        var taxPercent = rates.IgstPercent;
        var order = new Order
        {
            UserId = userId,
            UserEmail = profile.Email,
            ArticleId = article.Id,
            ArticleTitle = article.Title,
            Quantity = request.Quantity,
            UnitPrice = unitPrice,
            Amount = amount,
            TaxPercent = taxPercent,
            TaxAmount = decimal.Round(amount * taxPercent / (100 + taxPercent), 2),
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
        if (order.Status == OrderStatus.Cancelled) return BadRequest(new { error = "This order was cancelled." });
        // Orders that have already moved past Pending were paid earlier, so there is nothing left to confirm.
        if (order.Status != OrderStatus.Pending) return Ok(order);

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

    [HttpPut("orders/{id}/status")]
    [RequiresPermission(Permissions.OrdersViewAll)]
    public async Task<ActionResult<Order>> UpdateStatus(string id, UpdateOrderStatusRequest request, CancellationToken ct)
    {
        var order = await db.Orders.Find(o => o.Id == id).FirstOrDefaultAsync(ct);
        if (order is null) return NotFound();

        var next = request.Status?.Trim() ?? "";
        if (!OrderStatus.CanMove(order.Status, next))
            return BadRequest(new { error = $"An order cannot move from {order.Status} to {next}." });

        var previous = order.Status;
        order.Status = next;
        if (next == OrderStatus.Cancelled) order.CancelledAt = DateTime.UtcNow;
        if (next == OrderStatus.Shipped)
        {
            order.ShippedAt = DateTime.UtcNow;
            order.Carrier = Clean(request.Carrier);
            order.TrackingNumber = Clean(request.TrackingNumber);
        }
        await db.Orders.ReplaceOneAsync(o => o.Id == order.Id, order, cancellationToken: ct);
        await audit.RecordAsync(CurrentUserId(), "order.status", order.Id,
            $"{previous} -> {next}" + (order.TrackingNumber is null ? "" : $" ({order.Carrier} {order.TrackingNumber})"), ct);
        return Ok(order);
    }

    [HttpPost("orders/{id}/refund-request")]
    [Authorize]
    public async Task<ActionResult<MemberOrderDto>> RequestRefund(string id, [FromBody] RefundRequestBody body, CancellationToken ct)
    {
        var order = await db.Orders.Find(o => o.Id == id).FirstOrDefaultAsync(ct);
        if (order is null || order.UserId != CurrentUserId()) return NotFound();
        if (!CanRequestRefund(order)) return BadRequest(new { error = "This order cannot be refunded." });

        var reason = (body.Reason ?? "").Trim();
        if (reason.Length is 0 or > 500) return BadRequest(new { error = "Please give a reason (up to 500 characters)." });

        order.RefundRequest = new RefundRequest { Reason = reason, RequestedAt = DateTime.UtcNow };
        await db.Orders.ReplaceOneAsync(o => o.Id == order.Id, order, cancellationToken: ct);
        await audit.RecordAsync(CurrentUserId(), "order.refund_requested", order.Id, $"{order.Amount} {order.Currency}: {reason}", ct);
        return Ok(ToMemberDto(order));
    }

    [HttpPost("orders/{id}/refund-request/reject")]
    [RequiresPermission(Permissions.OrdersRefund)]
    public async Task<ActionResult<Order>> RejectRefund(string id, [FromBody] RejectRefundBody body, CancellationToken ct)
    {
        var order = await db.Orders.Find(o => o.Id == id).FirstOrDefaultAsync(ct);
        if (order is null) return NotFound();
        if (order.RefundRequest?.Status != RefundRequestStatus.Requested)
            return BadRequest(new { error = "There is no open refund request for this order." });

        order.RefundRequest.Status = RefundRequestStatus.Rejected;
        order.RefundRequest.ReviewedAt = DateTime.UtcNow;
        order.RefundRequest.ReviewedById = CurrentUserId();
        order.RefundRequest.ReviewNote = string.IsNullOrWhiteSpace(body.Note) ? null : body.Note.Trim();
        await db.Orders.ReplaceOneAsync(o => o.Id == order.Id, order, cancellationToken: ct);
        await audit.RecordAsync(CurrentUserId(), "order.refund_rejected", order.Id, order.RefundRequest.ReviewNote ?? "-", ct);
        return Ok(order);
    }

    [HttpPost("orders/{id}/refund")]
    [RequiresPermission(Permissions.OrdersRefund)]
    public async Task<ActionResult<Order>> Refund(string id, CancellationToken ct)
    {
        var order = await db.Orders.Find(o => o.Id == id).FirstOrDefaultAsync(ct);
        if (order is null) return NotFound();
        if (order.Status is OrderStatus.Pending or OrderStatus.Refunded || order.GatewayPaymentId is null)
            return BadRequest(new { error = "Only paid orders can be refunded." });
        if (order.RefundRequest?.Status != RefundRequestStatus.Requested)
            return BadRequest(new { error = "A refund can only be issued for an open customer request." });

        var gateway = payments.Find(order.Gateway);
        if (gateway is null) return BadRequest(new { error = "Payment gateway is no longer available." });

        var settings = await payments.GetAsync(gateway.Name, ct);
        if (!gateway.HasCredentials(settings))
            return BadRequest(new { error = "Add the gateway keys in Admin → Payments before refunding." });

        try
        {
            var refundAmount = order.Amount - order.TaxAmount;
            order.GatewayRefundId = await gateway.RefundAsync(settings, order, refundAmount, ct);
            order.RefundAmount = refundAmount;
        }
        catch (PaymentException ex)
        {
            logger.LogWarning(ex, "Refund failed for order {OrderId}", order.Id);
            return BadRequest(new { error = ex.Message });
        }

        var previous = order.Status;
        order.Status = OrderStatus.Refunded;
        order.RefundedAt = DateTime.UtcNow;
        order.RefundRequest.Status = RefundRequestStatus.Refunded;
        order.RefundRequest.ReviewedAt = order.RefundedAt;
        order.RefundRequest.ReviewedById = CurrentUserId();
        await db.Orders.ReplaceOneAsync(o => o.Id == order.Id, order, cancellationToken: ct);
        await audit.RecordAsync(CurrentUserId(), "order.refund", order.Id,
            $"{previous} -> Refunded, {order.RefundAmount} {order.Currency} (GST {order.TaxAmount} not refunded) via {order.Gateway}", ct);
        return Ok(order);
    }

    [HttpGet("orders/{id}/invoice")]
    [Authorize]
    public async Task<IActionResult> Invoice(string id, CancellationToken ct)
    {
        var order = await db.Orders.Find(o => o.Id == id).FirstOrDefaultAsync(ct);
        if (order is null) return NotFound();
        if (!await CanViewAsync(order, ct)) return Forbid();
        if (order.GatewayPaymentId is null) return BadRequest(new { error = "Invoices are available after payment." });

        return Content(BuildInvoiceHtml(order), "text/html; charset=utf-8");
    }

    [HttpGet("orders/mine")]
    [Authorize]
    public async Task<ActionResult<IReadOnlyList<MemberOrderDto>>> Mine(CancellationToken ct)
    {
        var orders = await db.Orders.Find(o => o.UserId == CurrentUserId()).SortByDescending(o => o.CreatedAt).ToListAsync(ct);
        return Ok(orders.Select(ToMemberDto).ToList());
    }

    private static bool CanRequestRefund(Order order) =>
        order.GatewayPaymentId is not null
        && order.Status is OrderStatus.Paid or OrderStatus.Processing or OrderStatus.Shipped or OrderStatus.Delivered
        && (order.RefundRequest is null || order.RefundRequest.Status == RefundRequestStatus.Rejected);

    private static MemberOrderDto ToMemberDto(Order o) => new(
        o.Id, o.ArticleTitle, o.Quantity, o.UnitPrice, o.Amount, o.Currency, o.Gateway, o.Status,
        o.ShippingAddress, o.Carrier, o.TrackingNumber, o.CreatedAt,
        CanDownloadInvoice: o.GatewayPaymentId is not null,
        CanRequestRefund: CanRequestRefund(o),
        RefundRequest: o.RefundRequest is null ? null
            : new MemberRefundRequest(o.RefundRequest.Status, o.RefundRequest.Reason, o.RefundRequest.RequestedAt,
                o.RefundRequest.ReviewedAt, o.RefundRequest.ReviewNote));


    [HttpGet("orders")]
    [RequiresPermission(Permissions.OrdersViewAll)]
    public async Task<ActionResult<IReadOnlyList<Order>>> ListAll([FromQuery] int limit = 200, CancellationToken ct = default) =>
        Ok(await db.Orders.Find(_ => true).SortByDescending(o => o.CreatedAt).Limit(Math.Clamp(limit, 1, 500)).ToListAsync(ct));

    private string CurrentUserId() => User.FindFirstValue(JwtRegisteredClaimNames.Sub) ?? "";

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private string BuildInvoiceHtml(Order order)
    {
        var c = company.Value;
        var address = order.ShippingAddress;
        var shipTo = address is null
            ? "Not provided"
            : string.Join("<br/>", new[]
            {
                address.FullName, address.Line1, address.Line2, $"{address.City}, {address.State} {address.Pincode}", $"Phone: {address.Phone}",
            }.Where(line => !string.IsNullOrWhiteSpace(line)).Select(H));
        var paidOn = (order.PaidAt ?? order.CreatedAt).ToString("dd MMM yyyy", System.Globalization.CultureInfo.InvariantCulture);
        var refundNote = order.Status == OrderStatus.Refunded && order.RefundedAt is { } refundedAt
            ? $"<p class=\"refund\">Refunded {H(order.Currency)} {(order.RefundAmount ?? order.Amount - order.TaxAmount).ToString("N2", System.Globalization.CultureInfo.InvariantCulture)} on {refundedAt:dd MMM yyyy}. GST is not refunded.</p>"
            : "";

        return $$"""
            <!doctype html>
            <html lang="en">
            <head>
            <meta charset="utf-8" />
            <title>Invoice {{H(order.Id[..8].ToUpperInvariant())}}</title>
            <style>
              body { font-family: Arial, sans-serif; color: #222; margin: 40px; font-size: 14px; }
              h1 { font-size: 22px; margin: 0 0 4px; }
              table { width: 100%; border-collapse: collapse; margin-top: 20px; }
              th, td { border-bottom: 1px solid #ddd; padding: 8px; text-align: left; }
              th.num, td.num { text-align: right; }
              .total td { font-weight: bold; border-top: 2px solid #222; }
              .refund { color: #b00020; font-weight: bold; }
              .muted { color: #666; }
              @media print { body { margin: 16px; } }
            </style>
            </head>
            <body>
            <h1>Tax Invoice</h1>
            <div class="muted">Invoice {{H(order.Id[..8].ToUpperInvariant())}} · Date {{paidOn}} · Status {{H(order.Status)}}</div>
            {{refundNote}}
            <table style="margin-top:24px; border:none">
              <tr>
                <td style="border:none; width:50%; vertical-align:top">
                  <strong>{{H(c.Name)}}</strong><br/>
                  {{H(c.Address)}}<br/>
                  Email: {{H(c.Email)}} · Phone: {{H(c.Phone)}}<br/>
                  GSTIN: {{H(c.GstNumber)}} · IEC: {{H(c.IecCode)}}
                </td>
                <td style="border:none; width:50%; vertical-align:top">
                  <strong>Bill to</strong><br/>
                  {{shipTo}}<br/>
                  <span class="muted">{{H(order.UserEmail)}}</span>
                </td>
              </tr>
            </table>
            <table>
              <thead><tr><th>Item</th><th class="num">Qty</th><th class="num">Unit price</th><th class="num">Amount</th></tr></thead>
              <tbody>
                <tr>
                  <td>{{H(order.ArticleTitle)}}</td>
                  <td class="num">{{order.Quantity}}</td>
                  <td class="num">{{order.UnitPrice.ToString("N2", System.Globalization.CultureInfo.InvariantCulture)}}</td>
                  <td class="num">{{order.Amount.ToString("N2", System.Globalization.CultureInfo.InvariantCulture)}}</td>
                </tr>
                <tr>
                  <td colspan="3" class="muted">Includes GST at {{order.TaxPercent.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture)}}% (not refundable)</td>
                  <td class="num">{{H(order.Currency)}} {{order.TaxAmount.ToString("N2", System.Globalization.CultureInfo.InvariantCulture)}}</td>
                </tr>
                <tr class="total">
                  <td colspan="3">Total paid ({{H(order.Gateway)}}, reference {{H(order.GatewayPaymentId ?? "-")}})</td>
                  <td class="num">{{H(order.Currency)}} {{order.Amount.ToString("N2", System.Globalization.CultureInfo.InvariantCulture)}}</td>
                </tr>
              </tbody>
            </table>
            <p class="muted">Amounts are as quoted at checkout. Contact {{H(c.Email)}} for a tax breakdown.</p>
            </body>
            </html>
            """;
    }

    private static string H(string? value) => System.Net.WebUtility.HtmlEncode(value ?? "");

    private async Task<bool> CanViewAsync(Order order, CancellationToken ct)
    {
        if (order.UserId == CurrentUserId()) return true;
        var profile = await access.GetProfileAsync(CurrentUserId(), ct);
        return profile?.Permissions.Contains(Permissions.OrdersViewAll) == true;
    }
}
