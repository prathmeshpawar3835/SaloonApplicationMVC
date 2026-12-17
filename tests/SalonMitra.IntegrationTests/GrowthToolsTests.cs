using System.Net;
using System.Text;
using Microsoft.EntityFrameworkCore;
using SalonMitra.Domain.Entities;
using SalonMitra.Domain.Enums;
using SalonMitra.Infrastructure.Services;
using SalonMitra.Infrastructure.Integrations;

namespace SalonMitra.IntegrationTests;

[Collection("app")]
public class GrowthToolsTests(AppFixture app)
{
    private async Task<int> TenantAsync(string slug) { await using var p = app.Db(new FakeTenant(null)); return (await p.Tenants.SingleAsync(t => t.Slug == slug)).Id; }

    [Fact]
    public async Task The_accounting_export_has_the_right_columns_one_row_per_line_and_neutralises_formulas()
    {
        var id = await TenantAsync("glow-studio");
        await using var db = app.Db(new FakeTenant(id));
        var today = app.Clock.Today;
        var branch = await db.Branches.FirstAsync();
        var customer = new Customer { FullName = "=HYPERLINK(\"x\")", Mobile = "9000077777" };
        var product = new Product { Name = "Export serum", SellingPrice = 100, GstPercent = 18 };
        db.AddRange(customer, product);
        await db.SaveChangesAsync();
        db.Stocks.Add(new BranchStock { BranchId = branch.Id, ProductId = product.Id, Quantity = 10 });
        await db.SaveChangesAsync();
        await using var billing = app.Db(new FakeTenant(id, branch.Id));
        await new BillingService(billing, new SalonClock(TimeProvider.System)).CreateAsync(new BillRequest(Guid.NewGuid(), branch.Id, customer.Id, null, [new BillItem(ItemKind.Product, product.Id, 2, null, 0)], 0, [new BillPayment(PaymentMode.Cash, 100, null)]));
        foreach (var format in Enum.GetValues<AccountingFormat>())
        {
            var bytes = await new AccountingExportService(db, app.Clock).BuildAsync(format, today.AddDays(-400), today);
            var text = Encoding.UTF8.GetString(bytes).TrimStart('﻿');
            var lines = text.Split("\r\n", StringSplitOptions.RemoveEmptyEntries);
            Assert.True(lines.Length > 1, format + " produced no rows");
            Assert.DoesNotContain(",=HYPERLINK", text); Assert.DoesNotContain(",\"=HYPERLINK", text);
            if (format != AccountingFormat.Generic) Assert.Contains("Export serum", text); else Assert.Contains("'=HYPERLINK", text);
            Assert.StartsWith(format switch { AccountingFormat.Xero => "*ContactName", AccountingFormat.QuickBooks => "InvoiceNo", _ => "Date" }, lines[0]);
        }
        Assert.Equal("'=cmd|' calc'!A1", AccountingExportService.Escape("=cmd|' calc'!A1").Replace("\"", ""));
        Assert.Equal("\"a,b\"", AccountingExportService.Escape("a,b"));
        Assert.Equal("-5.00", AccountingExportService.Escape("-5.00"));
        await Assert.ThrowsAsync<BusinessException>(() => new AccountingExportService(db, app.Clock).BuildAsync(AccountingFormat.Xero, today, today.AddDays(-1)));
        Assert.Contains(await db.AuditLogs.ToListAsync(), a => a.Action == "Accounting export");
    }

    [Fact]
    public async Task Only_a_report_user_can_download_the_export_and_it_is_a_csv()
    {
        var owner = await app.SignInAsync("owner@glow.test", "Owner");
        var page = await owner.GetStringAsync("/Owner/Accounting");
        var token = await AppFixture.TokenAsync(owner, "/Owner/Accounting");
        var response = await owner.PostAsync("/Owner/Accounting/Download", AppFixture.Form(("__RequestVerificationToken", token), ("format", "Generic"), ("from", app.Clock.Today.AddDays(-300).ToString("yyyy-MM-dd")), ("to", app.Clock.Today.ToString("yyyy-MM-dd"))));
        Assert.Equal("text/csv", response.Content.Headers.ContentType?.MediaType);
        Assert.Contains("Voucher", await response.Content.ReadAsStringAsync());
        Assert.Contains("Download CSV", page);
        Assert.NotEqual(HttpStatusCode.OK, (await app.Browser().GetAsync("/Owner/Accounting")).StatusCode);
    }

    [Fact]
    public async Task The_branch_comparison_lists_every_active_branch_and_the_suggestions_page_loads()
    {
        var id = await TenantAsync("glow-studio");
        await using var db = app.Db(new FakeTenant(id));
        var report = await new ReportService(db, app.Clock).RunAsync("branchcompare", app.Clock.Today.AddDays(-400), app.Clock.Today, null);
        Assert.Equal(await db.Branches.CountAsync(b => b.IsActive), report.Rows.Count);
        Assert.Equal("Average rating", report.Columns[^1]);
        var owner = await app.SignInAsync("owner@glow.test", "Owner");
        Assert.Contains("Smart suggestions", await owner.GetStringAsync("/Owner/Insights"));
        Assert.Contains("Branch comparison", await owner.GetStringAsync("/Owner/Reports"));
    }

