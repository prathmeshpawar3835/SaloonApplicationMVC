using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SalonMitra.Domain.Enums;
using SalonMitra.Infrastructure.Data;
using SalonMitra.Infrastructure.Integrations;
using SalonMitra.Infrastructure.Services;
using SalonMitra.Web.Infrastructure;

namespace SalonMitra.Web.Controllers;

public record CheckoutScreen(string OrderId, string KeyId, decimal Amount, string Name, string Description, bool TestMode, string ReturnUrl);

/// <summary>
/// The payment window and the two ways a result comes back: the browser (signature checked) and the gateway's webhook.
/// An order id is long and random, so knowing it is what lets a payer open its page.
/// </summary>
[Route("pay")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class PaymentsController(AppDbContext db, CommerceService commerce, Razorpay razorpay) : Controller
{
    [HttpGet("{orderId}")]
    public async Task<IActionResult> Checkout(string orderId, string? back)
    {
        var order = await db.PaymentOrders.AsNoTracking().SingleOrDefaultAsync(o => o.ProviderOrderId == orderId && o.Status == GatewayStatus.Created);
        if (order is null || !razorpay.IsConfigured) return NotFound();
        if (razorpay.IsDummy) return View("DummyCheckout", new CheckoutScreen(orderId, "", order.Amount, await db.Tenants.AsNoTracking().Where(t => t.Id == order.TenantId).Select(t => t.Name).SingleAsync(), order.Purpose.ToString(), true, Url.IsLocalUrl(back) ? back! : "/"));
        var salon = await db.Tenants.AsNoTracking().Where(t => t.Id == order.TenantId).Select(t => t.Name).SingleAsync();
        // Only this page may load the gateway's script and frame.
        Response.Headers.ContentSecurityPolicy = "default-src 'self'; style-src 'self' 'unsafe-inline' https://fonts.googleapis.com; font-src 'self' https://fonts.gstatic.com; " +
            "img-src 'self' data: https://*.razorpay.com; script-src 'self' https://checkout.razorpay.com; frame-src https://api.razorpay.com https://checkout.razorpay.com; " +
            "connect-src 'self' https://*.razorpay.com; frame-ancestors 'none'";
        return View(new CheckoutScreen(orderId, razorpay.KeyId!, order.Amount, salon, order.Purpose.ToString(), razorpay.IsTestMode,
            Url.IsLocalUrl(back) ? back! : "/"));
    }

    /// <summary>Result of the pretend payment page. Works only while the dummy gateway is on.</summary>
    [HttpPost("dummy")]
    public async Task<IActionResult> Dummy(string orderId, string outcome, string? back)
    {
        var target = Url.IsLocalUrl(back) ? back! : "/";
        var order = await db.PaymentOrders.AsNoTracking().SingleOrDefaultAsync(o => o.ProviderOrderId == orderId && o.Status == GatewayStatus.Created);
        if (!razorpay.IsDummy || order is null || !orderId.StartsWith("order_dummy_", StringComparison.Ordinal)) return NotFound();
        HttpContext.Items[HttpTenantContext.PortalTenant] = order.TenantId;
        if (outcome == "pay")
        {
            if (await commerce.CompleteAsync(orderId, "pay_dummy_" + Guid.NewGuid().ToString("N"), order.Amount) is null) return Conflict();
            TempData["Success"] = "Test payment received.";
        }
        else if (outcome == "fail")
        {
            await commerce.FailAsync(orderId, "Test payment failed on purpose.");
            TempData["Error"] = "The test payment failed.";
        }
        return LocalRedirect(target);
    }

    [HttpPost("verify")]
    public async Task<IActionResult> Verify(string razorpay_order_id, string razorpay_payment_id, string razorpay_signature, string? back)
    {
        var order = await db.PaymentOrders.AsNoTracking().SingleOrDefaultAsync(o => o.ProviderOrderId == razorpay_order_id);
        if (order is null || razorpay.IsDummy || !razorpay.VerifyPayment(order.ProviderOrderId, razorpay_payment_id, razorpay_signature))
        {
            TempData["Error"] = "The payment could not be verified. If money left your account, it will be confirmed or returned by the gateway.";
        }
        else if (!await razorpay.ConfirmCaptureAsync(order.ProviderOrderId, razorpay_payment_id, order.Amount, HttpContext.RequestAborted))
        {
            TempData["Error"] = "Payment confirmation is pending. Check the order before paying again.";
        }
        else
        {
            HttpContext.Items[HttpTenantContext.PortalTenant] = order.TenantId;
            var applied = await commerce.CompleteAsync(order.ProviderOrderId, razorpay_payment_id, order.Amount);
            if (applied?.Status != GatewayStatus.Paid) return Conflict();
            TempData["Success"] = "Payment received. Thank you.";
        }
        return LocalRedirect(Url.IsLocalUrl(back) ? back! : "/");
    }

    [HttpPost("webhook"), IgnoreAntiforgeryToken, RequestSizeLimit(262144)]
    public async Task<IActionResult> Webhook()
    {
        using var buffer = new MemoryStream();
        await Request.Body.CopyToAsync(buffer, HttpContext.RequestAborted);
        var body = buffer.ToArray();
        if (!razorpay.VerifyWebhook(body, Request.Headers["X-Razorpay-Signature"].ToString())) return Unauthorized();
        JsonElement root;
        try { root = JsonSerializer.Deserialize<JsonElement>(body); }
        catch (JsonException) { return BadRequest(); }
        var name = Razorpay.Text(root, "event");
        if (name is not { Length: > 0 and <= 100 }) return BadRequest();
        var eventId = Request.Headers["X-Razorpay-Event-Id"].ToString() is { Length: > 0 } sent ? sent : Convert.ToHexString(SHA256.HashData(body));
        if (eventId.Length > 200) return BadRequest();
        string? orderId = null;
        if (name is "payment.captured" or "order.paid" or "payment.failed")
        {
            if (!root.TryGetProperty("payload", out var payload) || payload.ValueKind != JsonValueKind.Object ||
                !payload.TryGetProperty("payment", out var payment) || payment.ValueKind != JsonValueKind.Object ||
                !payment.TryGetProperty("entity", out var entity)) return BadRequest();
            orderId = Razorpay.Text(entity, "order_id");
            var paymentId = Razorpay.Text(entity, "id");
            if (orderId is not { Length: > 0 and <= 100 } || paymentId is not { Length: > 0 and <= 100 }) return BadRequest();
            var order = await db.PaymentOrders.AsNoTracking().SingleOrDefaultAsync(o => o.ProviderOrderId == orderId);
            if (order is not null)
            {
                HttpContext.Items[HttpTenantContext.PortalTenant] = order.TenantId;
                // Completion is itself once-only, so it runs before the event is noted: a crash in between is retried.
                if (order.ProviderOrderId != orderId) return BadRequest();
                if (name == "payment.failed") await commerce.FailAsync(orderId, "Payment failed at the gateway.");
                else
                {
                    if (!Razorpay.IsCaptured(entity, order.ProviderOrderId, paymentId, order.Amount)) return BadRequest();
                    if (await commerce.CompleteAsync(orderId, paymentId, order.Amount) is null) return Conflict();
                }
            }
        }
        await commerce.LogEventAsync(eventId, name, orderId);
        return Ok();
    }
}
