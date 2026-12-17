using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SalonMitra.Application.BusinessLogic;
using SalonMitra.Domain.Entities;
using SalonMitra.Domain.Enums;
using SalonMitra.Infrastructure.Identity;
using SalonMitra.Infrastructure.Services;

namespace SalonMitra.Infrastructure.Data;

public static class DbSeeder
{
    /// <summary>Call from a scope with no signed-in user. Passwords come only from configuration.</summary>
    public static async Task SeedAsync(IServiceProvider services, IConfiguration config, bool isDevelopment)
    {
        var db = services.GetRequiredService<AppDbContext>();
        var roles = services.GetRequiredService<RoleManager<IdentityRole>>();
        var users = services.GetRequiredService<UserManager<AppUser>>();

        foreach (var role in Roles.All)
            if (!await roles.RoleExistsAsync(role)) OnboardingService.Ensure(await roles.CreateAsync(new IdentityRole(role)));

        var platformTheme = await db.Themes.FirstOrDefaultAsync(t => t.TenantId == null);
        if (platformTheme is null) db.Themes.Add(new ThemeSetting());
        // The platform default (never a salon's own saved theme) moves to the lavender look once, and only if nobody changed it from the old gold default.
        else if (platformTheme is { PrimaryColor: "#D4AF77", SidebarColor: "#151820", BackgroundColor: "#F8F6F2", ButtonColor: "#D4AF77" })
            (platformTheme.PrimaryColor, platformTheme.SidebarColor, platformTheme.BackgroundColor, platformTheme.TextColor, platformTheme.SecondaryColor, platformTheme.ButtonColor, platformTheme.ButtonTextColor, platformTheme.FontFamily) = ("#A78BFA", "#2A1A58", "#FAF8F5", "#2B2A33", "#5B3FA8", "#5B3FA8", "#FFFFFF", "Plus Jakarta Sans");

        if (!await db.Plans.AnyAsync())
        {
            var all = string.Join(',', Features.All);
            db.Plans.AddRange(
                new SubscriptionPlan { Name = "Starter", Code = "STARTER", Cycle = BillingCycle.Monthly, Price = 499, TaxPercent = 18, ValidityDays = 30, TrialDays = 14, GraceDays = 5, MaxBranches = 1, MaxStaff = 3, MaxCustomers = 500, DisplayOrder = 1, Features = "Appointments,Billing,Customers,Staff,OnlineBooking,Reports" },
                new SubscriptionPlan { Name = "Growth", Code = "GROWTH", Cycle = BillingCycle.Monthly, Price = 999, TaxPercent = 18, ValidityDays = 30, TrialDays = 14, GraceDays = 7, MaxBranches = 3, MaxStaff = 15, DisplayOrder = 2, IsRecommended = true, Features = all },
                new SubscriptionPlan { Name = "Yearly Unlimited", Code = "UNLIMITED", Cycle = BillingCycle.Yearly, Price = 19999, TaxPercent = 18, ValidityDays = 365, GraceDays = 15, DisplayOrder = 3, Features = all });
        }
        await db.SaveChangesAsync();

        var email = config["Bootstrap:SuperAdminEmail"];
        var password = config["Bootstrap:SuperAdminPassword"];
        if (!string.IsNullOrWhiteSpace(email) && !string.IsNullOrWhiteSpace(password) && (await users.GetUsersInRoleAsync(Roles.SuperAdmin)).Count == 0)
        {
            var admin = new AppUser { UserName = email, Email = email, FullName = "Platform Admin" };
            OnboardingService.Ensure(await users.CreateAsync(admin, password));
            OnboardingService.Ensure(await users.AddToRoleAsync(admin, Roles.SuperAdmin));
        }

        var demoPassword = config["Demo:Password"];
        if (isDevelopment && !string.IsNullOrWhiteSpace(demoPassword) && !await db.Tenants.AnyAsync())
            await SeedDemoAsync(services, db, users, demoPassword);
    }

