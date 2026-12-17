using System.Net;
using System.Text;
using Microsoft.EntityFrameworkCore;
using SalonMitra.Domain.Entities;
using SalonMitra.Domain.Enums;
using SalonMitra.Infrastructure.Services;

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
    public async Task Directory_filters_by_area_and_branch_specific_service_price_and_validates_inputs()
    {
        var tenantId = await TenantAsync("glow-studio");
        await using var db = app.Db(new FakeTenant(tenantId));
        var tenant = await db.Tenants.SingleAsync(t => t.Id == tenantId);
        var branch = await db.Branches.OrderBy(b => b.Id).FirstAsync();
        var original = (tenant.ListInDirectory, branch.Area);
        var service = new SalonService { Name = $"Directory Test {Guid.NewGuid():N}", Price = 800, DurationMinutes = 30 };
        db.Services.Add(service);
        try
        {
            tenant.ListInDirectory = true;
            branch.Area = "DirectoryTestArea";
            await db.SaveChangesAsync();
            var local = new ServiceBranch { BranchId = branch.Id, ServiceId = service.Id, Price = 120, Available = true };
            db.ServiceBranches.Add(local);
            await db.SaveChangesAsync();
            using var browser = app.Browser();
            var search = "/discover?area=DirectoryTestArea&service=" + Uri.EscapeDataString(service.Name);
            var link = $"/book/glow-studio?branchId={branch.Id}";
            Assert.Contains(link, await browser.GetStringAsync(search + "&maxPrice=120"));
            Assert.DoesNotContain(link, await browser.GetStringAsync(search + "&maxPrice=119"));
            local.Available = false;
            await db.SaveChangesAsync();
            Assert.DoesNotContain(link, await browser.GetStringAsync(search));
            Assert.Equal(HttpStatusCode.BadRequest, (await browser.GetAsync("/discover?page=-1")).StatusCode);
        }
        finally
        {
            (tenant.ListInDirectory, branch.Area) = original;
            service.IsActive = false;
            await db.SaveChangesAsync();
        }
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
}
