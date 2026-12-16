using System.Net;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SalonMitra.Domain.Entities;
using SalonMitra.Domain.Enums;
using SalonMitra.Infrastructure.Services;

namespace SalonMitra.IntegrationTests;

[Collection("app")]
public class CommerceTests(AppFixture app)
{
    private async Task<(int TenantId, string Email)> NewSalonAsync()
    {
        var slug = "c-" + Guid.NewGuid().ToString("N")[..10];
        var email = $"owner@{slug}.test";
        using var scope = app.Services.CreateScope();
        await using var db = app.Db(new FakeTenant(null));
        var plan = await db.Plans.SingleAsync(p => p.Code == "STARTER");
        await scope.ServiceProvider.GetRequiredService<OnboardingService>()
            .RegisterAsync(new NewSalon(slug, slug, "Owner", email, app.Password, "Main", plan.Id, false));
        return ((await db.Tenants.SingleAsync(t => t.Slug == slug)).Id, email);
    }

    [Fact]
    public async Task An_upgrade_credits_unused_days_and_is_applied_once()
    {
        var (tenantId, _) = await NewSalonAsync();
        using var scope = app.Services.CreateScope();
        var commerce = scope.ServiceProvider.GetRequiredService<CommerceService>();
        await using var db = app.Db(new FakeTenant(null));
        var growth = await db.Plans.SingleAsync(p => p.Code == "GROWTH");
        db.SubscriptionCoupons.Add(new SubscriptionCoupon { Code = "TEN" + tenantId, Percent = 10, ValidFrom = app.Clock.Today, ValidTo = app.Clock.Today, MaxUses = 1 });
        await db.SaveChangesAsync();

        var invoice = await commerce.CreateInvoiceAsync(tenantId, growth.Id, "ten" + tenantId);
        Assert.Equal(SubscriptionChange.Upgrade, invoice.Kind);
        Assert.Equal(499m, invoice.Credit); // bought today, so nothing of the Starter term is used yet
        Assert.Equal(50m, invoice.Discount);
        Assert.Equal(invoice.Price - invoice.Credit - invoice.Discount + invoice.Tax, invoice.Total);
        Assert.Equal(1, await db.Subscriptions.CountAsync(s => s.TenantId == tenantId));

        await commerce.MarkPaidAsync(invoice.Id, "test", "ref");
        await commerce.MarkPaidAsync(invoice.Id, "test", "ref");

        Assert.Equal(2, await db.Subscriptions.CountAsync(s => s.TenantId == tenantId));
        Assert.Equal(1, (await db.SubscriptionCoupons.AsNoTracking().SingleAsync(c => c.Code == "TEN" + tenantId)).Used);
        await Assert.ThrowsAsync<BusinessException>(() => commerce.CreateInvoiceAsync(tenantId, growth.Id, "TEN" + tenantId));
    }