    private static async Task SeedDemoAsync(IServiceProvider services, AppDbContext db, UserManager<AppUser> users, string password)
    {
        var onboarding = services.GetRequiredService<OnboardingService>();
        var plan = await db.Plans.SingleAsync(p => p.Code == "GROWTH");
        foreach (var (name, slug, mail, branch) in new[]
        {
            ("Glow Studio", "glow-studio", "owner@glow.test", "Kothrud"),
            ("Urban Cuts", "urban-cuts", "owner@urban.test", "Baner")
        })
        {
            var tenant = await onboarding.RegisterAsync(new NewSalon(name, slug, name + " Owner", mail, password, branch, plan.Id, false));
            var main = await db.Branches.IgnoreQueryFilters().SingleAsync(b => b.TenantId == tenant.Id);
            var staffEmail = $"staff@{slug}.test";
            var staffUser = new AppUser { UserName = staffEmail, Email = staffEmail, FullName = "Asha Patil", TenantId = tenant.Id, BranchId = main.Id };
            OnboardingService.Ensure(await users.CreateAsync(staffUser, password));
            OnboardingService.Ensure(await users.AddToRoleAsync(staffUser, Roles.Employee));
            db.Employees.Add(new Employee { TenantId = tenant.Id, BranchId = main.Id, FullName = "Asha Patil", Designation = "Hair Stylist", CommissionPercent = 10, UserId = staffUser.Id, ShowOnline = true, ExperienceYears = 6, Bio = "Colour and cutting specialist." });
            db.Services.AddRange(
                new SalonService { TenantId = tenant.Id, Name = "Haircut", Category = "Hair", DurationMinutes = 30, Price = 300, GstPercent = 18 },
                new SalonService { TenantId = tenant.Id, Name = "Facial", Category = "Skin", DurationMinutes = 60, Price = 900, GstPercent = 18 });
            var product = new Product { TenantId = tenant.Id, Name = "Argan Shampoo 250ml", Sku = "SH-250", Barcode = "8900000000017", PurchasePrice = 220, SellingPrice = 400, GstPercent = 18, MinimumStock = 5 };
            db.Products.Add(product);
            db.Customers.Add(new Customer { TenantId = tenant.Id, FullName = "Neha Kulkarni", Mobile = "9000000001" });
            await db.SaveChangesAsync();
            db.Stocks.Add(new BranchStock { TenantId = tenant.Id, BranchId = main.Id, ProductId = product.Id, Quantity = 20 });
            db.StockMovements.Add(new StockMovement { TenantId = tenant.Id, BranchId = main.Id, ProductId = product.Id, Type = StockMovementType.Opening, Quantity = 20 });
            await db.SaveChangesAsync();
            await SeedActivityAsync(db, tenant.Id, main, product);
        }
    }

