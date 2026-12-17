using Microsoft.EntityFrameworkCore;
using SalonMitra.Application.BusinessLogic;
using SalonMitra.Domain.Entities;
using SalonMitra.Domain.Enums;
using SalonMitra.Infrastructure.Data;

namespace SalonMitra.Infrastructure.Services;

public record CartRequest(int ProductId, decimal Quantity);

/// <summary>One cart line after the server has checked it against the branch. Price and stock never come from the browser.</summary>
public record CartLine(int ProductId, string Name, string? Category, decimal Quantity, decimal UnitPrice, decimal LineTotal, decimal Stock, string? Problem, int? ImageId);

public record CartView(IReadOnlyList<CartLine> Lines, decimal Subtotal, decimal Tax, decimal Total, IReadOnlyList<string> Removed)
{
    public bool CanCheckOut => Lines.Count > 0 && Lines.All(l => l.Problem is null);
    public decimal Count => Lines.Sum(l => l.Quantity);
}

public record BranchCard(int Id, string Name, string? Address, string? City, string? Area, string? Phone, string Hours, double? DistanceKm, int? ImageId, bool HasLocation);

/// <summary>The customer shop: which products a branch shows, the cart check, order placing and the staff side of an order.</summary>
public class ShopService(AppDbContext db, BillingService billing, SalonClock clock)
{
    public const int MaxLines = 30, MaxQuantity = 20, MaxOpenOrders = 5;

    /// <summary>Products a customer may see at this branch: switched on for the shop, active, and listed for the branch.</summary>
    public IQueryable<Product> VisibleProducts(int branchId) =>
        db.Products.AsNoTracking().Where(p => p.IsActive && p.ShowOnline && db.ProductBranches.Any(b => b.ProductId == p.Id && b.BranchId == branchId));

    /// <summary>How many hours a placed order holds its stock before the hold lapses (Shop:ReservationHours).</summary>
    public int ReservationHours { get; init; } = 24;

    /// <summary>What a customer can still buy: shelf stock minus what other open orders are holding.</summary>
    public async Task<Dictionary<int, decimal>> StockAsync(int branchId, IEnumerable<int> productIds)
    {
        var ids = productIds.ToList();
        var shelf = await db.Stocks.AsNoTracking().Where(s => s.BranchId == branchId && ids.Contains(s.ProductId)).ToDictionaryAsync(s => s.ProductId, s => s.Quantity);
        var now = clock.UtcNow;
        var held = await db.StockReservations.AsNoTracking()
            .Where(r => r.BranchId == branchId && ids.Contains(r.ProductId) && r.Status == ReservationStatus.Active && r.ExpiresUtc > now)
            .GroupBy(r => r.ProductId).Select(g => new { g.Key, Qty = g.Sum(r => r.Quantity) }).ToDictionaryAsync(x => x.Key, x => x.Qty);
        return shelf.ToDictionary(x => x.Key, x => Math.Max(0, x.Value - held.GetValueOrDefault(x.Key)));
    }

    /// <summary>Marks holds whose time has run out, so they stop counting and the list stays small.</summary>
    public async Task<int> ReleaseExpiredAsync()
    {
        var now = clock.UtcNow;
        return await db.StockReservations.Where(r => r.Status == ReservationStatus.Active && r.ExpiresUtc <= now).ExecuteUpdateAsync(s => s.SetProperty(r => r.Status, ReservationStatus.Released));
    }

    private Task EndHoldsAsync(int orderId, ReservationStatus to) =>
        db.StockReservations.Where(r => r.ShopOrderId == orderId && r.Status == ReservationStatus.Active).ExecuteUpdateAsync(s => s.SetProperty(r => r.Status, to));

    public static string StockText(decimal stock) => stock <= 0 ? "Out of stock" : stock <= 5 ? $"Only {stock:0.##} left" : "In stock";

