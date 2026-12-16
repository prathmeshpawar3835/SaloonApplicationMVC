using SalonMitra.Domain.Interfaces;

namespace SalonMitra.Domain.Entities;

public enum WaitlistStatus { Waiting, Booked, Cancelled }

/// <summary>A customer who wants a service in a time window that is full, and is told when a slot opens.</summary>
public class WaitlistEntry : BaseEntity, IBranchOwned
{
    public int TenantId { get; set; }
    public int BranchId { get; set; }
    public int CustomerId { get; set; }
    public Customer? Customer { get; set; }
    public int ServiceId { get; set; }
    public SalonService? Service { get; set; }
    /// <summary>Only this person, or anyone when empty.</summary>
    public int? EmployeeId { get; set; }
    public Employee? Employee { get; set; }
    public DateOnly Date { get; set; }
    public TimeOnly FromTime { get; set; }
    public TimeOnly ToTime { get; set; }
    public string? Notes { get; set; }
    public WaitlistStatus Status { get; set; }
    public bool AddedOnline { get; set; }
    public int? AppointmentId { get; set; }
    /// <summary>Set when the salon was last told that a matching slot is free.</summary>
    public DateTime? NotifiedUtc { get; set; }
}

public enum NoShowFeeStatus { Charged, Waived }

/// <summary>A fee charged because a customer did not come, or cancelled too late. Records exactly where the money came from so it can be undone.</summary>
public class NoShowFee : BaseEntity, IBranchOwned
{
    public int TenantId { get; set; }
    public int BranchId { get; set; }
    public int AppointmentId { get; set; }
    public int CustomerId { get; set; }
    public Customer? Customer { get; set; }
    public string Reason { get; set; } = "";
    public decimal Amount { get; set; }
    /// <summary>Taken from the deposit paid for the booking.</summary>
    public decimal FromDeposit { get; set; }
    public decimal FromWallet { get; set; }
    /// <summary>Left unpaid; it is on the customer's ledger.</summary>
    public decimal Owed { get; set; }
    /// <summary>The deposit was bigger than the fee: this much went back to the wallet.</summary>
    public decimal DepositToWallet { get; set; }
    public int? LedgerEntryId { get; set; }
    public NoShowFeeStatus Status { get; set; }
    public string? WaivedNote { get; set; }
}

public enum ReviewRequestStatus { Pending, Rated, Skipped }

/// <summary>A request to rate a finished visit, sent as a link. One per appointment.</summary>
public class ReviewRequest : BaseEntity, ITenantOwned
{
    public int TenantId { get; set; }
    public int AppointmentId { get; set; }
    public int CustomerId { get; set; }
    public Guid Token { get; set; }
    public ReviewRequestStatus Status { get; set; }
    /// <summary>When the message with the link was put in the outbox. Empty when nothing is set up to send it.</summary>
    public DateTime? QueuedUtc { get; set; }
    public DateTime ExpiresUtc { get; set; }
}

/// <summary>A nudge to a customer who is due to come back. Kept so the same customer is not asked again too soon.</summary>
public class RebookPrompt : BaseEntity, ITenantOwned
{
    public int TenantId { get; set; }
    public int CustomerId { get; set; }
    public int ServiceId { get; set; }
    /// <summary>"Message" when it went into the outbox, "Manual" when staff said they contacted the customer.</summary>
    public string How { get; set; } = "Message";
}
