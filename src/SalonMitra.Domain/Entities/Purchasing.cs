using SalonMitra.Domain.Enums;
using SalonMitra.Domain.Interfaces;

namespace SalonMitra.Domain.Entities;

public class Supplier : BaseEntity, ITenantOwned, ISoftDelete
{
    public bool IsDeleted { get; set; }
    public int TenantId { get; set; }
    public string Name { get; set; } = "";
    public string? Phone { get; set; }
    public string? Email { get; set; }
    public string? GstNumber { get; set; }
    public string? Address { get; set; }
    public bool IsActive { get; set; } = true;
}

/// <summary>One record from order to goods receipt to supplier bill, so stock can only be posted once.</summary>
public class Purchase : BaseEntity, IBranchOwned
{
    public int TenantId { get; set; }
    public int BranchId { get; set; }
    public Branch? Branch { get; set; }
    public int SupplierId { get; set; }
    public Supplier? Supplier { get; set; }
    public string? BillNumber { get; set; }
    public DateOnly Date { get; set; }
    public PurchaseStatus Status { get; set; }
    public decimal SubTotal { get; set; }
    public decimal Discount { get; set; }
    public decimal Tax { get; set; }
    public decimal Total { get; set; }
    public decimal Returned { get; set; }
    public decimal Paid { get; set; }
    public List<PurchaseLine> Lines { get; set; } = [];
    public decimal Balance => Status == PurchaseStatus.Received ? Total - Returned - Paid : 0;
}

public class PurchaseLine : BaseEntity, ITenantOwned
{
    public int TenantId { get; set; }
    public int PurchaseId { get; set; }
    public int ProductId { get; set; }
    public Product? Product { get; set; }
    public decimal Quantity { get; set; }
    public decimal UnitCost { get; set; }
    public decimal GstPercent { get; set; }
    public decimal Total { get; set; }
    public decimal ReturnedQuantity { get; set; }
    public string? BatchNumber { get; set; }
    public DateOnly? ExpiryDate { get; set; }
}

public class SupplierPayment : BaseEntity, ITenantOwned
{
    public int TenantId { get; set; }
    public int SupplierId { get; set; }
    public int PurchaseId { get; set; }
    public PaymentMode Mode { get; set; }
    public decimal Amount { get; set; }
    public string? Reference { get; set; }
}

/// <summary>How much of a product one service normally uses, in the product's own unit (ml, gram...).</summary>
public class ServiceMaterial : BaseEntity, ITenantOwned
{
    public int TenantId { get; set; }
    public int ServiceId { get; set; }
    public int ProductId { get; set; }
    public Product? Product { get; set; }
    public decimal Amount { get; set; }
}
