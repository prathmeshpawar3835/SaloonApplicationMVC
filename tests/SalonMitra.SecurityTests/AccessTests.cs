using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SalonMitra.Domain.Entities;
using SalonMitra.Domain.Enums;
using SalonMitra.Infrastructure.Services;
using SalonMitra.IntegrationTests;

namespace SalonMitra.SecurityTests;

[CollectionDefinition("security")]
public class SecurityCollection : ICollectionFixture<AppFixture>;

[Collection("security")]
public class AccessTests(AppFixture app)
{
    private async Task<(int TenantId, int BranchId, string Email)> NewSalonAsync(string plan = "GROWTH")
    {
        var slug = "s-" + Guid.NewGuid().ToString("N")[..10];
        var email = $"owner@{slug}.test";
        using var scope = app.Services.CreateScope();
        await using var platform = app.Db(new FakeTenant(null));
        var planId = (await platform.Plans.SingleAsync(p => p.Code == plan)).Id;
        await scope.ServiceProvider.GetRequiredService<OnboardingService>()
            .RegisterAsync(new NewSalon(slug, slug, "Owner", email, app.Password, "Main", planId, false));
        var tenantId = (await platform.Tenants.SingleAsync(t => t.Slug == slug)).Id;
        await using var db = app.Db(new FakeTenant(tenantId));
        return (tenantId, (await db.Branches.SingleAsync()).Id, email);
    }

    private static async Task<HttpStatusCode> PostAsync(HttpClient client, string tokenPage, string url, params (string, string)[] fields)
    {
        var token = await AppFixture.TokenAsync(client, tokenPage);
        return (await client.PostAsync(url, AppFixture.Form([("__RequestVerificationToken", token), .. fields]))).StatusCode;
    }

    [Fact]
    public async Task Another_salon_cannot_open_records_by_guessing_their_ids()
    {
        var victim = await NewSalonAsync();
        var other = await NewSalonAsync();
        await using var db = app.Db(new FakeTenant(victim.TenantId));
        var customer = new Customer { FullName = "Private Person", Mobile = "9555500001" };
        var service = new SalonService { Name = "Cut", Price = 100, DurationMinutes = 30, GstPercent = 0 };
        var staff = new Employee { BranchId = victim.BranchId, FullName = "Hidden Staff", Designation = "Stylist" };
        var supplier = new Supplier { Name = "Secret Supplies" };
        var product = new Product { Name = "Gel", Sku = "GEL" };
        db.AddRange(customer, service, staff, supplier, product);
        await db.SaveChangesAsync();
        var invoice = await new BillingService(db, app.Clock).CreateAsync(new BillRequest(Guid.NewGuid(), victim.BranchId, customer.Id, null,
            [new BillItem(ItemKind.Service, service.Id, 1, staff.Id, 0)], 0, [new BillPayment(PaymentMode.Cash, 100, null)]));
        var purchase = await new PurchaseService(db, app.Clock).OrderAsync(victim.BranchId, supplier.Id, "B1", 0, [new PurchaseItem(product.Id, 1, 10, 0, null, null)]);
        var ticket = new SupportTicket { Subject = "Private", Category = "General" };
        db.Tickets.Add(ticket);
        await db.SaveChangesAsync();

        var intruder = await app.SignInAsync(other.Email, "Owner");
        foreach (var url in new[]
        {
            $"/Billing/Invoice/{invoice.Id}", $"/Billing/Pdf/{invoice.Id}", $"/Customers/History/{customer.Id}", $"/Owner/Team/Profile/{staff.Id}",
            $"/Owner/Purchases/Details/{purchase.Id}", $"/Owner/Catalogue/Pricing/{service.Id}", $"/Owner/Stock/Materials/{service.Id}", $"/Support/Details/{ticket.Id}"
        })
        {
            var response = await intruder.GetAsync(url);
            Assert.True(response.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Redirect, $"{url} answered {response.StatusCode}");
        }

        await PostAsync(intruder, "/Account/Password", "/Customers/Merge", ("keepId", customer.Id.ToString()), ("removeId", (customer.Id + 1000).ToString()));
        Assert.Equal(HttpStatusCode.NotFound, await PostAsync(intruder, "/Account/Password", "/Owner/Catalogue/Pricing", ("id", service.Id.ToString()), ("branchId", victim.BranchId.ToString()), ("price", "1"), ("available", "true")));
        Assert.Empty(await db.ServiceBranches.ToListAsync());
    }

    [Fact]
    public async Task Staff_cannot_use_owner_actions_or_screens()
    {
        var salon = await NewSalonAsync();
        var owner = await app.SignInAsync(salon.Email, "Owner");
        var email = $"desk-{Guid.NewGuid():N}@salon.test";
        Assert.Equal(HttpStatusCode.Redirect, await PostAsync(owner, "/Owner/Staff", "/Owner/Staff/Create", ("FullName", "Desk"), ("Email", email),
            ("Password", app.Password), ("Designation", "Reception"), ("BranchId", salon.BranchId.ToString()), ("Role", "Receptionist")));
        var staff = await app.SignInAsync(email, "Employee");

        foreach (var url in new[] { "/Owner/Settings", "/Owner/Settings/Export", "/Owner/Team", "/Owner/Subscription", "/Customers/Export", "/Customers/Duplicates", "/SuperAdmin/Dashboard", "/SuperAdmin/System", "/jobs" })
        {
            var response = await staff.GetAsync(url);
            Assert.True(response.StatusCode != HttpStatusCode.OK, $"{url} opened for staff");
        }
        await PostAsync(staff, "/Account/Password", "/Owner/Team/AddSlab", ("minRevenue", "1"), ("percent", "100"));
        await using var db = app.Db(new FakeTenant(salon.TenantId));
        Assert.Empty(await db.CommissionSlabs.ToListAsync());
    }

