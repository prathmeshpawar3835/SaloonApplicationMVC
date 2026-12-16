using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SalonMitra.Domain.Entities;
using SalonMitra.Domain.Enums;
using SalonMitra.Infrastructure.Data;
using SalonMitra.Infrastructure.Services;
using SkiaSharp;

namespace SalonMitra.IntegrationTests;

[Collection("app")]
public class LedgerTests(AppFixture app)
{
    private record Salon(int TenantId, int BranchId, int CustomerId, int ProductId);

    private class FakeReader(string text, bool available = true) : IKhataReader
    {
        public Task<ReadResult> ReadAsync(byte[] image, CancellationToken cancel = default) =>
            Task.FromResult(available ? new ReadResult(true, "Fake", text, 90, null) : new ReadResult(false, "Fake", "", 0, "No language files."));
    }

    private async Task<Salon> ArrangeAsync()
    {
        var slug = "l-" + Guid.NewGuid().ToString("N")[..10];
        using var scope = app.Services.CreateScope();
        await using var platform = app.Db(new FakeTenant(null));
        var plan = await platform.Plans.SingleAsync(p => p.Code == "GROWTH");
        await scope.ServiceProvider.GetRequiredService<OnboardingService>()
            .RegisterAsync(new NewSalon(slug, slug, "Owner", $"owner@{slug}.test", app.Password, "Main", plan.Id, false));
        var tenantId = (await platform.Tenants.SingleAsync(t => t.Slug == slug)).Id;
        await using var db = app.Db(new FakeTenant(tenantId));
        (await db.Tenants.SingleAsync(t => t.Id == tenantId)).PricesIncludeTax = false;
        var branch = await db.Branches.SingleAsync();
        var customer = new Customer { FullName = "Asha Patil", Mobile = "9000000001" };
        var product = new Product { Name = "Serum", SellingPrice = 100, GstPercent = 0 };
        db.AddRange(customer, product);
        await db.SaveChangesAsync();
        db.Stocks.Add(new BranchStock { BranchId = branch.Id, ProductId = product.Id, Quantity = 100 });
        await db.SaveChangesAsync();
        return new(tenantId, branch.Id, customer.Id, product.Id);
    }

    private AppDbContext Db(Salon s) => app.Db(new FakeTenant(s.TenantId, s.BranchId));
    private LedgerService Ledger(AppDbContext db) => new(db, app.Clock);

    private KhataService Khata(AppDbContext db, string text = "", bool available = true) =>
        new(db, new FileService(db, app.Services.GetRequiredService<IConfiguration>()), new FakeReader(text, available), app.Clock, new SubscriptionService(db, app.Clock));

    private static async Task<int> BillAsync(AppDbContext db, Salon s, decimal quantity, decimal paid)
    {
        var result = await new BillingService(db, TimeProviderClock(db)).CreateAsync(new BillRequest(Guid.NewGuid(), s.BranchId, s.CustomerId, null,
            [new BillItem(ItemKind.Product, s.ProductId, quantity, null, 0)], 0, paid > 0 ? [new BillPayment(PaymentMode.Cash, paid, null)] : []));
        return result.Id;
    }

    private static SalonClock TimeProviderClock(AppDbContext _) => new(TimeProvider.System);

    private static byte[] Png()
    {
        using var bitmap = new SKBitmap(200, 100);
        bitmap.Erase(SKColors.White);
        using var image = SKImage.FromBitmap(bitmap);
        return image.Encode(SKEncodedImageFormat.Png, 100).ToArray();
    }

    [Fact]
    public async Task Statement_shows_bills_payments_and_old_khata_with_a_running_balance()
    {
        var s = await ArrangeAsync();
        await using var db = Db(s);
        await Khata(db).EmptyPageAsync("p");
        db.LedgerEntries.Add(new CustomerLedgerEntry { CustomerId = s.CustomerId, EntryDate = new DateOnly(2026, 1, 5), Kind = LedgerKind.OpeningDue, Debit = 700 });
        await db.SaveChangesAsync();
        await BillAsync(db, s, 3, 100); // 300 billed, 100 paid -> 200 owed

        var statement = await Ledger(db).StatementAsync(s.CustomerId);
        Assert.Equal(900m, statement.Dues);
        Assert.Equal(statement.Dues, statement.Lines[^1].Balance);
        Assert.Equal(1000m, statement.TotalBilled);
        Assert.Equal(100m, statement.TotalReceived);
        Assert.Equal("Brought forward", statement.Lines[0].Kind);
        Assert.Equal(900m, await Ledger(db).DuesAsync(s.CustomerId));
    }

