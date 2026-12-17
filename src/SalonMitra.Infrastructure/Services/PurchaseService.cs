using Microsoft.EntityFrameworkCore;
using SalonMitra.Application.BusinessLogic;
using SalonMitra.Domain.Entities;
using SalonMitra.Domain.Enums;
using SalonMitra.Infrastructure.Data;

namespace SalonMitra.Infrastructure.Services;

public record PurchaseItem(int ProductId, decimal Quantity, decimal UnitCost, decimal GstPercent, string? BatchNumber, DateOnly? ExpiryDate);

/// <summary>
/// Purchases, transfers and write-offs. Costing is weighted average: receiving goods re-averages the
/// product's purchase price across all branches. All stock writers share the billing lock.
/// </summary>
public class PurchaseService(AppDbContext db, SalonClock clock)
{
    private int TenantId => db.CurrentTenantId ?? throw new UnauthorizedAccessException();

    private async Task<Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction> BeginAsync()
    {
        var tx = await db.Database.BeginTransactionAsync();
        await db.LockAsync($"billing:{TenantId}");
        db.ChangeTracker.Clear(); // read fresh values now that no one else can change them
        return tx;
    }

    public async Task<Purchase> OrderAsync(int branchId, int supplierId, string? billNumber, decimal discount, IReadOnlyList<PurchaseItem> items)
    {
        if (!await db.Branches.AnyAsync(b => b.Id == branchId) || !await db.Suppliers.AnyAsync(s => s.Id == supplierId && s.IsActive))
            throw new BusinessException("Choose a branch and an active supplier.");
        if (items.Count == 0) throw new BusinessException("Add at least one product.");
        var ids = items.Select(i => i.ProductId).Distinct().ToList();
        if (await db.Products.CountAsync(p => ids.Contains(p.Id)) != ids.Count) throw new BusinessException("Product not found.");

        BillResult result;
        try { result = BillingCalculator.Calculate(items.Select(i => new BillLineInput(i.Quantity, i.UnitCost, 0, i.GstPercent)).ToList(), discount, false); }
        catch (ArgumentException ex) { throw new BusinessException(ex.Message); }

        var purchase = new Purchase
        {
            BranchId = branchId, SupplierId = supplierId, BillNumber = billNumber?.Trim(), Date = clock.Today, Status = PurchaseStatus.Ordered,
            SubTotal = result.SubTotal, Discount = result.Discount, Tax = result.Cgst + result.Sgst, Total = result.Total,
            Lines = items.Select((i, n) => new PurchaseLine
            {
                ProductId = i.ProductId, Quantity = i.Quantity, UnitCost = i.UnitCost, GstPercent = i.GstPercent,
                Total = result.Lines[n].Total, BatchNumber = i.BatchNumber?.Trim(), ExpiryDate = i.ExpiryDate
            }).ToList()
        };
        db.Purchases.Add(purchase);
        db.Audit("Purchase ordered", $"Supplier {supplierId}: {purchase.Total:0.00}");
        await db.SaveChangesAsync();
        return purchase;
    }

    private async Task<Purchase> FindAsync(int id) =>
        await db.Purchases.Include(p => p.Lines).SingleOrDefaultAsync(p => p.Id == id) ?? throw new BusinessException("Purchase not found.");

    public async Task ReceiveAsync(int purchaseId)
    {
        await using var tx = await BeginAsync();
        var purchase = await FindAsync(purchaseId);
        if (purchase.Status != PurchaseStatus.Ordered) throw new BusinessException("These goods were already received or the order was cancelled.");

        foreach (var group in purchase.Lines.GroupBy(l => l.ProductId))
        {
            var quantity = group.Sum(l => l.Quantity);
            var product = await db.Products.SingleAsync(p => p.Id == group.Key);
            // Tenant-wide on-hand, not just the branches this user can see.
            var onHand = await db.Stocks.IgnoreQueryFilters().Where(s => s.TenantId == TenantId && s.ProductId == group.Key).SumAsync(s => s.Quantity);
            // Lines carry their share of the discount; tax is excluded from cost.
            var value = group.Sum(l => l.Total / (1 + l.GstPercent / 100m));
            product.PurchasePrice = BillingCalculator.Round((onHand * product.PurchasePrice + value) / (onHand + quantity));
            await MoveAsync(purchase.BranchId, group.Key, quantity, StockMovementType.Purchase, $"Purchase {purchase.Id}");
        }
        purchase.Status = PurchaseStatus.Received;
        db.Audit("Goods received", $"Purchase {purchase.Id}");
        await db.SaveChangesAsync();
        await tx.CommitAsync();
    }