    [Fact]
    public async Task Branch_report_permissions_cannot_expose_other_branches_or_salon_wide_reports()
    {
        var salon = await NewSalonAsync();
        await using var db = app.Db(new FakeTenant(salon.TenantId));
        var privateBranch = new Branch { Name = "Separate branch" };
        db.Branches.Add(privateBranch);
        await db.SaveChangesAsync();
        using var owner = await app.SignInAsync(salon.Email, "Owner");
        var email = $"reports-{Guid.NewGuid():N}@salon.test";
        Assert.Equal(HttpStatusCode.Redirect, await PostAsync(owner, "/Owner/Staff", "/Owner/Staff/Create", ("FullName", "Report staff"), ("Email", email),
            ("Password", app.Password), ("Designation", "Reception"), ("BranchId", salon.BranchId.ToString()),
            ("Permissions", SalonMitra.Infrastructure.Identity.Permissions.Reports)));
        using var staff = await app.SignInAsync(email, "Employee");
        var allowed = await staff.GetStringAsync("/Owner/Reports?key=branchcompare");
        Assert.DoesNotContain(privateBranch.Name, allowed);
        Assert.NotEqual(HttpStatusCode.OK, (await staff.GetAsync($"/Owner/Reports?key=sales-day&branchId={privateBranch.Id}&format=xlsx")).StatusCode);
        Assert.NotEqual(HttpStatusCode.OK, (await staff.GetAsync("/Owner/Reports?key=giftcards&format=xlsx")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await owner.GetAsync("/Owner/Reports?key=giftcards&format=xlsx")).StatusCode);
    }

    [Fact]
    public async Task The_plan_limit_cannot_be_bypassed_by_posting_directly()
    {
        var salon = await NewSalonAsync("STARTER");
        var owner = await app.SignInAsync(salon.Email, "Owner");

        await PostAsync(owner, "/Owner/Branches", "/Owner/Branches/Save", ("Name", "Second"), ("OpensAt", "09:00"), ("ClosesAt", "18:00"), ("IsActive", "true"));

        await using var db = app.Db(new FakeTenant(salon.TenantId));
        Assert.Equal(1, await db.Branches.CountAsync());
    }

    [Fact]
    public async Task Typed_markup_is_shown_as_text_and_bad_values_are_refused()
    {
        var salon = await NewSalonAsync();
        var owner = await app.SignInAsync(salon.Email, "Owner");
        await PostAsync(owner, "/Customers", "/Customers/Save", ("FullName", "<script>alert(1)</script>"), ("Mobile", "9666600001"));
        await PostAsync(owner, "/Owner/Services", "/Owner/Services/Save", ("Name", "Bad"), ("Category", "Hair"), ("DurationMinutes", "30"), ("Price", "-5"), ("GstPercent", "0"));

        var page = await owner.GetAsync("/Customers?q=" + Uri.EscapeDataString("<script>"));
        var html = await page.Content.ReadAsStringAsync();
        Assert.DoesNotContain("<script>alert", html);
        Assert.Contains("&lt;script&gt;alert", html);
        Assert.Equal(HttpStatusCode.OK, (await owner.GetAsync("/Customers?q=" + Uri.EscapeDataString("'; DROP TABLE Customers;--"))).StatusCode);
        Assert.Contains("script-src 'self'", page.Headers.GetValues("Content-Security-Policy").Single());
        Assert.Equal("DENY", page.Headers.GetValues("X-Frame-Options").Single());
        await using var db = app.Db(new FakeTenant(salon.TenantId));
        Assert.Empty(await db.Services.ToListAsync());
    }

    [Fact]
    public async Task Posts_without_a_token_are_rejected_and_repeated_wrong_passwords_lock_the_account()
    {
        var salon = await NewSalonAsync();
        var owner = await app.SignInAsync(salon.Email, "Owner");
        var forged = await owner.PostAsync("/Owner/Branches/Save", AppFixture.Form(("Name", "Forged")));
        Assert.Equal(HttpStatusCode.BadRequest, forged.StatusCode);

        var guesser = app.Browser();
        var token = await AppFixture.TokenAsync(guesser, "/Account/Login?portal=Owner");
        for (var i = 0; i < 5; i++)
            await guesser.PostAsync("/Account/Login", AppFixture.Form(("__RequestVerificationToken", token), ("Email", salon.Email), ("Password", "wrong-password"), ("Portal", "Owner")));
        var locked = await guesser.PostAsync("/Account/Login", AppFixture.Form(("__RequestVerificationToken", token), ("Email", salon.Email), ("Password", app.Password), ("Portal", "Owner")));

        Assert.Equal(HttpStatusCode.OK, locked.StatusCode); // still on the sign-in page
        await using var db = app.Db(new FakeTenant(null));
        Assert.True(await db.Logins.AnyAsync(l => l.Email == salon.Email && l.Outcome == "Locked out"));
    }
}
