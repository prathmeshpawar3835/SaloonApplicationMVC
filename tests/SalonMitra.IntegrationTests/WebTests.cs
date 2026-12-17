using System.Net;
using Microsoft.EntityFrameworkCore;
using SalonMitra.Domain.Entities;
using SalonMitra.Domain.Enums;
using SkiaSharp;

namespace SalonMitra.IntegrationTests;

[Collection("app")]
public class WebTests(AppFixture app)
{
    private static async Task AssertPagesAsync(HttpClient client, params string[] urls)
    {
        foreach (var url in urls)
        {
            var response = await client.GetAsync(url);
            Assert.True(response.StatusCode == HttpStatusCode.OK, $"{url} returned {(int)response.StatusCode}: {response.Headers.Location}");
        }
    }

    [Fact]
    public async Task Anonymous_visitors_must_sign_in_and_health_is_open()
    {
        var client = app.Browser();
        Assert.Equal(HttpStatusCode.Redirect, (await client.GetAsync("/Owner/Dashboard")).StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, (await client.GetAsync("/Customers")).StatusCode);
        await AssertPagesAsync(client, "/health", "/health/live", "/Account/Login", "/Security/Forgot", "/book/glow-studio", "/book/glow-studio/login");
    }

    [Fact]
    public async Task Health_probe_preserves_the_request_correlation_id()
    {
        using var client = app.Browser();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/health/live");
        request.Headers.Add("X-Correlation-ID", "probe-request");
        using var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("probe-request", Assert.Single(response.Headers.GetValues("X-Correlation-ID")));
        Assert.Equal("Healthy", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Public_stylist_profiles_are_owner_published_and_keep_staff_details_private()
    {
        await using var platform = app.Db(new FakeTenant(null));
        var tenant = await platform.Tenants.SingleAsync(t => t.Slug == "glow-studio");
        await using var db = app.Db(new FakeTenant(tenant.Id));
        var employee = await db.Employees.Where(e => e.IsActive).OrderBy(e => e.Id).FirstAsync();
        using var anonymous = app.Browser();
        using var customer = app.Browser();
        using var owner = await app.SignInAsync("owner@glow.test", "Owner");
        var profile = $"/book/{tenant.Slug}/stylists/{employee.Id}";
        var favourites = $"/book/{tenant.Slug}/stylists/favourites";
        var ownerProfile = $"/Owner/Team/Profile/{employee.Id}";
        var uploadToken = await AppFixture.TokenAsync(owner, ownerProfile);
        using var bitmap = new SKBitmap(32, 32);
        bitmap.Erase(SKColors.Purple);
        using var png = bitmap.Encode(SKEncodedImageFormat.Png, 100);
        using var upload = new MultipartFormDataContent();
        upload.Add(new StringContent(uploadToken), "__RequestVerificationToken");
        upload.Add(new StringContent("stylist"), "kind");
        upload.Add(new ByteArrayContent(png.ToArray()), "photo", "stylist.png");
        using var uploaded = await owner.PostAsync($"/Owner/Team/AddStylistImage/{employee.Id}", upload);
        Assert.Equal(HttpStatusCode.Redirect, uploaded.StatusCode);
        var imageId = await db.ItemImages.Where(i => i.Kind == "stylist" && i.ItemId == employee.Id).Select(i => i.Id).SingleAsync();
        var portrait = $"/media/{imageId}";
        async Task Publish(bool publish)
        {
            var token = await AppFixture.TokenAsync(owner, ownerProfile);
            using var response = await owner.PostAsync($"/Owner/Team/SaveStylist/{employee.Id}", AppFixture.Form(
                ("__RequestVerificationToken", token), ("Publish", publish.ToString()), ("DisplayName", "Public Styling Name"),
                ("Specializations", "Curly hair"), ("ExperienceYears", "5")));
            Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
            Assert.Contains("/Owner/Team/Profile", response.Headers.Location?.ToString() ?? "");
        }

        Assert.Equal(HttpStatusCode.NotFound, (await anonymous.GetAsync(profile)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await anonymous.GetAsync(portrait)).StatusCode);
        try
        {
            await Publish(true);
            var html = await anonymous.GetStringAsync(profile);
            Assert.Contains("Public Styling Name", html);
            Assert.Contains("Curly hair", html);
            Assert.Contains("Book this stylist", html);
            Assert.DoesNotContain("Emergency contact", html);
            Assert.DoesNotContain("Salary", html);
            using var publicImage = await anonymous.GetAsync(portrait);
            Assert.Equal(HttpStatusCode.OK, publicImage.StatusCode);
            Assert.True(publicImage.Headers.CacheControl?.NoStore);

            var registrationToken = await AppFixture.TokenAsync(customer, $"/book/{tenant.Slug}/login");
            using var registered = await customer.PostAsync($"/book/{tenant.Slug}/register", AppFixture.Form(
                ("__RequestVerificationToken", registrationToken), ("name", "Stylist Customer"), ("mobile", "9000044181"), ("password", app.Password)));
            Assert.Equal(HttpStatusCode.Redirect, registered.StatusCode);
            var saveToken = await AppFixture.TokenAsync(customer, profile);
            for (var attempt = 0; attempt < 2; attempt++)
            {
                using var saved = await customer.PostAsync(profile + "/favourite", AppFixture.Form(("__RequestVerificationToken", saveToken), ("save", "true")));
                Assert.Equal(favourites, saved.Headers.Location?.OriginalString);
            }
            Assert.Equal(1, await db.SavedStylists.CountAsync(row => row.EmployeeId == employee.Id));
            Assert.Contains("Public Styling Name", await customer.GetStringAsync(favourites));
            Assert.Equal(HttpStatusCode.Redirect, (await anonymous.GetAsync(favourites)).StatusCode);
        }
        finally
        {
            await Publish(false);
        }
        Assert.Equal(HttpStatusCode.NotFound, (await anonymous.GetAsync(profile)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await anonymous.GetAsync(portrait)).StatusCode);
        Assert.Contains("Stylist unavailable", await customer.GetStringAsync(favourites));
        var removeToken = await AppFixture.TokenAsync(customer, favourites);
        using var removed = await customer.PostAsync(profile + "/favourite", AppFixture.Form(("__RequestVerificationToken", removeToken), ("save", "false")));
        Assert.Equal(favourites, removed.Headers.Location?.OriginalString);
        Assert.False(await db.SavedStylists.AnyAsync(row => row.EmployeeId == employee.Id));
    }

    [Fact]
    public async Task Directory_comparison_only_shows_salons_with_public_booking_and_directory_visibility()
    {
        const string first = "compare-listed-first";
        const string second = "compare-listed-second";
        const string hidden = "compare-hidden";
        await using var db = app.Db(new FakeTenant(null));
        db.Tenants.AddRange(
            new Tenant { Name = "Comparison First", Slug = first, Code = "CMPFIRST", ListInDirectory = true, OnlineBookingEnabled = true },
            new Tenant { Name = "Comparison Second", Slug = second, Code = "CMPSECOND", ListInDirectory = true, OnlineBookingEnabled = true },
            new Tenant { Name = "Comparison Hidden", Slug = hidden, Code = "CMPHIDDEN", ListInDirectory = false, OnlineBookingEnabled = true });
        await db.SaveChangesAsync();

        using var client = app.Browser();
        var url = $"/discover/compare?salon={first}&salon=";
        var comparison = await client.GetStringAsync(url + second);
        Assert.Contains("Comparison First", comparison);
        Assert.Contains("Comparison Second", comparison);
        using var unavailable = await client.GetAsync(url + hidden);
        Assert.Equal(HttpStatusCode.Redirect, unavailable.StatusCode);
        Assert.DoesNotContain("Comparison Hidden", await unavailable.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Nearby_directory_price_filter_only_matches_prices_inside_the_radius()
    {
        const string slug = "compare-radius-salon";
        await using var db = app.Db(new FakeTenant(null));
        var tenant = new Tenant { Name = "Radius Salon", Slug = slug, Code = "CMPRADIUS", ListInDirectory = true, OnlineBookingEnabled = true };
        db.Tenants.Add(tenant);
        await db.SaveChangesAsync();
        var local = new Branch { TenantId = tenant.Id, Name = "Local", Latitude = 19, Longitude = 73 };
        var distant = new Branch { TenantId = tenant.Id, Name = "Distant", Latitude = 22, Longitude = 73 };
        var service = new SalonService { TenantId = tenant.Id, Name = "Haircut", Category = "Hair", Price = 500, DurationMinutes = 30 };
        db.AddRange(local, distant, service);
        await db.SaveChangesAsync();
        db.ServiceBranches.Add(new ServiceBranch { TenantId = tenant.Id, BranchId = distant.Id, ServiceId = service.Id, Price = 100 });
        await db.SaveChangesAsync();

        using var client = app.Browser();
        var token = await AppFixture.TokenAsync(client, "/discover");
        async Task<string> Nearby(string maximum)
        {
            using var response = await client.PostAsync("/discover/nearby", AppFixture.Form(
                ("__RequestVerificationToken", token), ("latitude", "19"), ("longitude", "73"), ("radius", "5"), ("maxPrice", maximum)));
            response.EnsureSuccessStatusCode();
            return await response.Content.ReadAsStringAsync();
        }
        Assert.DoesNotContain($"/book/{slug}", await Nearby("150"));
        Assert.Contains($"/book/{slug}", await Nearby("500"));
    }

    [Fact]
    public async Task Not_found_responses_preserve_the_requested_browser_or_machine_format()
    {
        using var client = app.Browser();
        using var browserRequest = new HttpRequestMessage(HttpMethod.Get, "/discover/nonexistent-page");
        browserRequest.Headers.Accept.ParseAdd("text/html");
        using var browserResponse = await client.SendAsync(browserRequest);
        Assert.Equal(HttpStatusCode.NotFound, browserResponse.StatusCode);
        Assert.Equal("text/html", browserResponse.Content.Headers.ContentType?.MediaType);

        using var machineRequest = new HttpRequestMessage(HttpMethod.Get, "/discover/nonexistent-page");
        machineRequest.Headers.Accept.ParseAdd("application/json");
        using var machineResponse = await client.SendAsync(machineRequest);
        Assert.Equal(HttpStatusCode.NotFound, machineResponse.StatusCode);
        Assert.NotEqual("text/html", machineResponse.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Forms_without_the_antiforgery_token_are_rejected()
    {
        var response = await app.Browser().PostAsync("/Account/Login", AppFixture.Form(("Email", "a@b.test"), ("Password", "x")));
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Every_screen_opens_for_its_own_role_only()
    {
        var admin = await app.SignInAsync(AppFixture.AdminEmail, "SuperAdmin");
        await AssertPagesAsync(admin, "/SuperAdmin/Dashboard", "/SuperAdmin/Salons", "/SuperAdmin/Salons/Create", "/SuperAdmin/Plans", "/SuperAdmin/Plans/Edit", "/SuperAdmin/Platform", "/SuperAdmin/Revenue", "/SuperAdmin/Config", "/SuperAdmin/PlatformReports", "/SuperAdmin/PlatformReports?key=growth", "/SuperAdmin/PlatformReports?key=expiry", "/SuperAdmin/SupportAccess?id=1", "/Support");
        Assert.Contains("Denied", (await admin.GetAsync("/Owner/Dashboard")).Headers.Location!.ToString());

        var owner = await app.SignInAsync("owner@glow.test", "Owner");
        await AssertPagesAsync(owner, "/Owner/Dashboard", "/Owner/Branches", "/Owner/Services", "/Owner/Products", "/Owner/Staff",
            "/Owner/Theme", "/Owner/Suppliers", "/Owner/Purchases", "/Owner/Stock", "/Owner/Leave", "/Owner/Payroll", "/Owner/Offers", "/Owner/Accounts", "/Owner/Reports", "/Owner/Reports?key=profit", "/Owner/Marketing", "/Owner/Settings", "/Owner/Settings/Audit", "/Owner/Settings/Export", "/Owner/Attendance", "/Owner/Attendance/Month", "/Owner/Attendance/Shifts", "/Owner/Team", "/Owner/Reports?key=attendance", "/Owner/Catalogue", "/Owner/Catalogue/Labels", "/Owner/Stock/Count", "/Customers/Duplicates", "/Customers/Export", "/Owner/Marketing", "/Owner/Offers", "/Owner/Reports?key=redemptions", "/Owner/Reports?key=loyalty-history", "/Owner/Reports?key=referrals", "/Owner/Reports?key=staff-consumption", "/Owner/Reports?key=material-cost", "/Owner/Reports?key=supplier-ledger", "/Owner/Reports?key=consumption", "/Owner/Reports?key=leave", "/Owner/Reports?key=reviews", "/Owner/Reports?key=gst", "/Owner/Reports?key=refunds", "/Owner/Subscription", "/Owner/Setup", "/Notifications", "/Support", "/Security/TwoFactor", "/Appointments?view=week", "/Appointments?view=month", "/Appointments", "/Billing", "/Billing/History", "/Customers", "/Account/Password");
        Assert.Contains("Denied", (await owner.GetAsync("/SuperAdmin/Salons")).Headers.Location!.ToString());

        var staff = await app.SignInAsync("staff@glow-studio.test", "Employee");
        await AssertPagesAsync(staff, "/Employee/Dashboard");
        foreach (var url in new[] { "/Owner/Dashboard", "/Billing", "/Customers", "/Appointments" })
            Assert.Contains("Denied", (await staff.GetAsync(url)).Headers.Location!.ToString());
    }

    [Fact]
    public async Task Expired_salon_is_read_only_and_suspended_salon_is_locked_out()
    {
        // Runs on its own salon so it cannot disturb the other tests.
        await using var platform = app.Db(new FakeTenant(null));
        var admin = await app.SignInAsync(AppFixture.AdminEmail, "SuperAdmin");
        var planId = (await platform.Plans.SingleAsync(p => p.Code == "STARTER")).Id.ToString();
        var token = await AppFixture.TokenAsync(admin, "/SuperAdmin/Salons/Create");
        var created = await admin.PostAsync("/SuperAdmin/Salons/Create", AppFixture.Form(("__RequestVerificationToken", token),
            ("Name", "Expiry Salon"), ("Slug", "expiry-salon"), ("OwnerName", "Owner"), ("OwnerEmail", "owner@expiry.test"),
            ("OwnerPassword", app.Password), ("BranchName", "Main"), ("PlanId", planId), ("Trial", "false")));
        Assert.Equal(HttpStatusCode.Redirect, created.StatusCode);
        var tenant = await platform.Tenants.SingleAsync(t => t.Slug == "expiry-salon");

        var owner = await app.SignInAsync("owner@expiry.test", "Owner");
        // Starter has no inventory module and allows one branch.
        Assert.Contains("NotInPlan", (await owner.GetAsync("/Owner/Products")).Headers.Location!.ToString());
        token = await AppFixture.TokenAsync(owner, "/Owner/Branches");
        var second = AppFixture.Form(("__RequestVerificationToken", token), ("Name", "Second"), ("OpensAt", "09:00"), ("ClosesAt", "20:00"));
        await owner.PostAsync("/Owner/Branches/Save", second);
        await using var db = app.Db(new FakeTenant(tenant.Id));
        Assert.Single(await db.Branches.ToListAsync());

        var subscription = await platform.Subscriptions.SingleAsync(s => s.TenantId == tenant.Id);
        subscription.StartsOn = app.Clock.Today.AddDays(-90);
        subscription.EndsOn = app.Clock.Today.AddDays(-60);
        await platform.SaveChangesAsync();

        await AssertPagesAsync(owner, "/Owner/Dashboard", "/Customers");
        var blocked = await owner.PostAsync("/Customers/Save", AppFixture.Form(("__RequestVerificationToken", token), ("FullName", "New"), ("Mobile", "9999999999")));
        Assert.Contains("Expired", blocked.Headers.Location!.ToString());
        Assert.Empty(await db.Customers.ToListAsync());

        tenant.Status = TenantStatus.Suspended;
        await platform.SaveChangesAsync();
        Assert.Contains("Login", (await owner.GetAsync("/Owner/Dashboard")).Headers.Location!.ToString());
    }
}
