using SalonMitra.Domain.Enums;
using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SalonMitra.Application.BusinessLogic;
using SalonMitra.Domain.Entities;
using SalonMitra.Infrastructure.Data;
using SalonMitra.Infrastructure.Identity;
using SalonMitra.Infrastructure.Services;
using SalonMitra.Web.Infrastructure;

namespace SalonMitra.Web.Areas.Owner.Controllers;

public class ProductInput
{
    public int Id { get; set; }
    [Required, StringLength(100)] public string Name { get; set; } = "";
    [Required, StringLength(40), Display(Name = "SKU")] public string Sku { get; set; } = "";
    [StringLength(40)] public string? Barcode { get; set; }
    [Range(0, 1_000_000), Display(Name = "Purchase price")] public decimal PurchasePrice { get; set; }
    [Range(0, 1_000_000), Display(Name = "Selling price")] public decimal SellingPrice { get; set; }
    [Range(0, 100), Display(Name = "GST %")] public decimal GstPercent { get; set; } = 18;
    [Range(0, 1_000_000), Display(Name = "Low stock level")] public decimal MinimumStock { get; set; }
    [Display(Name = "Available")] public bool IsActive { get; set; } = true;
    [Required, StringLength(10)] public string Unit { get; set; } = "piece";
    [Range(0.01, 1_000_000)] public decimal ContentPerUnit { get; set; } = 1;
    [StringLength(60)] public string? Category { get; set; }
    [Range(0, 1_000_000), Display(Name = "Maximum stock")] public decimal MaximumStock { get; set; }
    [Range(0, 1_000_000), Display(Name = "Opening stock")] public decimal OpeningStock { get; set; }
    public int BranchId { get; set; }
    public IFormFile? Image { get; set; }
}

public record ProductList(IReadOnlyList<Product> Products, IReadOnlyList<Branch> Branches, IReadOnlyList<BranchStock> Stock);

[RequireFeature(Features.Inventory)]
[Microsoft.AspNetCore.Authorization.Authorize(Policy = "perm:inventory")]
public class ProductsController(AppDbContext db, BillingService billing, FileService files, SubscriptionService subscriptions) : SalonController
{
    public async Task<IActionResult> Index(int? id)
    {
        var rows = await db.Products.AsNoTracking().OrderBy(p => p.Name).ToListAsync();
        var p = rows.FirstOrDefault(x => x.Id == id);
        ViewBag.Input = p is null ? new ProductInput() : new ProductInput { Id = p.Id, Name = p.Name, Sku = p.Sku, Barcode = p.Barcode, PurchasePrice = p.PurchasePrice, SellingPrice = p.SellingPrice, GstPercent = p.GstPercent, MinimumStock = p.MinimumStock, IsActive = p.IsActive, Unit = p.Unit, ContentPerUnit = p.ContentPerUnit, Category = p.Category, MaximumStock = p.MaximumStock };
        ViewBag.Categories = (await db.Categories.Where(c => c.Kind == "product").Select(c => c.Name).ToListAsync()).Union(rows.Where(x => x.Category != null).Select(x => x.Category!)).Order().ToList();
        return View(new ProductList(rows, await db.Branches.AsNoTracking().ToListAsync(), await db.Stocks.AsNoTracking().ToListAsync()));
    }

    [HttpPost]
    [HttpPost]
    public async Task<IActionResult> Delete(int id)
    {
        var product = await db.Products.SingleOrDefaultAsync(p => p.Id == id);
        if (product is null) return NotFound();
        if (await db.Stocks.AnyAsync(s => s.ProductId == id && s.Quantity > 0)) throw new BusinessException("Write off or move the remaining stock first.");
        (product.IsDeleted, product.IsActive, product.Barcode, product.Sku) = (true, false, null, $"del{product.Id}");
        db.Audit("Product deleted", product.Name);
        await db.SaveChangesAsync();
        return Done("Product removed. Past bills and stock history are kept.");
    }

