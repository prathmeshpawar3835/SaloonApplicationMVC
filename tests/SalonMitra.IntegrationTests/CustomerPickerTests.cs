using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SalonMitra.Domain.Entities;
using SalonMitra.Infrastructure.Services;

namespace SalonMitra.IntegrationTests;

/// <summary>The find-or-add customer box used on billing, appointments, the waiting list, consent forms and gift cards.</summary>
[Collection("app")]
public class CustomerPickerTests(AppFixture app)
{
    private async Task<int> TenantAsync(string slug)
    {
        await using var platform = app.Db(new FakeTenant(null));
        return (await platform.Tenants.SingleAsync(t => t.Slug == slug)).Id;
    }

    [Fact]
    public async Task The_owner_finds_customers_by_name_or_part_of_a_mobile_and_only_in_their_own_salon()
    {
        var glow = await TenantAsync("glow-studio");
        await using (var db = app.Db(new FakeTenant(glow)))
        {
            if (!await db.Customers.AnyAsync(c => c.Mobile == "9111100001")) db.Customers.Add(new Customer { FullName = "Picker Findable", Mobile = "9111100001" });
            await db.SaveChangesAsync();
        }
        var owner = await app.SignInAsync("owner@glow.test", "Owner");
        var byName = JsonDocument.Parse(await owner.GetStringAsync("/CustomerSearch/Find?q=Findable")).RootElement;
        Assert.Contains(byName.EnumerateArray(), c => c.GetProperty("mobile").GetString() == "9111100001");
        var byMobile = JsonDocument.Parse(await owner.GetStringAsync("/CustomerSearch/Find?q=1110000")).RootElement;
        Assert.Contains(byMobile.EnumerateArray(), c => c.GetProperty("name").GetString() == "Picker Findable");
        Assert.Equal(0, JsonDocument.Parse(await owner.GetStringAsync("/CustomerSearch/Find?q=x")).RootElement.GetArrayLength());

        var other = await app.SignInAsync("owner@urban.test", "Owner");
        Assert.Equal(0, JsonDocument.Parse(await other.GetStringAsync("/CustomerSearch/Find?q=Findable")).RootElement.GetArrayLength());
    }

    [Fact]
    public async Task Staff_without_a_customer_related_permission_cannot_search_and_the_admin_cannot_either()
    {
        var staff = await app.SignInAsync("staff@urban-cuts.test", "Employee");
        Assert.NotEqual(HttpStatusCode.OK, (await staff.GetAsync("/CustomerSearch/Find?q=Neha")).StatusCode);
        var admin = await app.SignInAsync("admin@test.local", "SuperAdmin");
        Assert.NotEqual(HttpStatusCode.OK, (await admin.GetAsync("/CustomerSearch/Find?q=Neha")).StatusCode);
    }

    [Fact]
    public async Task Resolve_uses_the_picked_customer_creates_a_new_one_or_asks_for_something()
    {
        var glow = await TenantAsync("glow-studio");
        await using var db = app.Db(new FakeTenant(glow));
        var customers = new CustomerService(db, new SubscriptionService(db, app.Clock));
        var existing = await db.Customers.OrderBy(c => c.Id).FirstAsync();
        Assert.Equal(existing.Id, await customers.ResolveAsync(existing.Id, "Ignored", "9000000099"));
        await Assert.ThrowsAsync<BusinessException>(() => customers.ResolveAsync(null, null, "  "));
        await Assert.ThrowsAsync<BusinessException>(() => customers.ResolveAsync(999999, null, null));
        var mobile = "9" + Random.Shared.NextInt64(100000000, 999999999);
        var made = await customers.ResolveAsync(null, "Typed At Desk", mobile);
        Assert.Equal(made, await customers.ResolveAsync(null, "Typed Again", mobile));
        Assert.Equal("Typed At Desk", (await db.Customers.SingleAsync(c => c.Id == made)).FullName);
    }
}
