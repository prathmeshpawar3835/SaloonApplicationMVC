using SalonMitra.Domain.Interfaces;

namespace SalonMitra.Domain.Entities;

public enum ConsentStatus { Pending, Signed, Declined, Voided }

/// <summary>A form the salon asks customers to sign: terms to read and yes/no questions, for example allergies before a colour service.</summary>
public class ConsentTemplate : BaseEntity, ITenantOwned
{
    public int TenantId { get; set; }
    public string Title { get; set; } = "";
    public string Body { get; set; } = "";
    /// <summary>One question per line; the customer answers each Yes or No.</summary>
    public string Questions { get; set; } = "";
    public bool IsActive { get; set; } = true;
}

/// <summary>One form sent to or signed by one customer. The text is copied in, so later edits to the template never change what was signed.</summary>
public class ConsentRecord : BaseEntity, ITenantOwned
{
    public int TenantId { get; set; }
    public int CustomerId { get; set; }
    public Customer? Customer { get; set; }
    public int? TemplateId { get; set; }
    public string Title { get; set; } = "";
    public string Body { get; set; } = "";
    public string Questions { get; set; } = "";
    /// <summary>Yes/No for each question, in order, as "Y" or "N" separated by commas.</summary>
    public string? Answers { get; set; }
    public Guid Token { get; set; }
    public DateTime ExpiresUtc { get; set; }
    public ConsentStatus Status { get; set; }
    public string? SignedName { get; set; }
    public DateTime? SignedUtc { get; set; }
    public string? SignedFrom { get; set; }
    public string? Note { get; set; }
    public List<ConsentPhoto> Photos { get; set; } = [];
}

public class ConsentPhoto : BaseEntity, ITenantOwned
{
    public int TenantId { get; set; }
    public int ConsentRecordId { get; set; }
    public int FileId { get; set; }
    public string? Caption { get; set; }
}
