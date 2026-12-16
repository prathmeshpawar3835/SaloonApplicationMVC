using Microsoft.EntityFrameworkCore;
using SalonMitra.Domain.Entities;
using SalonMitra.Infrastructure.Data;

namespace SalonMitra.Infrastructure.Services;

/// <summary>Open orders reserve units without creating a second stock ledger.
/// Writers check the same query under the tenant's transaction-owned billing lock.</summary>
internal static class PickupHolds
{
    internal static IQueryable<ShopOrderLine> HeldLines(this AppDbContext db, int branchId, DateTime now)
        => from order in db.ShopOrders.AsNoTracking()
           join line in db.ShopOrderLines.AsNoTracking() on order.Id equals line.ShopOrderId
           where order.TenantId == line.TenantId && order.BranchId == branchId && order.ReservedUntilUtc > now
              && (order.Status == ShopOrderStatus.Placed || order.Status == ShopOrderStatus.Confirmed || order.Status == ShopOrderStatus.Ready)
           select line;

    internal static Task<decimal> HeldAsync(this AppDbContext db, int branchId, int productId, DateTime now)
        => db.HeldLines(branchId, now).Where(l => l.ProductId == productId).SumAsync(l => l.Quantity);
}