    /// <summary>Re-checks every line for a branch. Lines that are no longer sold there are dropped and reported; quantities are capped to stock.</summary>
    public async Task<CartView> CheckAsync(int branchId, IEnumerable<CartRequest> requested, bool keepProblems = true)
    {
        var wanted = requested.Where(r => r.Quantity > 0).GroupBy(r => r.ProductId).Select(g => new CartRequest(g.Key, Math.Min(MaxQuantity, g.Sum(x => x.Quantity)))).Take(MaxLines).ToList();
        var ids = wanted.Select(w => w.ProductId).ToList();
        var products = await VisibleProducts(branchId).Where(p => ids.Contains(p.Id)).ToDictionaryAsync(p => p.Id);
        var stock = await StockAsync(branchId, ids);
        var images = await db.ItemImages.AsNoTracking().Where(i => i.Kind == "product" && ids.Contains(i.ItemId)).OrderBy(i => i.SortOrder).ToListAsync();
        var lines = new List<CartLine>();
        var removed = new List<string>();
        foreach (var w in wanted)
        {
            if (!products.TryGetValue(w.ProductId, out var p))
            {
                var name = await db.Products.AsNoTracking().Where(x => x.Id == w.ProductId).Select(x => x.Name).FirstOrDefaultAsync();
                if (name is not null) removed.Add(name);
                continue;
            }
            var have = stock.GetValueOrDefault(p.Id);
            var quantity = w.Quantity;
            string? problem = null;
            if (have <= 0) problem = "Out of stock at this branch";
            else if (quantity > have) { quantity = have; problem = null; removed.Add($"{p.Name} reduced to {have:0.##} (all that is in stock)"); }
            if (problem is not null && !keepProblems) { removed.Add($"{p.Name} is out of stock"); continue; }
            lines.Add(new CartLine(p.Id, p.Name, p.Category, quantity, p.SellingPrice, 0, have, problem, images.FirstOrDefault(i => i.ItemId == p.Id)?.Id));
        }
        var billable = lines.Where(l => l.Problem is null).ToList();
        decimal subtotal = 0, tax = 0, total = 0;
        if (billable.Count > 0)
        {
            // The same calculation the till uses, so the customer sees the figure the salon will bill.
            var result = await billing.PreviewAsync(new BillRequest(Guid.NewGuid(), branchId, null, null, billable.Select(l => new BillItem(ItemKind.Product, l.ProductId, l.Quantity, null, 0)).ToList(), 0, []));
            subtotal = result.Taxable; tax = result.Cgst + result.Sgst; total = result.Total;
            lines = lines.Select(l => billable.Contains(l) ? l with { LineTotal = result.Lines[billable.IndexOf(l)].Total } : l).ToList();
        }
        return new CartView(lines, subtotal, tax, total, removed);
    }

    /// <summary>Turns a checked cart into an order. The same request id never makes two orders.</summary>
    public async Task<ShopOrder> PlaceAsync(int customerId, int branchId, IEnumerable<CartRequest> requested, string? notes, Guid requestId)
    {
        var tenantId = db.CurrentTenantId ?? throw new UnauthorizedAccessException();
        if (requestId == Guid.Empty) throw new BusinessException("Reload the checkout page and try again.");
        var branch = await db.Branches.AsNoTracking().SingleOrDefaultAsync(b => b.Id == branchId && b.IsActive) ?? throw new BusinessException("Choose a branch for pickup.");
        await using var tx = await db.Database.BeginTransactionAsync();
        await db.LockAsync($"shop:{tenantId}");
        db.ChangeTracker.Clear();
        var existing = await db.ShopOrders.AsNoTracking().SingleOrDefaultAsync(o => o.RequestId == requestId && o.CustomerId == customerId);
        if (existing is not null) return existing;
        if (await db.ShopOrders.CountAsync(o => o.CustomerId == customerId && (o.Status == ShopOrderStatus.Placed || o.Status == ShopOrderStatus.Confirmed || o.Status == ShopOrderStatus.Ready)) >= MaxOpenOrders)
            throw new BusinessException($"You have {MaxOpenOrders} orders waiting. Collect or cancel one before ordering again.");
        var cart = await CheckAsync(branchId, requested, keepProblems: true);
        if (cart.Lines.Count == 0) throw new BusinessException("Your cart is empty or nothing in it is sold at this branch any more.");
        if (!cart.CanCheckOut) throw new BusinessException("Remove the items that are out of stock, then try again.");
        // Stock is checked now but only reserved when staff bill the order; say so honestly on the confirmation page.
        var order = new ShopOrder
        {
            BranchId = branchId, CustomerId = customerId, Number = "PENDING-" + Guid.NewGuid().ToString("N")[..12], Status = ShopOrderStatus.Placed, RequestId = requestId,
            Subtotal = cart.Subtotal, Tax = cart.Tax, Total = cart.Total, Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim()[..Math.Min(300, notes.Trim().Length)],
            Lines = cart.Lines.Select(l => new ShopOrderLine { ProductId = l.ProductId, Name = l.Name, Quantity = l.Quantity, UnitPrice = l.UnitPrice, Total = l.LineTotal }).ToList()
        };
        db.ShopOrders.Add(order);
        await db.SaveChangesAsync();
        var expires = clock.UtcNow.AddHours(ReservationHours);
        db.StockReservations.AddRange(order.Lines.Select(l => new StockReservation { BranchId = branchId, ProductId = l.ProductId, ShopOrderId = order.Id, Quantity = l.Quantity, ExpiresUtc = expires, Status = ReservationStatus.Active }));
        order.Number = $"ORD-{order.Id:D6}";
        var customer = await db.Customers.AsNoTracking().SingleAsync(c => c.Id == customerId);
        db.Notifications.Add(new Notification { Kind = "Booking", Title = $"New shop order {order.Number} from {customer.FullName} for pickup at {branch.Name}", Url = "/ShopOrders" });
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return order;
    }