    [HttpPost]
    public async Task<IActionResult> Save(ProductInput i)
    {
        if (!ModelState.IsValid) throw new BusinessException("Check the product details.");
        var product = i.Id == 0 ? new Product() : await db.Products.SingleOrDefaultAsync(p => p.Id == i.Id);
        if (product is null) return NotFound();
        (product.Name, product.Sku, product.Barcode) = (i.Name.Trim(), i.Sku.Trim(), string.IsNullOrWhiteSpace(i.Barcode) ? null : i.Barcode.Trim());
        (product.PurchasePrice, product.SellingPrice, product.GstPercent, product.MinimumStock, product.IsActive) = (i.PurchasePrice, i.SellingPrice, i.GstPercent, i.MinimumStock, i.IsActive);
        (product.Unit, product.ContentPerUnit) = (i.Unit.Trim(), i.ContentPerUnit);
        (product.Category, product.MaximumStock) = (string.IsNullOrWhiteSpace(i.Category) ? null : i.Category.Trim(), i.MaximumStock);
        if (i.MaximumStock > 0 && i.MaximumStock < i.MinimumStock) throw new BusinessException("Maximum stock is below the low stock level.");
        var opening = i.Id == 0 && i.OpeningStock > 0;
        if (opening && !await db.Branches.AnyAsync(b => b.Id == i.BranchId)) throw new BusinessException("Choose the branch holding the opening stock.");
        if (i.Id == 0) db.Products.Add(product);
        if (product.Category is not null && !await db.Categories.AnyAsync(c => c.Kind == "product" && c.Name == product.Category)) db.Categories.Add(new Category { Kind = "product", Name = product.Category });
        await db.SaveChangesAsync();
        if (opening)
        {
            db.Stocks.Add(new BranchStock { BranchId = i.BranchId, ProductId = product.Id, Quantity = i.OpeningStock });
            db.StockMovements.Add(new StockMovement { BranchId = i.BranchId, ProductId = product.Id, Type = StockMovementType.Opening, Quantity = i.OpeningStock, Reference = "Opening stock" });
            await db.SaveChangesAsync();
        }
        if (i.Image is not null)
        {
            var limit = (await subscriptions.GetStatusAsync(TenantId)).Current?.MaxStorageMb;
            product.PhotoFileId = (await files.SaveAsync(TenantId, FileKinds.Product, product.Id, i.Image.FileName, i.Image.OpenReadStream(), limit)).Id;
            await db.SaveChangesAsync();
        }
        return Done("Product saved.");
    }

    [HttpPost]
    public async Task<IActionResult> Adjust(int branchId, int productId, decimal change, string? reason)
    {
        await billing.AdjustStockAsync(branchId, productId, change, reason);
        return Done("Stock updated.");
    }
}

public class StaffInput
{
    [Required, StringLength(80), Display(Name = "Full name")] public string FullName { get; set; } = "";
    [Required, EmailAddress, Display(Name = "Login email")] public string Email { get; set; } = "";
    [Required, DataType(DataType.Password), Display(Name = "Temporary password")] public string Password { get; set; } = "";
    [Required, StringLength(60)] public string Designation { get; set; } = "";
    [StringLength(20)] public string? Mobile { get; set; }
    [Range(1, int.MaxValue), Display(Name = "Branch")] public int BranchId { get; set; }
    [Range(0, 100), Display(Name = "Service commission %")] public decimal CommissionPercent { get; set; }
    public List<string> Permissions { get; set; } = [];
    public string? Role { get; set; }
}

public record StaffRow(Domain.Entities.Employee Employee, IReadOnlyList<string> Permissions, decimal CommissionThisMonth);
public record StaffList(IReadOnlyList<StaffRow> Rows, IReadOnlyList<Branch> Branches);

