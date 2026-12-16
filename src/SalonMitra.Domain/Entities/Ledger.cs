using SalonMitra.Domain.Enums;
using SalonMitra.Domain.Interfaces;

namespace SalonMitra.Domain.Entities;

public enum LedgerKind { OpeningDue, OpeningPayment, Adjustment, Reversal, Fee }

/// <summary>
/// What a customer owed (or paid) that is not an invoice in this system: dues carried over from a paper khata,
/// money received against them, and corrections. Bills, their payments and credit notes are read from the invoices
/// themselves, so the same rupee is never recorded twice.
/// </summary>
public class CustomerLedgerEntry : BaseEntity, ITenantOwned
{
    public int TenantId { get; set; }
    public int CustomerId { get; set; }
    public Customer? Customer { get; set; }
    public DateOnly EntryDate { get; set; }
    public LedgerKind Kind { get; set; }
    /// <summary>The customer owes more.</summary>
    public decimal Debit { get; set; }
    /// <summary>The customer paid or was forgiven.</summary>
    public decimal Credit { get; set; }
    public PaymentMode? Mode { get; set; }
    public string? Reference { get; set; }
    public string? Note { get; set; }
    public int? KhataRowId { get; set; }
    public int? ReversesEntryId { get; set; }
}

public enum KhataStatus { Draft, Posted, Undone }
public enum KhataRowStatus { Pending, Posted, Skipped }

/// <summary>A page of the old paper khata (a photo or a spreadsheet) waiting to be checked and posted.</summary>
public class KhataPage : BaseEntity, ITenantOwned
{
    public int TenantId { get; set; }
    public string Label { get; set; } = "";
    public int? FileId { get; set; }
    /// <summary>Photo, Excel or Manual.</summary>
    public string Source { get; set; } = "Photo";
    public string? Engine { get; set; }
    public string? RawText { get; set; }
    public string? Note { get; set; }
    public KhataStatus Status { get; set; }
    public DateTime? PostedUtc { get; set; }
    public List<KhataRow> Rows { get; set; } = [];
}

/// <summary>One line of a khata page, as read and then as corrected by a person.</summary>
public class KhataRow : BaseEntity, ITenantOwned
{
    public int TenantId { get; set; }
    public int KhataPageId { get; set; }
    public int LineNo { get; set; }
    public string? RawText { get; set; }
    public string Name { get; set; } = "";
    public string? Mobile { get; set; }
    public DateOnly? EntryDate { get; set; }
    public decimal Amount { get; set; }
    /// <summary>Money received from the customer, as opposed to money they owe.</summary>
    public bool IsPayment { get; set; }
    /// <summary>0 to 100: how sure the reader and the checks are about this line.</summary>
    public int Confidence { get; set; }
    public int? CustomerId { get; set; }
    public KhataRowStatus Status { get; set; }
    public int? LedgerEntryId { get; set; }
}
