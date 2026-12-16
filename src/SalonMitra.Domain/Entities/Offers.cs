using SalonMitra.Domain.Enums;
using SalonMitra.Domain.Interfaces;

namespace SalonMitra.Domain.Entities;

/// <summary>With a service: a package of sessions (null = unlimited). Without: a percentage off all services.</summary>
public class MembershipPlan : BaseEntity, ITenantOwned, ISoftDelete
{
    public bool IsDeleted { get; set; }
    public int TenantId { get; set; }
    public string Name { get; set; } = "";
    public decimal Price { get; set; }
    public decimal GstPercent { get; set; }
    public int ValidityDays { get; set; }
    public int? ServiceId { get; set; }
    public int? Sessions { get; set; }
    public decimal DiscountPercent { get; set; }
    public bool IsActive { get; set; } = true;
}

public class CustomerMembership : BaseEntity, ITenantOwned
{
    public int TenantId { get; set; }
    public int CustomerId { get; set; }
    public Customer? Customer { get; set; }
    public int PlanId { get; set; }
    public MembershipPlan? Plan { get; set; }
    public int InvoiceId { get; set; }
    public DateOnly StartsOn { get; set; }
    public DateOnly EndsOn { get; set; }
    public int? SessionsLeft { get; set; }
    public MembershipStatus Status { get; set; }
    public DateOnly? FrozenOn { get; set; }
}

public class Coupon : BaseEntity, ITenantOwned
{
    public int TenantId { get; set; }
    public string Code { get; set; } = "";
    public decimal Percent { get; set; }
    public decimal Amount { get; set; }
    public decimal MinimumBill { get; set; }
    public DateOnly ValidFrom { get; set; }
    public DateOnly ValidTo { get; set; }
    public int? MaxUses { get; set; }
    public int Used { get; set; }
    public bool IsActive { get; set; } = true;
}

public class Expense : BaseEntity, IBranchOwned
{
    public int TenantId { get; set; }
    public int BranchId { get; set; }
    public Branch? Branch { get; set; }
    public DateOnly Date { get; set; }
    public string Category { get; set; } = "";
    public decimal Amount { get; set; }
    public PaymentMode Mode { get; set; }
    public string? Note { get; set; }
    public bool Monthly { get; set; }
    public ExpenseStatus Status { get; set; }
    public int? AttachmentFileId { get; set; }
}

public class CashDay : BaseEntity, IBranchOwned
{
    public int TenantId { get; set; }
    public int BranchId { get; set; }
    public DateOnly Date { get; set; }
    public decimal Opening { get; set; }
    public decimal? Expected { get; set; }
    public decimal? Counted { get; set; }
    public string? Note { get; set; }
}

/// <summary>Cash put in (positive) or taken out (negative) of the drawer outside sales and expenses.</summary>
public class CashEntry : BaseEntity, IBranchOwned
{
    public int TenantId { get; set; }
    public int BranchId { get; set; }
    public DateOnly Date { get; set; }
    public decimal Amount { get; set; }
    public string Reason { get; set; } = "";
}