[RequireFeature(Features.Staff)]
public class StaffController(AppDbContext db, UserManager<AppUser> users, SubscriptionService subscriptions, SalonClock clock) : OwnerController
{
    [HttpPost]
    public async Task<IActionResult> Pay(int id, PayInput i)
    {
        var employee = await db.Employees.SingleOrDefaultAsync(e => e.Id == id);
        if (employee is null) return NotFound();
        if (!ModelState.IsValid || i.ShiftEnd <= i.ShiftStart) throw new BusinessException("Check the salary amounts and shift times.");
        (employee.ShiftStart, employee.ShiftEnd, employee.WeeklyOff) = (i.ShiftStart, i.ShiftEnd, i.WeeklyOff);
        (employee.SalaryKind, employee.SalaryAmount, employee.Allowance) = (i.SalaryKind, i.SalaryAmount, i.Allowance);
        (employee.MonthlyTarget, employee.TargetIncentive) = (i.MonthlyTarget, i.TargetIncentive);
        db.Audit("Settings changes", $"Salary and shift of staff {id}");
        await db.SaveChangesAsync();
        return Done("Shift and salary saved.");
    }

    public async Task<IActionResult> Index()
    {
        var employees = await db.Employees.AsNoTracking().Include(e => e.Branch).OrderBy(e => e.FullName).ToListAsync();
        var ids = employees.Select(e => e.UserId).ToList();
        var claims = await db.UserClaims.Where(c => ids.Contains(c.UserId) && c.ClaimType == Permissions.ClaimType).ToListAsync();
        var monthStart = clock.ToUtc(new DateTime(clock.Today.Year, clock.Today.Month, 1));
        var commission = await db.InvoiceLines.Where(l => l.EmployeeId != null && db.Invoices.Any(i => i.Id == l.InvoiceId && i.Status == Domain.Enums.InvoiceStatus.Finalized && i.CreatedDate >= monthStart))
            .GroupBy(l => l.EmployeeId!.Value).Select(g => new { g.Key, Sum = g.Sum(l => l.Commission) }).ToDictionaryAsync(x => x.Key, x => x.Sum);
        var rows = employees.Select(e => new StaffRow(e, claims.Where(c => c.UserId == e.UserId).Select(c => c.ClaimValue!).ToList(), commission.GetValueOrDefault(e.Id))).ToList();
        ViewBag.Roles = SalonMitra.Infrastructure.Identity.Permissions.Roles.Select(r => r.Name)
            .Concat(await db.StaffRoles.AsNoTracking().OrderBy(r => r.Name).Select(r => r.Name).ToListAsync()).ToList();
        return View(new StaffList(rows, await db.Branches.AsNoTracking().ToListAsync()));
    }

    [HttpPost]
    public async Task<IActionResult> Create(StaffInput i)
    {
        // A chosen role stands in for ticking boxes; ticked boxes are added to it.
        var preset = Permissions.Roles.FirstOrDefault(r => r.Name == i.Role).Permissions
            ?? (await db.StaffRoles.Where(r => r.Name == i.Role).Select(r => r.Permissions).SingleOrDefaultAsync())?.Split(',') ?? [];
        i.Permissions = i.Permissions.Union(preset).ToList();
        if (!ModelState.IsValid) throw new BusinessException("Fill in every required staff detail.");
        if (!await db.Branches.AnyAsync(b => b.Id == i.BranchId)) return NotFound();
        await using var tx = await db.Database.BeginTransactionAsync();
        await db.LockAsync($"staff-limit:{TenantId}");
        await subscriptions.EnsureWithinLimitAsync(TenantId, s => s.MaxStaff, await db.Employees.CountAsync(e => e.IsActive), "staff members");
        var user = new AppUser { UserName = i.Email.Trim(), Email = i.Email.Trim(), FullName = i.FullName.Trim(), TenantId = TenantId, BranchId = i.BranchId };
        OnboardingService.Ensure(await users.CreateAsync(user, i.Password));
        OnboardingService.Ensure(await users.AddToRoleAsync(user, Roles.Employee));
        foreach (var p in i.Permissions.Intersect(Permissions.All))
            OnboardingService.Ensure(await users.AddClaimAsync(user, new(Permissions.ClaimType, p)));
        var count = await db.Employees.IgnoreQueryFilters().CountAsync(e => e.TenantId == TenantId);
        db.Employees.Add(new Domain.Entities.Employee { BranchId = i.BranchId, FullName = user.FullName, Mobile = i.Mobile, Designation = i.Designation.Trim(), CommissionPercent = i.CommissionPercent, UserId = user.Id, Code = $"E{count + 1:000}", JoinedOn = clock.Today });
        db.Audit("User created", user.Email);
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return Done("Staff member added.");
    }

