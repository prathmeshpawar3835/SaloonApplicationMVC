using SalonMitra.Domain.Interfaces;

namespace SalonMitra.Domain.Entities;

public class AiUsage : BaseEntity, ITenantOwned
{
    public int TenantId { get; set; }
    public int? CustomerId { get; set; }
    public DateOnly DayUtc { get; set; }
    public bool IsImage { get; set; }
}

public class AiWhatsAppMessage : BaseEntity, ITenantOwned
{
    public int TenantId { get; set; }
    public int CustomerId { get; set; }
    public string MessageKey { get; set; } = "";
    public string? ProtectedPayload { get; set; }
    public DateTime ExpiresUtc { get; set; }
}