    [Fact]
    public async Task One_payment_settles_the_old_khata_first_then_the_oldest_bills()
    {
        var s = await ArrangeAsync();
        await using var db = Db(s);
        db.LedgerEntries.Add(new CustomerLedgerEntry { CustomerId = s.CustomerId, EntryDate = new DateOnly(2026, 1, 5), Kind = LedgerKind.OpeningDue, Debit = 500 });
        await db.SaveChangesAsync();
        var first = await BillAsync(db, s, 2, 0);  // 200
        var second = await BillAsync(db, s, 3, 0); // 300

        var told = await Ledger(db).ReceiveAsync(s.CustomerId, PaymentMode.Upi, 650, "ref1");
        Assert.Equal(2, told.Count);

        await using var check = Db(s);
        Assert.Equal(350m, await Ledger(check).DuesAsync(s.CustomerId));
        Assert.Equal(150m, (await check.Invoices.SingleAsync(i => i.Id == first)).Paid); // 650 - 500 old khata
        Assert.Equal(300m, (await check.Invoices.SingleAsync(i => i.Id == second)).Balance);
        Assert.Equal(500m, await check.LedgerEntries.Where(e => e.Kind == LedgerKind.OpeningPayment).SumAsync(e => e.Credit));
    }

    [Fact]
    public async Task A_payment_above_the_dues_or_with_odd_decimals_is_refused()
    {
        var s = await ArrangeAsync();
        await using var db = Db(s);
        await BillAsync(db, s, 1, 0);
        await Assert.ThrowsAsync<BusinessException>(() => Ledger(db).ReceiveAsync(s.CustomerId, PaymentMode.Cash, 101, null));
        await Assert.ThrowsAsync<BusinessException>(() => Ledger(db).ReceiveAsync(s.CustomerId, PaymentMode.Cash, 10.555m, null));
        await Assert.ThrowsAsync<BusinessException>(() => Ledger(db).ReceiveAsync(s.CustomerId, PaymentMode.Cash, 0, null));
        Assert.Equal(100m, await Ledger(db).DuesAsync(s.CustomerId));
    }

    [Fact]
    public async Task The_credit_limit_stops_a_bill_that_would_go_over_it()
    {
        var s = await ArrangeAsync();
        await using var db = Db(s);
        (await db.Customers.SingleAsync(c => c.Id == s.CustomerId)).CreditLimit = 500;
        db.LedgerEntries.Add(new CustomerLedgerEntry { CustomerId = s.CustomerId, EntryDate = new DateOnly(2026, 1, 5), Kind = LedgerKind.OpeningDue, Debit = 300 });
        await db.SaveChangesAsync();

        var error = await Assert.ThrowsAsync<BusinessException>(() => BillAsync(db, s, 3, 0)); // would be 600
        Assert.Contains("credit limit", error.Message);
        await using var again = Db(s);
        await BillAsync(again, s, 3, 100); // 300 + 200 unpaid = 500, exactly the limit
        Assert.Equal(500m, await Ledger(again).DuesAsync(s.CustomerId));
    }

    [Fact]
    public async Task Aging_report_puts_old_khata_and_bills_in_the_right_bucket()
    {
        var s = await ArrangeAsync();
        await using var db = Db(s);
        var today = app.Clock.Today;
        db.LedgerEntries.AddRange(
            new CustomerLedgerEntry { CustomerId = s.CustomerId, EntryDate = today.AddDays(-120), Kind = LedgerKind.OpeningDue, Debit = 400 },
            new CustomerLedgerEntry { CustomerId = s.CustomerId, EntryDate = today.AddDays(-40), Kind = LedgerKind.OpeningDue, Debit = 300 },
            new CustomerLedgerEntry { CustomerId = s.CustomerId, EntryDate = today.AddDays(-2), Kind = LedgerKind.OpeningPayment, Credit = 100, Mode = PaymentMode.Cash });
        await db.SaveChangesAsync();
        await BillAsync(db, s, 2, 0);

        var report = await new ReportService(db, app.Clock).RunAsync("aging", today.AddDays(-200), today, null);
        var row = Assert.Single(report.Rows);
        Assert.Equal(200m, row[2]);   // today's bill
        Assert.Equal(300m, row[3]);   // 40 days old
        Assert.Equal(0m, row[4]);
        Assert.Equal(300m, row[5]);   // 120 days old, the 100 received is taken off it
        Assert.Equal(800m, row[6]);
    }

