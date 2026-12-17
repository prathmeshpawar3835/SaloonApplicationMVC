using SalonMitra.Domain.Interfaces;

namespace SalonMitra.Domain.Entities;

public enum QueueStatus { Waiting, Serving, Done, Cancelled, NoShow }

/// <summary>A walk-in customer's place in the day's queue at one branch. The number restarts every day.</summary>
public class QueueToken : BaseEntity, IBranchOwned
{
    public int TenantId { get; set; }
    public int BranchId { get; set; }
    public DateOnly Day { get; set; }
    public int Number { get; set; }
    /// <summary>Shown on the customer's own ticket page; hard to guess.</summary>
    public Guid PublicId { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = "";
    public string? Mobile { get; set; }
    public int? CustomerId { get; set; }
    public int? ServiceId { get; set; }
    public int? EmployeeId { get; set; }
    /// <summary>Elderly, pregnant or otherwise given priority by the desk. Served before the others.</summary>
    public bool Priority { get; set; }
    public QueueStatus Status { get; set; }
    public bool SelfJoined { get; set; }
    public DateTime? CalledUtc { get; set; }
    public DateTime? FinishedUtc { get; set; }
}