    public async Task CancelByCustomerAsync(int orderId, int customerId)
    {
        var order = await db.ShopOrders.SingleOrDefaultAsync(o => o.Id == orderId && o.CustomerId == customerId) ?? throw new BusinessException("Order not found.");
        if (order.Status is not (ShopOrderStatus.Placed or ShopOrderStatus.Confirmed)) throw new BusinessException("This order can no longer be cancelled here. Please call the salon.");
        order.Status = ShopOrderStatus.Cancelled;
        order.StatusNote = "Cancelled by the customer";
        await db.SaveChangesAsync();
        await EndHoldsAsync(order.Id, ReservationStatus.Released);
    }

    /// <summary>Staff move an order along. Completing it bills it through the normal till, which takes the stock and records the payment.</summary>
    public async Task SetStatusAsync(int orderId, ShopOrderStatus status, PaymentMode? mode, string? note)
    {
        var order = await db.ShopOrders.Include(o => o.Lines).SingleOrDefaultAsync(o => o.Id == orderId) ?? throw new BusinessException("Order not found.");
        var allowed = order.Status switch
        {
            ShopOrderStatus.Placed => new[] { ShopOrderStatus.Confirmed, ShopOrderStatus.Ready, ShopOrderStatus.Completed, ShopOrderStatus.Cancelled },
            ShopOrderStatus.Confirmed => new[] { ShopOrderStatus.Ready, ShopOrderStatus.Completed, ShopOrderStatus.Cancelled },
            ShopOrderStatus.Ready => new[] { ShopOrderStatus.Completed, ShopOrderStatus.Cancelled },
            _ => []
        };
        if (!allowed.Contains(status)) throw new BusinessException($"A {order.Status.ToString().ToLowerInvariant()} order cannot be set to {status.ToString().ToLowerInvariant()}.");
        if (status == ShopOrderStatus.Completed)
        {
            var items = order.Lines.Select(l => new BillItem(ItemKind.Product, l.ProductId, l.Quantity, null, 0)).ToList();
            var quote = await billing.PreviewAsync(new BillRequest(order.RequestId, order.BranchId, order.CustomerId, null, items, 0, []));
            var payments = mode is PaymentMode m ? new List<BillPayment> { new(m, quote.Total, $"Shop order {order.Number}") } : [];
            var invoice = await billing.CreateAsync(new BillRequest(order.RequestId, order.BranchId, order.CustomerId, null, items, 0, payments));
            order.InvoiceId = invoice.Id;
            order.Total = invoice.Total;
        }
        order.Status = status;
        order.StatusNote = string.IsNullOrWhiteSpace(note) ? order.StatusNote : note.Trim()[..Math.Min(200, note.Trim().Length)];
        db.Audit("Shop order", $"{order.Number} {status}");
        await db.SaveChangesAsync();
        if (status == ShopOrderStatus.Completed) await EndHoldsAsync(order.Id, ReservationStatus.Consumed);
        else if (status == ShopOrderStatus.Cancelled) await EndHoldsAsync(order.Id, ReservationStatus.Released);
    }

    /// <summary>Active branches for the customer to pick from, nearest first when the customer shared a position.</summary>
    public async Task<List<BranchCard>> BranchesAsync(double? lat, double? lng, string? search = null)
    {
        var branches = await db.Branches.AsNoTracking().Where(b => b.IsActive).ToListAsync();
        var images = await db.ItemImages.AsNoTracking().Where(i => i.Kind == "branch").ToDictionaryAsync(i => i.ItemId, i => i.Id);
        var cards = branches.Select(b => new BranchCard(b.Id, b.Name, b.Address, b.City, b.Area, b.Phone, $"{b.OpensAt:hh\\:mm tt} to {b.ClosesAt:hh\\:mm tt}".Replace(" ", " "),
            lat is double la && lng is double lo && b.Latitude is double bl && b.Longitude is double bg ? Math.Round(Haversine(la, lo, bl, bg), 1) : null, images.GetValueOrDefault(b.Id), b.Latitude is not null && b.Longitude is not null)).ToList();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var q = search.Trim();
            cards = cards.Where(c => new[] { c.Name, c.City, c.Area, c.Address }.Any(x => x?.Contains(q, StringComparison.OrdinalIgnoreCase) == true)).ToList();
        }
        return cards.OrderBy(c => c.DistanceKm is null).ThenBy(c => c.DistanceKm).ThenBy(c => c.Name).ToList();
    }

    /// <summary>Great-circle distance in kilometres between two points on the Earth (an approximation: straight line, not by road).</summary>
    public static double Haversine(double lat1, double lon1, double lat2, double lon2)
    {
        const double R = 6371.0088;
        static double Rad(double d) => d * Math.PI / 180;
        var dLat = Rad(lat2 - lat1); var dLon = Rad(lon2 - lon1);
        var a = Math.Sin(dLat / 2) * Math.Sin(dLat / 2) + Math.Cos(Rad(lat1)) * Math.Cos(Rad(lat2)) * Math.Sin(dLon / 2) * Math.Sin(dLon / 2);
        return 2 * R * Math.Asin(Math.Min(1, Math.Sqrt(a)));
    }
}