    [Fact]
    public async Task The_discover_page_lists_only_salons_that_opted_in_and_shows_nothing_private()
    {
        var glow = await TenantAsync("glow-studio");
        async Task SetAsync(bool on) { await using var db = app.Db(new FakeTenant(glow)); var t = await db.Tenants.SingleAsync(x => x.Id == glow); (t.ListInDirectory, t.City) = (on, "Pune"); await db.SaveChangesAsync(); }
        var anon = app.Browser();
        await SetAsync(false);
        try
        {
            var before = await anon.GetStringAsync("/discover");
            Assert.DoesNotContain("href=\"/book/glow-studio\"", before);
            await SetAsync(true);
            var after = await anon.GetStringAsync("/discover?city=Pune");
            Assert.Contains("href=\"/book/glow-studio\"", after);
            Assert.DoesNotContain("urban-cuts", after);
            Assert.DoesNotContain("owner@glow.test", after);
            Assert.DoesNotContain("href=\"/book/glow-studio\"", await anon.GetStringAsync("/discover?city=Delhi"));
        }
        finally { await SetAsync(false); }
    }

    [Fact]
    public async Task Queued_marketing_messages_are_suppressed_when_the_customer_withdraws_consent()
    {
        var tenantId = await TenantAsync("glow-studio");
        await using var db = app.Db(new FakeTenant(tenantId));
        var customer = new Customer { FullName = "Consent test", Mobile = "9000042424", MarketingOptIn = true };
        db.Customers.Add(customer);
        await db.SaveChangesAsync();
        var due = app.Clock.UtcNow.AddYears(-1);
        var note = new OutboxMessage
        {
            CustomerId = customer.Id, RequiresMarketingConsent = true, Channel = MessageChannel.Sms,
            Recipient = customer.Mobile, Body = "Test campaign", NextAttemptUtc = due, DedupeKey = "consent-fixture:" + customer.Id
        };
        db.Messages.Add(note);
        await db.SaveChangesAsync();
        customer.MarketingOptIn = false;
        await db.SaveChangesAsync();
        await using var job = app.Db(new FakeTenant(null));
        var sender = new CapturingSender();
        await new MessageQueue(job, sender, new SalonClock(new FixedTime(new DateTimeOffset(due)))).SendDueAsync();
        Assert.DoesNotContain(customer.Mobile, sender.Recipients);
        Assert.Equal(MessageStatus.Suppressed, await db.Messages.Where(message => message.Id == note.Id).Select(message => message.Status).SingleAsync());
    }

    private sealed class CapturingSender : IMessageSender
    {
        public List<string> Recipients { get; } = [];
        public bool IsConfigured(MessageChannel channel) => true;
        public Task<SendResult> SendAsync(MessageChannel channel, string to, string? subject, string body, CancellationToken ct = default)
        {
            Recipients.Add(to);
            return Task.FromResult(new SendResult(false, true, "Test transport"));
        }
    }

    private sealed class FixedTime(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    [Fact]
    public async Task The_directory_search_uses_only_active_branch_offers_and_effective_prices()
    {
        var tenantId = await TenantAsync("glow-studio");
        await using var db = app.Db(new FakeTenant(tenantId));
        var salon = await db.Tenants.SingleAsync(t => t.Id == tenantId);
        var previous = salon.ListInDirectory;
        salon.ListInDirectory = true;
        var service = new SalonService { Name = "Directory price fixture", Category = "Directory test", Price = 500, DurationMinutes = 30 };
        db.Services.Add(service);
        await db.SaveChangesAsync();
        var branches = await db.Branches.Where(b => b.IsActive).OrderBy(b => b.Id).ToListAsync();
        var main = branches[0];
        var originalLocation = (main.Latitude, main.Longitude);
        (main.Latitude, main.Longitude) = (18.5204, 73.8567);
        foreach (var branch in branches)
            db.ServiceBranches.Add(new ServiceBranch { ServiceId = service.Id, BranchId = branch.Id, Available = branch == branches[0], Price = 200 });
        await db.SaveChangesAsync();
        using var browser = app.Browser();
        try
        {
            const string search = "/discover?q=Directory%20price%20fixture&category=Directory%20test&maxPrice=";
            Assert.DoesNotContain("href=\"/book/glow-studio\"", await browser.GetStringAsync(search + "199"));
            Assert.Contains("href=\"/book/glow-studio\"", await browser.GetStringAsync(search + "200"));
            Assert.DoesNotContain("href=\"/book/urban-cuts\"", await browser.GetStringAsync(search + "200"));
            var token = await AppFixture.TokenAsync(browser, "/discover");
            using var nearby = await browser.PostAsync("/discover/nearby", AppFixture.Form(
                ("__RequestVerificationToken", token), ("latitude", "18.5254"), ("longitude", "73.8567"),
                ("radius", "5"), ("category", service.Category), ("maxPrice", "200")));
            Assert.Equal(HttpStatusCode.OK, nearby.StatusCode);
            var page = await nearby.Content.ReadAsStringAsync();
            Assert.Contains("href=\"/book/glow-studio\"", page);
            Assert.DoesNotContain("href=\"/book/urban-cuts\"", page);
        }
        finally
        {
            db.ServiceBranches.RemoveRange(await db.ServiceBranches.Where(s => s.ServiceId == service.Id).ToListAsync());
            db.Services.Remove(service);
            salon.ListInDirectory = previous;
            (main.Latitude, main.Longitude) = originalLocation;
            await db.SaveChangesAsync();
        }
    }
}