    [Fact]
    public async Task Gateway_webhook_needs_a_valid_signature_and_counts_once()
    {
        var (tenantId, _) = await NewSalonAsync();
        using var scope = app.Services.CreateScope();
        var commerce = scope.ServiceProvider.GetRequiredService<CommerceService>();
        await using var db = app.Db(new FakeTenant(null));
        var growth = await db.Plans.SingleAsync(p => p.Code == "GROWTH");
        var invoice = await commerce.CreateInvoiceAsync(tenantId, growth.Id, null);
        var orderId = "order_" + Guid.NewGuid().ToString("N");
        db.PaymentOrders.Add(new PaymentOrder { TenantId = tenantId, Purpose = PaymentPurpose.Subscription, ReferenceId = invoice.Id, Amount = invoice.Total, ProviderOrderId = orderId });
        await db.SaveChangesAsync();

        string Payload(long amount, string currency, bool captured, string status) =>
            System.Text.Json.JsonSerializer.Serialize(new { @event = "payment.captured", payload = new { payment = new { entity =
                new { id = "pay_1", order_id = orderId, amount, currency, captured, status } } } });
        var expected = (long)(invoice.Total * 100m);
        var body = Payload(expected, "INR", true, "captured");
        string Sign() => Convert.ToHexString(HMACSHA256.HashData(Encoding.UTF8.GetBytes(AppFixture.WebhookSecret), Encoding.UTF8.GetBytes(body))).ToLowerInvariant();
        var client = app.Browser();
        async Task<HttpStatusCode> SendAsync(string signature)
        {
            var request = new HttpRequestMessage(HttpMethod.Post, "/pay/webhook") { Content = new StringContent(body, Encoding.UTF8, "application/json") };
            request.Headers.Add("X-Razorpay-Signature", signature);
            request.Headers.Add("X-Razorpay-Event-Id", "evt_" + orderId);
            return (await client.SendAsync(request)).StatusCode;
        }

        Assert.Equal(HttpStatusCode.Unauthorized, await SendAsync("forged"));
        Assert.Equal(1, await db.Subscriptions.CountAsync(s => s.TenantId == tenantId));

        foreach (var bad in new[] { "{", "[]", Payload(expected + 1, "INR", true, "captured"),
            Payload(expected, "USD", true, "captured"), Payload(expected, "INR", false, "captured"),
            Payload(expected, "INR", true, "authorized") })
        {
            body = bad;
            Assert.Equal(HttpStatusCode.BadRequest, await SendAsync(Sign()));
        }
        Assert.Equal(GatewayStatus.Created, (await db.PaymentOrders.AsNoTracking().SingleAsync(o => o.ProviderOrderId == orderId)).Status);
        Assert.False(await db.PaymentLogs.AnyAsync(l => l.EventId == "evt_" + orderId));
        body = Payload(expected, "INR", true, "captured");
        var good = Sign();
        Assert.Equal(HttpStatusCode.OK, await SendAsync(good));
        Assert.Equal(HttpStatusCode.OK, await SendAsync(good));

        Assert.Equal(2, await db.Subscriptions.CountAsync(s => s.TenantId == tenantId));
        Assert.Equal(1, await db.PaymentLogs.CountAsync(l => l.EventId == "evt_" + orderId));
        Assert.Equal(InvoicePaymentStatus.Paid, (await db.SubscriptionInvoices.AsNoTracking().SingleAsync(i => i.Id == invoice.Id)).Status);
        orderId = "order_" + Guid.NewGuid().ToString("N");
        db.PaymentOrders.Add(new PaymentOrder { TenantId = tenantId, Purpose = PaymentPurpose.Subscription, ReferenceId = invoice.Id,
            Amount = invoice.Total, ProviderOrderId = orderId });
        await db.SaveChangesAsync();
        body = Payload(expected, "INR", true, "captured");
        Assert.Equal(HttpStatusCode.Conflict, await SendAsync(Sign()));
        Assert.Equal(GatewayStatus.Created, (await db.PaymentOrders.AsNoTracking().SingleAsync(o => o.ProviderOrderId == orderId)).Status);
    }

    [Fact]
    public async Task An_expired_salon_can_still_request_a_renewal()
    {
        var (tenantId, email) = await NewSalonAsync();
        await using var db = app.Db(new FakeTenant(null));
        await db.Subscriptions.Where(s => s.TenantId == tenantId).ExecuteUpdateAsync(u => u
            .SetProperty(s => s.StartsOn, app.Clock.Today.AddDays(-90)).SetProperty(s => s.EndsOn, app.Clock.Today.AddDays(-60)));
        var owner = await app.SignInAsync(email, "Owner");
        var plan = await db.Plans.SingleAsync(p => p.Code == "STARTER");

        var token = await AppFixture.TokenAsync(owner, "/Owner/Subscription");
        var response = await owner.PostAsync("/Owner/Subscription/Order", AppFixture.Form(("__RequestVerificationToken", token), ("planId", plan.Id.ToString())));

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal(1, await db.SubscriptionInvoices.CountAsync(i => i.TenantId == tenantId && i.Status == InvoicePaymentStatus.Pending));
    }

    [Fact]
    public async Task Sign_up_is_closed_unless_the_platform_opens_it()
    {
        var client = app.Browser();
        Assert.Contains("not open", await client.GetStringAsync("/Signup"));
    }
}
