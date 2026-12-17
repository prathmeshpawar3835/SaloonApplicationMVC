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
            await commerce.CompleteAsync(orderId, "pay_dummy_" + Guid.NewGuid().ToString("N"));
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
    public async Task<IActionResult> Verify(string razorpay_order_id, string razorpay_payment_id, string razorpay_signature, string? back, CancellationToken ct)
    {
        if (!razorpay.VerifyPayment(razorpay_order_id, razorpay_payment_id, razorpay_signature))
        {
            TempData["Error"] = "The payment could not be verified. If money left your account, it will be confirmed or returned by the gateway.";
        }
        else
        {
            var order = await db.PaymentOrders.AsNoTracking().SingleOrDefaultAsync(o => o.ProviderOrderId == razorpay_order_id, ct);
            if (order is null) return NotFound();
            var payment = await razorpay.FetchPaymentAsync(razorpay_payment_id, ct);
            if (payment?.MatchesCapture(razorpay_payment_id, razorpay_order_id, order.Amount) == true)
            {
                HttpContext.Items[HttpTenantContext.PortalTenant] = order.TenantId;
                await commerce.CompleteAsync(razorpay_order_id, razorpay_payment_id);
                TempData["Success"] = "Payment received. Thank you.";
            }
            else TempData["Error"] = "Payment confirmation is pending. Check its status before making another payment.";
        }
        return LocalRedirect(Url.IsLocalUrl(back) ? back! : "/");
    }

    [HttpPost("webhook"), IgnoreAntiforgeryToken, RequestSizeLimit(256 * 1024)]
    public async Task<IActionResult> Webhook(CancellationToken ct)
    {
        using var reader = new StreamReader(Request.Body, Encoding.UTF8);
        var body = await reader.ReadToEndAsync(ct);
        if (!razorpay.VerifyWebhook(body, Request.Headers["X-Razorpay-Signature"].ToString())) return Unauthorized();

        JsonDocument json;
        try { json = JsonDocument.Parse(body); }
        catch (JsonException) { return BadRequest(); }
        using (json) return await ProcessWebhookAsync(json.RootElement, body, ct);
    }

    private async Task<IActionResult> ProcessWebhookAsync(JsonElement root, string body, CancellationToken ct)
    {
        static bool Get(JsonElement parent, string key, out JsonElement value)
        {
            value = default;
            return parent.ValueKind == JsonValueKind.Object && parent.TryGetProperty(key, out value);
        }
        if (!Get(root, "event", out var eventName) || eventName.ValueKind != JsonValueKind.String
            || eventName.GetString() is not { Length: > 0 and <= 100 } name) return BadRequest();
        var eventId = Request.Headers["X-Razorpay-Event-Id"].ToString() is { Length: > 0 and <= 100 } sent
            ? sent : Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(body)));
        string? orderId = null;
        if (name is "payment.captured" or "order.paid" or "payment.failed"
            && Get(root, "payload", out var payload) && Get(payload, "payment", out var payment)
            && Get(payment, "entity", out var entity) && RazorpayPayment.FromJson(entity) is { OrderId: { Length: > 0 } providerOrderId } result)
        {
            orderId = providerOrderId;
            var order = await db.PaymentOrders.AsNoTracking().SingleOrDefaultAsync(o => o.ProviderOrderId == orderId, ct);
            if (order is not null)
            {
                HttpContext.Items[HttpTenantContext.PortalTenant] = order.TenantId;
                // Completion is itself once-only, so it runs before the event is noted: a crash in between is retried.
                if (name is "payment.captured" or "order.paid")
                {
                    if (!result.MatchesCapture(result.Id, orderId, order.Amount)) return UnprocessableEntity();
                    await commerce.CompleteAsync(orderId, result.Id);
                }
                else if (result.Status == "failed") await commerce.FailAsync(orderId, "Payment failed at the gateway.");
            }
        }
        else if (name is "payment.captured" or "order.paid") return BadRequest();
        await commerce.LogEventAsync(eventId, name, orderId);
        return Ok();
    }
}
