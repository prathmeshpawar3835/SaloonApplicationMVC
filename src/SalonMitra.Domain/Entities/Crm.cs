using SalonMitra.Domain.Interfaces;

namespace SalonMitra.Domain.Entities;

public class CustomerFeedback : BaseEntity, ITenantOwned
{
    public int TenantId { get; set; }
    public int CustomerId { get; set; }
    public int? Rating { get; set; }
    public string Text { get; set; } = "";
}

/// <summary>Every change to a customer's points balance.</summary>
public class LoyaltyTransaction : BaseEntity, ITenantOwned
{
    public int TenantId { get; set; }
    public int CustomerId { get; set; }
    public Customer? Customer { get; set; }
    public int Points { get; set; }
    public string Reason { get; set; } = "";
    public int? InvoiceId { get; set; }
}

public class MessageTemplate : BaseEntity, ITenantOwned
{
    public int TenantId { get; set; }
    public string Name { get; set; } = "";
    public string Body { get; set; } = "";
}
