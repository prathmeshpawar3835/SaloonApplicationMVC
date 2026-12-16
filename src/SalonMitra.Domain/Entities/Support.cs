using SalonMitra.Domain.Enums;
using SalonMitra.Domain.Interfaces;

namespace SalonMitra.Domain.Entities;

/// <summary>Kinds a person can switch off for themselves.</summary>
public static class NotificationKinds
{
    public static readonly string[] All = ["Booking", "Leave", "Payroll", "Stock", "Payment", "Membership", "Support", "Customer", "Accounts", "Backup", "System"];
}

/// <summary>An alert for the platform team, not tied to a salon.</summary>
public class PlatformAlert : BaseEntity
{
    public string Kind { get; set; } = "System";
    public string Title { get; set; } = "";
    public string? Url { get; set; }
    public DateTime? ReadUtc { get; set; }
}

public class Notification : BaseEntity, ITenantOwned
{
    /// <summary>"Owner" is shown to the salon owner; "Staff" only to the one user named.</summary>
    public string Audience { get; set; } = "Owner";
    public string? UserId { get; set; }
    public string Kind { get; set; } = "System";
    public int TenantId { get; set; }
    public string Title { get; set; } = "";
    public string? Url { get; set; }
    public DateTime? ReadUtc { get; set; }
}

public class SupportTicket : BaseEntity, ITenantOwned
{
    public string? AssignedToId { get; set; }
    public string? AssignedToName { get; set; }
    public int TenantId { get; set; }
    public string Subject { get; set; } = "";
    public string Category { get; set; } = "";
    public TicketPriority Priority { get; set; }
    public TicketStatus Status { get; set; }
    public List<TicketReply> Replies { get; set; } = [];
}

public class TicketReply : BaseEntity, ITenantOwned
{
    public int TenantId { get; set; }
    public int SupportTicketId { get; set; }
    public string Body { get; set; } = "";
    public bool FromPlatform { get; set; }
}

public class Announcement : BaseEntity
{
    public string Title { get; set; } = "";
    public string Body { get; set; } = "";
    public DateOnly ShowUntil { get; set; }
}