    /// <summary>More realistic sample data for demos: a second branch, a fuller catalogue, customers, a membership plan, appointments and attendance.</summary>
    private static async Task SeedActivityAsync(AppDbContext db, int tenantId, Branch main, Product shampoo)
    {
        var second = new Branch { TenantId = tenantId, Name = main.Name + " Annex", Address = "Second floor, City Centre", Phone = "02000000002" };
        db.Branches.Add(second);
        var catalogue = new[]
        {
            new SalonService { TenantId = tenantId, Name = "Hair Spa", Category = "Hair", DurationMinutes = 60, Price = 1200, GstPercent = 18 },
            new SalonService { TenantId = tenantId, Name = "Hair Colour", Category = "Hair", DurationMinutes = 90, Price = 2500, GstPercent = 18 },
            new SalonService { TenantId = tenantId, Name = "Manicure", Category = "Nails", DurationMinutes = 45, Price = 600, GstPercent = 18 },
            new SalonService { TenantId = tenantId, Name = "Pedicure", Category = "Nails", DurationMinutes = 45, Price = 700, GstPercent = 18 },
            new SalonService { TenantId = tenantId, Name = "Beard Trim", Category = "Grooming", DurationMinutes = 20, Price = 150, GstPercent = 18 },
            new SalonService { TenantId = tenantId, Name = "Bridal Makeup", Category = "Makeup", DurationMinutes = 180, Price = 15000, GstPercent = 18 }
        };
        db.Services.AddRange(catalogue);
        var conditioner = new Product { TenantId = tenantId, Name = "Keratin Conditioner 250ml", Sku = "CN-250", Barcode = "8900000000024", PurchasePrice = 260, SellingPrice = 480, GstPercent = 18, MinimumStock = 5 };
        var serum = new Product { TenantId = tenantId, Name = "Vitamin C Face Serum", Sku = "SR-030", Barcode = "8900000000031", PurchasePrice = 420, SellingPrice = 790, GstPercent = 18, MinimumStock = 4 };
        db.Products.AddRange(conditioner, serum);
        db.Suppliers.Add(new Supplier { TenantId = tenantId, Name = "Beauty Wholesale Traders", Phone = "9822000000", Email = "orders@beautywholesale.test" });
        db.MembershipPlans.AddRange(
            new MembershipPlan { TenantId = tenantId, Name = "Silver 10% off", Price = 1500, GstPercent = 18, ValidityDays = 180, DiscountPercent = 10 },
            new MembershipPlan { TenantId = tenantId, Name = "Gold 20% off", Price = 4000, GstPercent = 18, ValidityDays = 365, DiscountPercent = 20 });
        var names = new[] { "Priya Deshmukh", "Sneha Joshi", "Rohit Shah", "Kavita Rane", "Amit Bhosale", "Pooja Nair", "Meera Iyer", "Sanjay Kale", "Divya Menon", "Rahul Pawar", "Anita Gokhale", "Vikram Singh" };
        var customers = names.Select((n, i) => new Customer { TenantId = tenantId, FullName = n, Mobile = $"90000001{i + 10}", Gender = i % 3 == 2 ? "Male" : "Female", MarketingOptIn = i % 2 == 0 }).ToList();
        db.Customers.AddRange(customers);
        await db.SaveChangesAsync();

        db.Stocks.AddRange(
            new BranchStock { TenantId = tenantId, BranchId = main.Id, ProductId = conditioner.Id, Quantity = 12 },
            new BranchStock { TenantId = tenantId, BranchId = main.Id, ProductId = serum.Id, Quantity = 3 },
            new BranchStock { TenantId = tenantId, BranchId = second.Id, ProductId = conditioner.Id, Quantity = 8 });

        var stylist = await db.Employees.IgnoreQueryFilters().FirstAsync(e => e.TenantId == tenantId);
        var haircut = await db.Services.IgnoreQueryFilters().FirstAsync(x => x.TenantId == tenantId && x.Name == "Haircut");
        var today = DateTime.UtcNow.Date;
        for (var i = 0; i < 8; i++)
        {
            var start = today.AddHours(4 + i).AddMinutes(30);
            var appointment = new Appointment
            {
                TenantId = tenantId, BranchId = main.Id, CustomerId = customers[i].Id, EmployeeId = stylist.Id, StartUtc = start, EndUtc = start.AddMinutes(30),
                Status = i < 3 ? AppointmentStatus.Completed : AppointmentStatus.Confirmed, BookedOnline = i % 2 == 1
            };
            appointment.Items.Add(new AppointmentItem { TenantId = tenantId, ServiceId = i % 2 == 0 ? haircut.Id : catalogue[i % catalogue.Length].Id });
            db.Appointments.Add(appointment);
        }
        for (var d = 1; d <= 5; d++)
        {
            var day = DateOnly.FromDateTime(today.AddDays(-d));
            db.Attendances.Add(new Attendance { TenantId = tenantId, BranchId = main.Id, EmployeeId = stylist.Id, Date = day, CheckInUtc = today.AddDays(-d).AddHours(3).AddMinutes(45), CheckOutUtc = today.AddDays(-d).AddHours(13) });
        }
        // Demo only: open the customer shop with a few products and hairstyles so the screens are not empty.
        main.Latitude = 18.5074; main.Longitude = 73.8077; main.City = "Pune"; main.Area = "Kothrud";
        second.Latitude = 18.5204; second.Longitude = 73.8567; second.City = "Pune"; second.Area = "City Centre";
        (await db.Tenants.SingleAsync(t => t.Id == tenantId)).ShopEnabled = true;
        foreach (var p in new[] { shampoo, conditioner, serum }) { p.ShowOnline = true; p.Description = p.Name + " for everyday salon-quality care at home."; }
        conditioner.IsFeatured = true;
        db.ProductBranches.AddRange(
            new ProductBranch { TenantId = tenantId, BranchId = main.Id, ProductId = shampoo.Id }, new ProductBranch { TenantId = tenantId, BranchId = main.Id, ProductId = conditioner.Id },
            new ProductBranch { TenantId = tenantId, BranchId = main.Id, ProductId = serum.Id }, new ProductBranch { TenantId = tenantId, BranchId = second.Id, ProductId = conditioner.Id });
        haircut.IsFeatured = true;
        db.HairStyles.AddRange(
            new HairStyle { TenantId = tenantId, Name = "Layered cut", Description = "Soft layers that add movement.", Gender = "Female", ServiceId = haircut.Id, IsPopular = true, SortOrder = 1 },
            new HairStyle { TenantId = tenantId, Name = "Classic fade", Description = "Clean sides, tidy top.", Gender = "Male", ServiceId = haircut.Id, IsPopular = true, IsTrending = true, SortOrder = 2 },
            new HairStyle { TenantId = tenantId, Name = "Balayage colour", Description = "Sun-kissed, low-maintenance colour.", Gender = "Female", ServiceId = catalogue[1].Id, IsTrending = true, SortOrder = 3 });
        await db.SaveChangesAsync();
    }
}
