using SalonMitra.Domain.Enums;

namespace SalonMitra.Domain.Entities;

/// <summary>What the platform charges a salon. Written by the platform and, for its own salon, by the owner's checkout.</summary>
public class SubscriptionInvoice : BaseEntity
{
    public int TenantId { get; set; }
    public int PlanId { get; set; }
    public SubscriptionPlan? Plan { get; set; }
    public int? SubscriptionId { get; set; }
    public SubscriptionChange Kind { get; set; }
    public decimal Price { get; set; }
    /// <summary>Unused value of the old plan, taken off on an upgrade.</summary>
    public decimal Credit { get; set; }
    public decimal Discount { get; set; }
    public decimal Tax { get; set; }
    public decimal Total { get; set; }
    public string? CouponCode { get; set; }
    public InvoicePaymentStatus Status { get; set; }
    public string? PaidBy { get; set; }
    public DateTime? PaidUtc { get; set; }
    public string? Reference { get; set; }
}

public class SubscriptionCoupon : BaseEntity
{
    public string Code { get; set; } = "";
    public decimal Percent { get; set; }
    public decimal Amount { get; set; }
    public DateOnly ValidFrom { get; set; }
    public DateOnly ValidTo { get; set; }
    public int? MaxUses { get; set; }
    public int Used { get; set; }
    public bool IsActive { get; set; } = true;
}

/// <summary>One attempt to collect money online. It is completed once, however many times the gateway reports it.</summary>
public class PaymentOrder : BaseEntity
{
    public int TenantId { get; set; }
    public PaymentPurpose Purpose { get; set; }
    public int ReferenceId { get; set; }
    public int? CustomerId { get; set; }
    public decimal Amount { get; set; }
    public string ProviderOrderId { get; set; } = "";
    public string? ProviderPaymentId { get; set; }
    public GatewayStatus Status { get; set; }
    public string? Note { get; set; }
}

public class PaymentLog
{
    public long Id { get; set; }
    /// <summary>The gateway's event id; unique, so a repeated webhook is ignored.</summary>
    public string EventId { get; set; } = "";
    public string Event { get; set; } = "";
    public string? ProviderOrderId { get; set; }
    public DateTime CreatedDate { get; set; }
}

public class PlatformSetting
{
    public string Id { get; set; } = "";
    public string Value { get; set; } = "";
}
