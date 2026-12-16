using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SalonMitra.Application.BusinessLogic;
using SalonMitra.Domain.Entities;
using SalonMitra.Domain.Enums;
using SalonMitra.Infrastructure.Data;
using SalonMitra.Infrastructure.Services;
using SalonMitra.Web.Infrastructure;

namespace SalonMitra.Web.Areas.Owner.Controllers;

public record SupplierRow(Supplier Supplier, decimal Outstanding);

[RequireFeature(Features.Inventory)]
[Microsoft.AspNetCore.Authorization.Authorize(Policy = "perm:inventory")]
public class SuppliersController(AppDbContext db) : SalonController
{
    public async Task<IActionResult> Index(int? id)
    {
        var suppliers = await db.Suppliers.AsNoTracking().OrderBy(s => s.Name).ToListAsync();
        var due = await db.Purchases.Where(p => p.Status == PurchaseStatus.Received)
            .GroupBy(p => p.SupplierId).Select(g => new { g.Key, Sum = g.Sum(p => p.Total - p.Returned - p.Paid) }).ToDictionaryAsync(x => x.Key, x => x.Sum);
        ViewBag.Input = suppliers.FirstOrDefault(s => s.Id == id) ?? new Supplier();
        return View(suppliers.Select(s => new SupplierRow(s, due.GetValueOrDefault(s.Id))).ToList());
    }

    [HttpPost]
    public async Task<IActionResult> Delete(int id)
    {
        var supplier = await db.Suppliers.SingleOrDefaultAsync(s => s.Id == id);
        if (supplier is null) return NotFound();
        if (await db.Purchases.AnyAsync(p => p.SupplierId == id && p.Status == PurchaseStatus.Received && p.Total - p.Returned - p.Paid > 0)) throw new BusinessException("Settle what is owed to this supplier first.");
        (supplier.IsDeleted, supplier.IsActive) = (true, false);
        db.Audit("Supplier deleted", supplier.Name);
        await db.SaveChangesAsync();
        return Done("Supplier removed. Past purchases are kept.");
    }

    [HttpPost]
    public async Task<IActionResult> Save(int id, string name, string? phone, string? email, string? gstNumber, string? address, bool isActive)
    {
        if (string.IsNullOrWhiteSpace(name)) throw new BusinessException("Enter the supplier name.");
        var supplier = id == 0 ? new Supplier() : await db.Suppliers.SingleOrDefaultAsync(s => s.Id == id);
        if (supplier is null) return NotFound();
        (supplier.Name, supplier.Phone, supplier.Email, supplier.GstNumber, supplier.Address, supplier.IsActive) = (name.Trim(), phone, email, gstNumber, address, isActive);
        if (id == 0) db.Suppliers.Add(supplier);
        await db.SaveChangesAsync();
        return Done("Supplier saved.");
    }
}

public record PurchaseList(IReadOnlyList<Purchase> Purchases, IReadOnlyList<Supplier> Suppliers, IReadOnlyList<Branch> Branches, IReadOnlyList<Product> Products);

public class PurchaseRow
{
    public int ProductId { get; set; }
    public decimal Quantity { get; set; }
    public decimal UnitCost { get; set; }
    public decimal GstPercent { get; set; }
    public string? BatchNumber { get; set; }
    public DateOnly? ExpiryDate { get; set; }
}

[RequireFeature(Features.Inventory)]
[Microsoft.AspNetCore.Authorization.Authorize(Policy = "perm:inventory")]
public class PurchasesController(AppDbContext db, PurchaseService purchases) : SalonController
{
    public async Task<IActionResult> Index() => View(new PurchaseList(
        await db.Purchases.AsNoTracking().Include(p => p.Supplier).Include(p => p.Branch).OrderByDescending(p => p.Id).Take(200).ToListAsync(),
        await db.Suppliers.AsNoTracking().Where(s => s.IsActive).OrderBy(s => s.Name).ToListAsync(),
        await db.Branches.AsNoTracking().ToListAsync(),
        await db.Products.AsNoTracking().Where(p => p.IsActive).OrderBy(p => p.Name).ToListAsync()));