    [Fact]
    public async Task A_photo_becomes_draft_lines_and_nothing_is_posted_until_they_are_checked()
    {
        var s = await ArrangeAsync();
        await using var db = Db(s);
        var text = "10/02/2026 Asha Patil 9000000001 800\nAsha Patil जमा 300\nNew Person 9111111111 450\nTotal 1550";
        var page = await Khata(db, text).FromPhotoAsync("Book 1 page 3", "page.png", new MemoryStream(Png()), null);

        Assert.Equal("Fake", page.Engine);
        Assert.Equal(3, page.Rows.Count);
        Assert.Equal(s.CustomerId, page.Rows.First().CustomerId); // matched by mobile
        Assert.Equal(0m, await Ledger(db).DuesAsync(s.CustomerId));
        Assert.NotNull(page.FileId);

        var edits = page.Rows.Select(r => new KhataRowEdit { Id = r.Id, Post = true, Name = r.Name, Mobile = r.Mobile, Date = r.EntryDate, Amount = r.Amount, IsPayment = r.IsPayment, CustomerId = r.CustomerId }).ToList();
        edits[1].CustomerId = s.CustomerId; // the second line has no mobile, the person picks the customer
        var result = await Khata(db).SaveAsync(page.Id, edits, post: true, finish: false);
        Assert.Empty(result.Problems);
        Assert.Equal(3, result.Posted);

        await using var check = Db(s);
        Assert.Equal(500m, await Ledger(check).DuesAsync(s.CustomerId)); // 800 - 300
        var made = await check.Customers.SingleAsync(c => c.Mobile == "9111111111");
        Assert.Equal(450m, await Ledger(check).DuesAsync(made.Id));
        Assert.Equal(KhataStatus.Posted, (await check.KhataPages.SingleAsync(p => p.Id == page.Id)).Status);
        await Assert.ThrowsAsync<BusinessException>(() => Khata(check).SaveAsync(page.Id, edits, true, false));
    }

    [Fact]
    public async Task A_bad_line_stops_the_whole_post_and_names_the_line()
    {
        var s = await ArrangeAsync();
        await using var db = Db(s);
        var page = await Khata(db, "Nameless Person 400").FromPhotoAsync("p", "p.png", new MemoryStream(Png()), null);
        var row = page.Rows.Single();
        var edits = new List<KhataRowEdit> { new() { Id = row.Id, Post = true, Name = "Nameless Person", Amount = 400 } }; // new customer, no mobile
        var result = await Khata(db).SaveAsync(page.Id, edits, post: true, finish: false);
        Assert.Equal(0, result.Posted);
        Assert.Contains("mobile", result.Problems.Single());
        await using var check = Db(s);
        Assert.Equal(0, await check.LedgerEntries.CountAsync());
        Assert.Equal(KhataStatus.Draft, (await check.KhataPages.SingleAsync(p => p.Id == page.Id)).Status);
    }

    [Fact]
    public async Task Undo_reverses_a_posted_page_and_keeps_the_history()
    {
        var s = await ArrangeAsync();
        await using var db = Db(s);
        var page = await Khata(db, "Asha Patil 9000000001 800").FromPhotoAsync("p", "p.png", new MemoryStream(Png()), null);
        var r = page.Rows.Single();
        await Khata(db).SaveAsync(page.Id, [new() { Id = r.Id, Post = true, Name = r.Name, Mobile = r.Mobile, Amount = 800, CustomerId = s.CustomerId }], true, false);
        await using var mid = Db(s);
        Assert.Equal(800m, await Ledger(mid).DuesAsync(s.CustomerId));

        await Khata(mid).UndoAsync(page.Id);
        await using var check = Db(s);
        Assert.Equal(0m, await Ledger(check).DuesAsync(s.CustomerId));
        Assert.Equal(2, await check.LedgerEntries.CountAsync()); // the original and its reversal
        await Assert.ThrowsAsync<BusinessException>(() => Khata(check).UndoAsync(page.Id));
    }

    [Fact]
    public async Task When_the_reader_is_not_set_up_the_page_still_opens_for_typing()
    {
        var s = await ArrangeAsync();
        await using var db = Db(s);
        var page = await Khata(db, available: false).FromPhotoAsync("p", "p.png", new MemoryStream(Png()), null);
        Assert.Empty(page.Rows);
        Assert.Contains("No language files", page.Note);
        await Khata(db).AddBlankRowsAsync(page.Id, 3);
        Assert.Equal(3, (await db.KhataRows.CountAsync(r => r.KhataPageId == page.Id)));
    }

    [Fact]
    public async Task One_salon_cannot_see_or_change_another_salons_khata()
    {
        var a = await ArrangeAsync();
        var b = await ArrangeAsync();
        await using var dbA = Db(a);
        var page = await Khata(dbA).EmptyPageAsync("secret");
        await using var dbB = Db(b);
        Assert.Empty(await dbB.KhataPages.ToListAsync());
        await Assert.ThrowsAsync<BusinessException>(() => Khata(dbB).UndoAsync(page.Id));
    }

    [Fact]
    public void Image_cleaning_gives_black_ink_on_white()
    {
        var gray = new byte[40 * 40];
        Array.Fill(gray, (byte)200);
        for (var i = 0; i < 40; i++) gray[20 * 40 + i] = 30;
        var ink = ImagePrep.Binarise(gray, 40, 40);
        Assert.True(ink[20 * 40 + 20]);
        Assert.False(ink[5 * 40 + 5]);
    }
}