    public async Task CancelAsync(int purchaseId)
    {
        await using var tx = await BeginAsync();
        var purchase = await FindAsync(purchaseId);
        if (purchase.Status != PurchaseStatus.Ordered) throw new BusinessException("Only an order that has not arrived can be cancelled.");
        purchase.Status = PurchaseStatus.Cancelled;
        await db.SaveChangesAsync();
        await tx.CommitAsync();
    }

    public async Task ReturnAsync(int purchaseId, int lineId, decimal quantity)
    {
        await using var tx = await BeginAsync();
        var purchase = await FindAsync(purchaseId);
        var line = purchase.Lines.SingleOrDefault(l => l.Id == lineId);
        if (purchase.Status != PurchaseStatus.Received || line is null) throw new BusinessException("Only received goods can be returned.");
        if (quantity <= 0 || quantity > line.Quantity - line.ReturnedQuantity) throw new BusinessException("The return quantity is more than what is left.");

        await MoveAsync(purchase.BranchId, line.ProductId, -quantity, StockMovementType.PurchaseReturn, $"Purchase {purchase.Id}");
        line.ReturnedQuantity += quantity;
        purchase.Returned = Math.Min(purchase.Total, purchase.Returned + BillingCalculator.Round(line.Total * quantity / line.Quantity));
        db.Audit("Purchase return", $"Purchase {purchase.Id}: {quantity}");
        await db.SaveChangesAsync();
        await tx.CommitAsync();
    }

    public async Task PayAsync(int purchaseId, decimal amount, PaymentMode mode, string? reference)
    {
        if (!mode.IsMoney()) throw new BusinessException("Pay suppliers by cash, UPI, card, bank or online.");
        await using var tx = await BeginAsync();
        var purchase = await FindAsync(purchaseId);
        if (amount <= 0 || amount != BillingCalculator.Round(amount) || amount > purchase.Balance)
            throw new BusinessException($"Enter an amount up to the balance of {purchase.Balance:0.00}.");
        purchase.Paid += amount;
        db.SupplierPayments.Add(new SupplierPayment { SupplierId = purchase.SupplierId, PurchaseId = purchase.Id, Amount = amount, Mode = mode, Reference = reference?.Trim() });
        db.Audit("Supplier paid", $"Purchase {purchase.Id}: {amount:0.00}");
        await db.SaveChangesAsync();
        await tx.CommitAsync();
    }

    public async Task TransferAsync(int fromBranchId, int toBranchId, int productId, decimal quantity)
    {
        if (fromBranchId == toBranchId || quantity <= 0) throw new BusinessException("Choose two different branches and a quantity.");
        await using var tx = await BeginAsync();
        if (await db.Branches.CountAsync(b => b.Id == fromBranchId || b.Id == toBranchId) != 2 || !await db.Products.AnyAsync(p => p.Id == productId))
            throw new BusinessException("Branch or product not found.");
        await MoveAsync(fromBranchId, productId, -quantity, StockMovementType.TransferOut, $"To branch {toBranchId}");
        await MoveAsync(toBranchId, productId, quantity, StockMovementType.TransferIn, $"From branch {fromBranchId}");
        db.Audit("Stock transfer", $"Product {productId}: {quantity} from {fromBranchId} to {toBranchId}");
        await db.SaveChangesAsync();
        await tx.CommitAsync();
    }

