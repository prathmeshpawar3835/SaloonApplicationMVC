using Microsoft.EntityFrameworkCore;
using SalonMitra.Domain.Entities;
using SalonMitra.Infrastructure.Data;

namespace SalonMitra.Infrastructure.Services;

public sealed class ShopReservationOptions
{
    public int HoldHours { get; init; } = 48;
}

internal static class ShopReservations
{
    internal static IQueryable<ShopOrder> OpenOrders(IQueryable<ShopOrder> orders) =>
        orders.Where(order => order.Status == ShopOrderStatus.Placed
            || order.Status == ShopOrderStatus.Confirmed || order.Status == ShopOrderStatus.Ready);

    internal static IQueryable<ShopOrderLine> ActiveLines(AppDbContext db, int branchId, DateTime now, int? exceptOrderId = null) =>
        OpenOrders(db.ShopOrders.AsNoTracking())
            .Where(order => order.BranchId == branchId && order.ReservedUntilUtc > now && order.Id != exceptOrderId)
            .SelectMany(order => order.Lines);

    internal static Task<decimal> ReservedAsync(AppDbContext db, int branchId, int productId, DateTime now) =>
        ActiveLines(db, branchId, now).Where(line => line.ProductId == productId).SumAsync(line => line.Quantity);
}