    [HttpPost]
    public async Task<IActionResult> Order(int branchId, int supplierId, string? billNumber, decimal discount, List<PurchaseRow> rows)
    {
        if (!ModelState.IsValid) throw new BusinessException("Check the quantities and prices.");
        var items = rows.Where(r => r.ProductId > 0 && r.Quantity > 0)
            .Select(r => new PurchaseItem(r.ProductId, r.Quantity, r.UnitCost, r.GstPercent, r.BatchNumber, r.ExpiryDate)).ToList();
        var p = await purchases.OrderAsync(branchId, supplierId, billNumber, discount, items);
        TempData["Success"] = "Order saved. Mark it received when the goods arrive.";
        return RedirectToAction(nameof(Details), new { id = p.Id });
    }

    public async Task<IActionResult> Details(int id)
    {
        var p = await db.Purchases.AsNoTracking().Include(x => x.Supplier).Include(x => x.Branch).Include(x => x.Lines).ThenInclude(l => l.Product)
            .SingleOrDefaultAsync(x => x.Id == id);
        if (p is null) return NotFound();
        ViewBag.Payments = await db.SupplierPayments.AsNoTracking().Where(x => x.PurchaseId == id).ToListAsync();
        return View(p);
    }

    private IActionResult Back(int id, string message)
    {
        TempData["Success"] = message;
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost] public async Task<IActionResult> Receive(int id) { await purchases.ReceiveAsync(id); return Back(id, "Goods received into stock."); }
    [HttpPost] public async Task<IActionResult> Cancel(int id) { await purchases.CancelAsync(id); return Back(id, "Order cancelled."); }
    [HttpPost] public async Task<IActionResult> Return(int id, int lineId, decimal quantity) { await purchases.ReturnAsync(id, lineId, quantity); return Back(id, "Return recorded."); }
    [HttpPost] public async Task<IActionResult> Pay(int id, decimal amount, PaymentMode mode, string? reference) { await purchases.PayAsync(id, amount, mode, reference); return Back(id, "Payment recorded."); }
}

public record CountRow(Product Product, decimal Quantity);
public record CountScreen(int BranchId, IReadOnlyList<Branch> Branches, IReadOnlyList<CountRow> Rows, IReadOnlyList<SalonService> Services, IReadOnlyList<Domain.Entities.Employee> Staff);
public record LedgerRow(StockMovement Movement, string Product, string Branch);
public record MaterialsScreen(SalonService Service, IReadOnlyList<ServiceMaterial> Materials, IReadOnlyList<Product> Products, decimal Cost);

[RequireFeature(Features.Inventory)]
[Microsoft.AspNetCore.Authorization.Authorize(Policy = "perm:inventory")]
public class StockController(AppDbContext db, PurchaseService purchases) : SalonController
{
    public async Task<IActionResult> Index(int? productId, int page = 1)
    {
        var query = db.StockMovements.AsNoTracking().Where(m => productId == null || m.ProductId == productId);
        page = Math.Max(1, page);
        (ViewBag.Page, ViewBag.Total, ViewBag.ProductId) = (page, await query.CountAsync(), productId);
        var moves = await query.OrderByDescending(m => m.Id).Skip((page - 1) * 50).Take(50).ToListAsync();
        var products = await db.Products.AsNoTracking().ToDictionaryAsync(p => p.Id, p => p.Name);
        var branches = await db.Branches.AsNoTracking().ToDictionaryAsync(b => b.Id, b => b.Name);
        return View(moves.Select(m => new LedgerRow(m, products[m.ProductId], branches[m.BranchId])).ToList());
    }

    [HttpPost]
    public async Task<IActionResult> Transfer(int fromBranchId, int toBranchId, int productId, decimal quantity)
    {
        await purchases.TransferAsync(fromBranchId, toBranchId, productId, quantity);
        return Done("Stock transferred.");
    }

