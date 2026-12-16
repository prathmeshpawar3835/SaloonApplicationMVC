using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace SalonMitra.UITests;

/// <summary>The working day of one new salon, driven through the browser from sign-up to refund.</summary>
[Collection("ui")]
public class FlowTests(UiFixture app)
{
    private const string Barcode = "8901111111111";

    private static async Task SubmitAsync(IPage page, string formSelector, string button = "button:not([type=button])")
    {
        await page.Locator($"{formSelector} {button}").Last.ClickAsync();
        await page.WaitForLoadStateAsync();
    }

    private static async Task ConfirmAsync(IPage page)
    {
        await page.Locator("dialog.confirm button", new() { HasTextString = "Yes" }).ClickAsync();
        await page.WaitForLoadStateAsync();
    }

    /// <summary>Fails with the message the screen showed, which says far more than a missing element would.</summary>
    private static async Task NoErrorAsync(IPage page, string step)
    {
        var errors = await page.Locator(".alert-danger, .validation-summary-errors, #posError:not(:empty)").AllInnerTextsAsync();
        Assert.True(errors.Count == 0, $"{step}: {string.Join(" ", errors)}");
    }

    private static Task<string> BodyAsync(IPage page) => page.Locator("main").InnerTextAsync();

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_new_salon_can_run_a_full_day(bool phone)
    {
        var tag = (phone ? "p" : "d") + Guid.NewGuid().ToString("N")[..6];
        var ownerEmail = $"owner@{tag}.test";
        var staffEmail = $"staff@{tag}.test";
        var tomorrow = DateTime.Today.AddDays(1).ToString("yyyy-MM-dd");
        var scripts = new List<string>();

        await using var adminContext = await app.ContextAsync(phone);
        var admin = await app.SignInAsync(adminContext, UiFixture.AdminEmail, "SuperAdmin");

        // 1. A custom plan.
        await admin.GotoAsync("/SuperAdmin/Plans/Edit");
        await admin.FillAsync("input[name=Name]", "Plan " + tag);
        await admin.FillAsync("input[name=Code]", tag.ToUpperInvariant());
        await admin.FillAsync("input[name=Price]", "799");
        await admin.FillAsync("input[name=ValidityDays]", "30");
        foreach (var feature in await admin.Locator("input[name=Features]").AllAsync()) await feature.CheckAsync();
        await SubmitAsync(admin, "form.panel");
        await NoErrorAsync(admin, "plan");

        // 2. The salon and its owner.
        await admin.GotoAsync("/SuperAdmin/Salons/Create");
        await admin.FillAsync("input[name=Name]", "Salon " + tag);
        await admin.FillAsync("input[name=Slug]", tag);
        await admin.FillAsync("input[name=OwnerName]", "Owner " + tag);
        await admin.FillAsync("input[name=OwnerEmail]", ownerEmail);
        await admin.FillAsync("input[name=OwnerPassword]", app.Password);
        await admin.FillAsync("input[name=BranchName]", "Main");
        var plan = await admin.Locator("select[name=PlanId] option", new() { HasTextString = "Plan " + tag }).GetAttributeAsync("value");
        await admin.SelectOptionAsync("select[name=PlanId]", plan!);
        await SubmitAsync(admin, "form.panel");
        await NoErrorAsync(admin, "salon");

        await using var ownerContext = await app.ContextAsync(phone);
        var owner = await app.SignInAsync(ownerContext, ownerEmail, "Owner");
        owner.PageError += (_, e) => scripts.Add(e);

        // 3 and 16. Branding, which must still be there afterwards.
        await owner.GotoAsync("/Owner/Theme");
        await owner.FillAsync("input[name=BrandName]", "Brand " + tag);
        await SubmitAsync(owner, "#themeForm");
        await owner.GotoAsync("/Owner/Theme");
        Assert.Equal("Brand " + tag, await owner.InputValueAsync("input[name=BrandName]"));

        // 4 and 5. Staff with a role, a service and a product with stock.
        await owner.GotoAsync("/Owner/Staff");
        var staffForm = "form[action$='/Staff/Create']";
        await owner.FillAsync($"{staffForm} input[name=FullName]", "Riya " + tag);
        await owner.FillAsync($"{staffForm} input[name=Email]", staffEmail);
        await owner.FillAsync($"{staffForm} input[name=Password]", app.Password);
        await owner.FillAsync($"{staffForm} input[name=Designation]", "Stylist");
        await owner.FillAsync($"{staffForm} input[name=CommissionPercent]", "10");
        await owner.SelectOptionAsync($"{staffForm} select[name=Role]", "Hair Stylist");
        await SubmitAsync(owner, staffForm);
        await NoErrorAsync(owner, "staff");

        await owner.GotoAsync("/Owner/Services");
        var serviceForm = "form:has(input[name=Id][value='0'])";
        await owner.FillAsync($"{serviceForm} input[name=Name]", "Haircut");
        await owner.FillAsync($"{serviceForm} input[name=Category]", "Hair");
        await owner.FillAsync($"{serviceForm} input[name=DurationMinutes]", "30");
        await owner.FillAsync($"{serviceForm} input[name=Price]", "500");
        await owner.FillAsync($"{serviceForm} input[name=GstPercent]", "18");
        await SubmitAsync(owner, serviceForm);
        await NoErrorAsync(owner, "service");

        await owner.GotoAsync("/Owner/Products");
        await owner.FillAsync($"{serviceForm} input[name=Name]", "Serum");
        await owner.FillAsync($"{serviceForm} input[name=Sku]", "SER-1");
        await owner.FillAsync($"{serviceForm} input[name=Barcode]", Barcode);
        await owner.FillAsync($"{serviceForm} input[name=SellingPrice]", "300");
        await owner.FillAsync($"{serviceForm} input[name=OpeningStock]", "10");
        await SubmitAsync(owner, serviceForm);
        await NoErrorAsync(owner, "product");

        // 6. The stylist checks in.
        await using var staffContext = await app.ContextAsync(phone);
        var staff = await app.SignInAsync(staffContext, staffEmail, "Employee");
        await SubmitAsync(staff, "form[action$='/CheckIn']");
        Assert.Contains("Check out", await BodyAsync(staff));

        // 7. A customer books online.
        await using var customerContext = await app.ContextAsync(phone);
        var customer = await customerContext.NewPageAsync();
        await customer.GotoAsync($"/book/{tag}");
        await customer.CheckAsync("input[name=serviceIds]");
        await customer.FillAsync("input[name=date]", tomorrow);
        await customer.ClickAsync("text=Show free times");
        await customer.ClickAsync("text=Sign in to book");
        var register = "form[action*='/register' i]";
        await customer.FillAsync($"{register} input[name=name]", "Meera " + tag);
        await customer.FillAsync($"{register} input[name=mobile]", "9" + Random.Shared.Next(100000000, 999999999));
        await customer.FillAsync($"{register} input[name=password]", app.Password);
        await SubmitAsync(customer, register);
        await customer.Locator(".slots label").First.ClickAsync();
        await customer.ClickAsync("text=Confirm booking");
        await customer.WaitForLoadStateAsync();
        await NoErrorAsync(customer, "booking");

        // 8. The salon confirms; the stylist starts and finishes.
        await owner.GotoAsync($"/Appointments?date={tomorrow}");
        if (await owner.Locator("button[name=status][value=Confirmed]").CountAsync() > 0)
        {
            await owner.ClickAsync("button[name=status][value=Confirmed]");
            await owner.WaitForLoadStateAsync();
        }
        foreach (var next in new[] { "InProgress", "Completed" })
        {
            await staff.GotoAsync("/Employee/Dashboard");
            await staff.ClickAsync($"button[name=status][value={next}]");
            await staff.WaitForLoadStateAsync();
            await NoErrorAsync(staff, next);
        }

        // 9 and 10. The visit is billed, with a product added by its barcode, and paid in cash.
        await owner.GotoAsync($"/Appointments?date={tomorrow}");
        await owner.Locator("main a[href*='appointmentId=']").First.ClickAsync();
        await owner.WaitForURLAsync(new Regex("appointmentId="));
        await owner.FillAsync("#barcode", Barcode);
        await owner.PressAsync("#barcode", "Enter");
        await owner.Locator("#totals .grand").First.WaitForAsync();
        await Assertions.Expect(owner.Locator("#lines [data-line]")).ToHaveCountAsync(2);
        await Assertions.Expect(owner.Locator("#totals")).ToContainTextAsync("Total");
        await owner.Locator("[data-full]").First.ClickAsync();
        await SubmitAsync(owner, "#pos", "button:text-is('Save bill')");
        await NoErrorAsync(owner, "bill");
        await owner.WaitForURLAsync(new Regex("/Billing/Invoice/"));
        var invoice = owner.Url;

        // 11 to 14. Stock, commission and reports all show the sale.
        await owner.GotoAsync("/Owner/Products");
        Assert.Matches(new Regex(@"\b9\b"), await BodyAsync(owner));
        await staff.GotoAsync("/Employee/Dashboard");
        Assert.DoesNotMatch(new Regex(@"commission this month\s*₹0\.00", RegexOptions.IgnoreCase), await BodyAsync(staff));
        await owner.GotoAsync("/Owner/Reports?key=sales-day");
        Assert.Contains(DateTime.Today.Year.ToString(), await BodyAsync(owner));

        // 15. Payroll for the month.
        await owner.GotoAsync("/Owner/Payroll");
        await SubmitAsync(owner, "form[action$='/Payroll/Generate']");
        await NoErrorAsync(owner, "payroll");
        Assert.Contains("Riya " + tag, await BodyAsync(owner));

        // 20. A refund puts the stock back.
        await owner.GotoAsync(invoice);
        await SubmitAsync(owner, "form[action*='/Refund']");
        await ConfirmAsync(owner);
        await NoErrorAsync(owner, "refund");
        await owner.GotoAsync("/Owner/Products");
        Assert.Matches(new Regex(@"\b10\b"), await BodyAsync(owner));

        // Navigation: a phone uses the bottom bar and the drawer, a desktop the sidebar.
        await owner.GotoAsync("/Owner/Dashboard");
        if (phone)
        {
            await Assertions.Expect(owner.Locator(".bottom-nav")).ToBeVisibleAsync();
            await owner.ClickAsync(".bottom-nav button");
        }
        await owner.Locator("#sidebar a", new() { HasTextString = "Customers" }).First.ClickAsync();
        await owner.WaitForURLAsync(new Regex("/Customers"));

        // An error state: a page that is not there.
        var missing = await owner.GotoAsync("/Billing/Invoice/999999");
        Assert.Equal(404, missing!.Status);
        Assert.Empty(scripts);
    }
}
