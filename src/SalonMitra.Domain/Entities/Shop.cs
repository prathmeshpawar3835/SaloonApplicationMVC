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
    public string? Category { get; set; }
    public string? HairLength { get; set; }
    public string? HairColor { get; set; }
    public int? ServiceId { get; set; }
    public bool IsPopular { get; set; }
    public bool IsTrending { get; set; }
    public bool IsActive { get; set; } = true;
    public int SortOrder { get; set; }
}

/// <summary>The branches where an online product is offered. No row for a branch means it is not shown there.</summary>
public class ProductBranch : BaseEntity, IBranchOwned
{
    public int TenantId { get; set; }
    public int BranchId { get; set; }
    public int ProductId { get; set; }
}

public enum ShopOrderStatus { Placed, Confirmed, Ready, Completed, Cancelled }

/// <summary>An order placed online for collection and payment at the branch.</summary>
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
    public DateTime? ReservedUntilUtc { get; set; }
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

public class SavedProduct : BaseEntity, ITenantOwned
{
    public int TenantId { get; set; }
    public int CustomerId { get; set; }
    public int ProductId { get; set; }
}

public class SavedStylist : BaseEntity, ITenantOwned
{
    public int TenantId { get; set; }
    public int CustomerId { get; set; }
    public int EmployeeId { get; set; }
}
