using SalonMitra.Domain.Interfaces;

namespace SalonMitra.Domain.Entities;

/// <summary>
/// A picture attached to a product, service, hairstyle, branch or banner. The original upload is kept untouched in <see cref="StoredFile"/>;
/// display versions are cut from it on demand using the focal point and zoom chosen by the owner.
/// </summary>
public class ItemImage : BaseEntity, ITenantOwned
{
    public int TenantId { get; set; }
    /// <summary>product, service, style, branch, banner or profile.</summary>
    public string Kind { get; set; } = "";
    public int ItemId { get; set; }
    public int FileId { get; set; }
    public int SortOrder { get; set; }
    /// <summary>Where the crop is centred, 0 to 1 across and down the original.</summary>
    public decimal FocalX { get; set; } = .5m;
    public decimal FocalY { get; set; } = .5m;
    /// <summary>1 shows the largest crop that fits; larger values zoom in.</summary>
    public decimal Zoom { get; set; } = 1m;
    public string? Alt { get; set; }
}

/// <summary>A haircut or hairstyle shown on the customer site. It can point at a bookable service.</summary>
public class HairStyle : BaseEntity, ITenantOwned
{
    public int TenantId { get; set; }
    public string Name { get; set; } = "";
    public string? Description { get; set; }
    public string Gender { get; set; } = "Unisex";
    public int? ServiceId { get; set; }
    public bool IsPopular { get; set; }
    public bool IsTrending { get; set; }
    public bool IsActive { get; set; } = true;
    public int SortOrder { get; set; }
    /// <summary>Owner-chosen group such as Layers, Fade or Braids.</summary>
    public string? Category { get; set; }
    /// <summary>Short, Medium or Long; empty when it does not matter.</summary>
    public string? HairLength { get; set; }
    /// <summary>Natural, Brown, Blonde, Red, Fashion and so on.</summary>
    public string? HairColor { get; set; }
}

/// <summary>The branches where an online product is offered. No row for a branch means it is not shown there.</summary>
public class ProductBranch : BaseEntity, IBranchOwned
{
    public int TenantId { get; set; }
    public int BranchId { get; set; }
    public int ProductId { get; set; }
}

public enum ShopOrderStatus { Placed, Confirmed, Ready, Completed, Cancelled }

/// <summary>An order placed on the customer site, collected and paid at the branch. Stock moves only when staff bill it.</summary>
public class ShopOrder : BaseEntity, IBranchOwned
{
    public int TenantId { get; set; }
    public int BranchId { get; set; }
    public int CustomerId { get; set; }
    public Customer? Customer { get; set; }
    public string Number { get; set; } = "";
    public ShopOrderStatus Status { get; set; }
    public decimal Subtotal { get; set; }
    public decimal Tax { get; set; }
    public decimal Total { get; set; }
    public string? Notes { get; set; }
    /// <summary>Stops one checkout being turned into two orders by a double click or a reload.</summary>
    public Guid RequestId { get; set; }
    public int? InvoiceId { get; set; }
    public string? StatusNote { get; set; }
    public List<ShopOrderLine> Lines { get; set; } = [];
}

public class ShopOrderLine : BaseEntity, ITenantOwned
{
    public int TenantId { get; set; }
    public int ShopOrderId { get; set; }
    public int ProductId { get; set; }
    public string Name { get; set; } = "";
    public decimal Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal GstPercent { get; set; }
    public decimal Total { get; set; }
}

/// <summary>Something a signed-in customer saved: a product, hairstyle or stylist of this salon.</summary>
public class Favourite : BaseEntity, ITenantOwned
{
    public int TenantId { get; set; }
    public int CustomerId { get; set; }
    /// <summary>product, style or stylist.</summary>
    public string Kind { get; set; } = "";
    public int ItemId { get; set; }
}

public enum ReservationStatus { Active, Released, Consumed }

/// <summary>Stock held for a shop order so two customers cannot be promised the same last item. A hold ends when the order is billed, cancelled or the hold expires.</summary>
public class StockReservation : BaseEntity, IBranchOwned
{
    public int TenantId { get; set; }
    public int BranchId { get; set; }
    public int ProductId { get; set; }
    public int ShopOrderId { get; set; }
    public decimal Quantity { get; set; }
    public DateTime ExpiresUtc { get; set; }
    public ReservationStatus Status { get; set; }
}

/// <summary>A customer's request to download or delete their data. The salon owner handles it; nothing is deleted automatically.</summary>
public class DataRequest : BaseEntity, ITenantOwned
{
    public int TenantId { get; set; }
    public int CustomerId { get; set; }
    public Customer? Customer { get; set; }
    /// <summary>delete (an export is served at once and is not recorded as a request).</summary>
    public string Kind { get; set; } = "delete";
    /// <summary>Open, Done or Declined.</summary>
    public string Status { get; set; } = "Open";
    public string? Note { get; set; }
    public DateTime? HandledUtc { get; set; }
}
