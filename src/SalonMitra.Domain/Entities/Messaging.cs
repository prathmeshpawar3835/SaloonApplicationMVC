using SalonMitra.Domain.Enums;
using SalonMitra.Domain.Interfaces;

namespace SalonMitra.Domain.Entities;

public class OutboxMessage : BaseEntity, ITenantOwned
{
    public int TenantId { get; set; }
    public int? CustomerId { get; set; }
    public bool RequiresMarketingConsent { get; set; }
    public MessageChannel Channel { get; set; }
    public string Recipient { get; set; } = "";
    public string? Subject { get; set; }
    public string Body { get; set; } = "";
    public MessageStatus Status { get; set; }
    public int Attempts { get; set; }
    public DateTime NextAttemptUtc { get; set; }
    public string? Error { get; set; }
    /// <summary>Stops an automatic reminder being queued twice.</summary>
    public string? DedupeKey { get; set; }
}
