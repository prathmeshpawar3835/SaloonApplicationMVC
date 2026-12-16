using SalonMitra.Domain.Interfaces;

namespace SalonMitra.Domain.Entities;

/// <summary>A bill set aside at the counter. It reserves no stock or number.</summary>
public class HeldBill : BaseEntity, IBranchOwned
{
    public int TenantId { get; set; }
    public int BranchId { get; set; }
    public string Label { get; set; } = "";
    /// <summary>The billing form as entered; prices are worked out again when it is resumed.</summary>
    public string Payload { get; set; } = "";
}

/// <summary>Reverses part of a finalised invoice. The invoice itself is never rewritten.</summary>
public class CreditNote : BaseEntity, IBranchOwned
{
    public int TenantId { get; set; }
    public int BranchId { get; set; }
    public int InvoiceId { get; set; }
    public int Sequence { get; set; }
    public string Number { get; set; } = "";
    public string Reason { get; set; } = "";
    public decimal Taxable { get; set; }
    public decimal Tax { get; set; }
    public decimal Total { get; set; }
    /// <summary>Money handed back; the rest only reduces what was still owed.</summary>
    public decimal MoneyReturned { get; set; }
    public ICollection<CreditNoteLine> Lines { get; set; } = [];
}

public class CreditNoteLine : BaseEntity, ITenantOwned
{
    public int TenantId { get; set; }
    public int CreditNoteId { get; set; }
    public int InvoiceLineId { get; set; }
    public string Description { get; set; } = "";
    public decimal Quantity { get; set; }
    public decimal Total { get; set; }
}