    public async Task WriteOffAsync(int branchId, int productId, decimal quantity, StockMovementType type, string? reason)
    {
        if (type is not (StockMovementType.Damaged or StockMovementType.Expired or StockMovementType.Consumption) || quantity <= 0)
            throw new BusinessException("Choose a reason and a quantity.");
        await using var tx = await BeginAsync();
        if (!await db.Branches.AnyAsync(b => b.Id == branchId) || !await db.Products.AnyAsync(p => p.Id == productId))
            throw new BusinessException("Branch or product not found.");
        await MoveAsync(branchId, productId, -quantity, type, reason?.Trim());
        db.Audit("Stock written off", $"Product {productId}: {quantity} {type}");
        await db.SaveChangesAsync();
        await tx.CommitAsync();
    }

    /// <summary>What was really used or wasted, when it differs from the service's standard list.</summary>
    public async Task ConsumeAsync(int branchId, int productId, decimal quantity, bool wasted, int? serviceId, int? employeeId, string? reason)
    {
        if (quantity == 0 || (wasted && quantity < 0)) throw new BusinessException("Enter a quantity.");
        await using var tx = await BeginAsync();
        if (!await db.Branches.AnyAsync(b => b.Id == branchId) || !await db.Products.AnyAsync(p => p.Id == productId)
            || (serviceId != null && !await db.Services.AnyAsync(s => s.Id == serviceId)) || (employeeId != null && !await db.Employees.AnyAsync(e => e.Id == employeeId)))
            throw new BusinessException("Check the branch, product, service and staff.");
        // A negative quantity puts back material that the standard list over-counted.
        await MoveAsync(branchId, productId, -quantity, wasted ? StockMovementType.Wastage : StockMovementType.Consumption, reason?.Trim() ?? "Recorded by hand", serviceId, employeeId);
        db.Audit(wasted ? "Wastage" : "Consumption recorded", $"Product {productId}: {quantity}");
        await db.SaveChangesAsync();
        await tx.CommitAsync();
    }

    /// <summary>A stock count: each counted product is set to what is on the shelf, with the difference in the ledger.</summary>
    public async Task<int> CountAsync(int branchId, IReadOnlyDictionary<int, decimal> counted)
    {
        await using var tx = await BeginAsync();
        if (!await db.Branches.AnyAsync(b => b.Id == branchId)) throw new BusinessException("Branch not found.");
        var changed = 0;
        var reference = $"Stock count {clock.Today:yyyy-MM-dd}";
        foreach (var (productId, quantity) in counted)
        {
            if (quantity < 0 || !await db.Products.AnyAsync(p => p.Id == productId)) throw new BusinessException("Counts cannot be negative.");
            var now = await db.Stocks.Where(s => s.BranchId == branchId && s.ProductId == productId).Select(s => s.Quantity).SingleOrDefaultAsync();
            if (quantity == now) continue;
            await MoveAsync(branchId, productId, quantity - now, StockMovementType.Adjustment, reference);
            changed++;
        }
        db.Audit("Stock count", $"Branch {branchId}: {counted.Count} counted, {changed} corrected");
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return changed;
    }

    private async Task MoveAsync(int branchId, int productId, decimal change, StockMovementType type, string? reference, int? serviceId = null, int? employeeId = null)
    {
        var stock = await db.Stocks.SingleOrDefaultAsync(s => s.BranchId == branchId && s.ProductId == productId);
        if (stock is null) db.Stocks.Add(stock = new BranchStock { BranchId = branchId, ProductId = productId });
        if (stock.Quantity + change < 0) throw new BusinessException("Not enough stock for this.");
        if (change < 0 && stock.Quantity + change < await ShopReservations.ReservedAsync(db, branchId, productId, clock.UtcNow))
            throw new BusinessException("Cancel or fulfil the open shop orders before reducing this stock.");
        stock.Quantity += change;
        db.StockMovements.Add(new StockMovement { BranchId = branchId, ProductId = productId, Type = type, Quantity = change, Reference = reference, ServiceId = serviceId, EmployeeId = employeeId });
    }
}