    [HttpPost]
    public async Task<IActionResult> WriteOff(int branchId, int productId, decimal quantity, StockMovementType type, string? reason)
    {
        await purchases.WriteOffAsync(branchId, productId, quantity, type, reason);
        return Done("Stock written off.");
    }

    /// <summary>Actual use and wastage, when it differs from the standard list.</summary>
    [HttpPost]
    public async Task<IActionResult> Consume(int branchId, int productId, decimal quantity, bool wasted, int? serviceId, int? employeeId, string? reason)
    {
        await purchases.ConsumeAsync(branchId, productId, quantity, wasted, serviceId, employeeId, reason);
        return Done(wasted ? "Wastage recorded." : "Use recorded.");
    }

    public async Task<IActionResult> Count(int? branchId)
    {
        var branches = await db.Branches.AsNoTracking().OrderBy(b => b.Name).ToListAsync();
        var selected = branches.FirstOrDefault(b => b.Id == branchId)?.Id ?? branches.First().Id;
        var stock = await db.Stocks.AsNoTracking().Where(s => s.BranchId == selected).ToDictionaryAsync(s => s.ProductId, s => s.Quantity);
        var products = await db.Products.AsNoTracking().Where(p => p.IsActive).OrderBy(p => p.Name).ToListAsync();
        return View(new CountScreen(selected, branches, products.Select(p => new CountRow(p, stock.GetValueOrDefault(p.Id))).ToList(),
            await db.Services.AsNoTracking().Where(s => s.IsActive).OrderBy(s => s.Name).ToListAsync(),
            await db.Employees.AsNoTracking().Where(e => e.IsActive && e.BranchId == selected).OrderBy(e => e.FullName).ToListAsync()));
    }

    /// <summary>Boxes left empty were not counted.</summary>
    [HttpPost]
    public async Task<IActionResult> Count(int branchId, Dictionary<int, decimal?> counted)
    {
        if (!ModelState.IsValid) throw new BusinessException("Enter counts as numbers.");
        var changed = await purchases.CountAsync(branchId, counted.Where(c => c.Value != null).ToDictionary(c => c.Key, c => c.Value!.Value));
        TempData["Success"] = $"Count saved. {changed} product(s) corrected.";
        return RedirectToAction(nameof(Count), new { branchId });
    }

    public async Task<IActionResult> Materials(int id)
    {
        var service = await db.Services.AsNoTracking().SingleOrDefaultAsync(s => s.Id == id);
        if (service is null) return NotFound();
        var materials = await db.ServiceMaterials.AsNoTracking().Include(m => m.Product).Where(m => m.ServiceId == id).ToListAsync();
        var cost = materials.Sum(m => m.Amount / m.Product!.ContentPerUnit * m.Product.PurchasePrice);
        return View(new MaterialsScreen(service, materials, await db.Products.AsNoTracking().OrderBy(p => p.Name).ToListAsync(), cost));
    }

    /// <summary>An amount of zero removes the material.</summary>
    [HttpPost]
    public async Task<IActionResult> SaveMaterial(int serviceId, int productId, decimal amount)
    {
        if (amount < 0 || !await db.Services.AnyAsync(s => s.Id == serviceId) || !await db.Products.AnyAsync(p => p.Id == productId))
            throw new BusinessException("Choose a product and an amount.");
        var row = await db.ServiceMaterials.SingleOrDefaultAsync(m => m.ServiceId == serviceId && m.ProductId == productId);
        if (amount == 0) { if (row is not null) db.ServiceMaterials.Remove(row); }
        else
        {
            if (row is null) db.ServiceMaterials.Add(row = new ServiceMaterial { ServiceId = serviceId, ProductId = productId });
            row.Amount = amount;
        }
        await db.SaveChangesAsync();
        TempData["Success"] = "Materials updated.";
        return RedirectToAction(nameof(Materials), new { id = serviceId });
    }
}
