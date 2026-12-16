using SalonMitra.Domain.Enums;
using SalonMitra.Domain.Interfaces;

namespace SalonMitra.Domain.Entities;

public enum WalletKind { TopUp, Spent, Refund, GiftCardAdded, Adjustment }
public enum GiftCardKind { Issued, Redeemed, Restored, MovedToWallet, Cancelled }

/// <summary>Money a customer has paid in advance. The balance is the sum of the entries; spending is always an entry, never an edit.</summary>
public class WalletEntry : BaseEntity, ITenantOwned
{
    public int TenantId { get; set; }
    public int CustomerId { get; set; }
    public Customer? Customer { get; set; }
    /// <summary>Positive adds, negative spends.</summary>
    public decimal Amount { get; set; }
    public WalletKind Kind { get; set; }
    /// <summary>How the customer paid, for a top-up.</summary>
    public PaymentMode? Mode { get; set; }
    public int? BranchId { get; set; }
    public int? InvoiceId { get; set; }
    public int? GiftCardId { get; set; }
    public string? Note { get; set; }
}

/// <summary>A prepaid card the salon sells. The balance is a debt of the salon until it is spent, so it is not revenue yet.</summary>
public class GiftCard : BaseEntity, ITenantOwned
{
    public int TenantId { get; set; }
    public string Code { get; set; } = "";
    public decimal InitialValue { get; set; }
    public decimal Balance { get; set; }
    public string? RecipientName { get; set; }
    public string? RecipientMobile { get; set; }
    public int? BoughtByCustomerId { get; set; }
    public int? BranchId { get; set; }
    /// <summary>How the buyer paid.</summary>
    public PaymentMode SoldMode { get; set; }
    public DateOnly? ExpiresOn { get; set; }
    public bool IsCancelled { get; set; }
    public string? Note { get; set; }
    public List<GiftCardEntry> Entries { get; set; } = [];
}

public class GiftCardEntry : BaseEntity, ITenantOwned
{
    public int TenantId { get; set; }
    public int GiftCardId { get; set; }
    public GiftCard? GiftCard { get; set; }
    public decimal Amount { get; set; }
    public GiftCardKind Kind { get; set; }
    public int? InvoiceId { get; set; }
    public string? Note { get; set; }
}