    [HttpPost]
    public async Task<IActionResult> Update(int id, decimal commissionPercent, List<string> permissions, bool isActive)
    {
        var employee = await db.Employees.SingleOrDefaultAsync(e => e.Id == id);
        if (employee is null) return NotFound();
        if (commissionPercent is < 0 or > 100) throw new BusinessException("Commission must be between 0 and 100.");
        if (isActive && !employee.IsActive)
            await subscriptions.EnsureWithinLimitAsync(TenantId, s => s.MaxStaff, await db.Employees.CountAsync(e => e.IsActive), "staff members");
        (employee.CommissionPercent, employee.IsActive) = (commissionPercent, isActive);
        var user = await db.Users.SingleOrDefaultAsync(u => u.Id == employee.UserId && u.TenantId == TenantId);
        if (user is not null)
        {
            user.IsActive = isActive;
            var old = (await users.GetClaimsAsync(user)).Where(c => c.Type == Permissions.ClaimType).ToList();
            var before = string.Join(',', old.Select(c => c.Value).Order());
            OnboardingService.Ensure(await users.RemoveClaimsAsync(user, old));
            OnboardingService.Ensure(await users.AddClaimsAsync(user, permissions.Intersect(Permissions.All).Select(p => new System.Security.Claims.Claim(Permissions.ClaimType, p))));
            // Signs the person out so the new permissions apply.
            OnboardingService.Ensure(await users.UpdateSecurityStampAsync(user));
            db.Audit("Permission changes", $"{user.Email}: from [{before}] to [{string.Join(',', permissions.Intersect(Permissions.All).Order())}] active={isActive}");
        }
        await db.SaveChangesAsync();
        return Done("Staff member updated.");
    }
}

public class PayInput
{
    public TimeOnly? ShiftStart { get; set; }
    public TimeOnly? ShiftEnd { get; set; }
    public DayOfWeek? WeeklyOff { get; set; }
    public Domain.Enums.SalaryKind SalaryKind { get; set; }
    [Range(0, 10_000_000)] public decimal SalaryAmount { get; set; }
    [Range(0, 10_000_000)] public decimal Allowance { get; set; }
    [Range(0, 100_000_000)] public decimal MonthlyTarget { get; set; }
    [Range(0, 10_000_000)] public decimal TargetIncentive { get; set; }
}

public class ThemeController(ThemeService themes, FileService files, SubscriptionService subscriptions) : OwnerController
{
    public async Task<IActionResult> Index() => View(await themes.GetAsync());

    [HttpPost, RequireFeature(Features.Branding)]
    public async Task<IActionResult> Save(ThemeSetting input, IFormFile? logo, IFormFile? favicon)
    {
        // File ids only ever come from an upload made here, never from the form.
        input.LogoFileId = input.FaviconFileId = null;
        var limit = (await subscriptions.GetStatusAsync(TenantId)).Current?.MaxStorageMb;
        if (logo is not null) input.LogoFileId = (await files.SaveAsync(TenantId, FileKinds.Logo, null, logo.FileName, logo.OpenReadStream(), limit)).Id;
        if (favicon is not null) input.FaviconFileId = (await files.SaveAsync(TenantId, FileKinds.Favicon, null, favicon.FileName, favicon.OpenReadStream(), limit)).Id;
        await themes.SaveAsync(input);
        return Done("Theme saved.");
    }

    [HttpPost, RequireFeature(Features.Branding)]
    public async Task<IActionResult> Reset()
    {
        await themes.ResetAsync();
        return Done("Theme reset to the platform default.");
    }
}
