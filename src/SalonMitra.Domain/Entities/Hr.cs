using SalonMitra.Domain.Enums;
using SalonMitra.Domain.Interfaces;

namespace SalonMitra.Domain.Entities;

public class Shift : BaseEntity, ITenantOwned
{
    public int TenantId { get; set; }
    public string Name { get; set; } = "";
    public TimeOnly Start { get; set; }
    public TimeOnly End { get; set; }
    public int BreakMinutes { get; set; }
    public TimeOnly? BreakStartsAt { get; set; }
    /// <summary>Arriving within this many minutes of the start is not counted as late.</summary>
    public int GraceMinutes { get; set; }
}

/// <summary>Puts a staff member on a shift for a range of dates, over their usual one.</summary>
public class ShiftAssignment : BaseEntity, IBranchOwned
{
    public int TenantId { get; set; }
    public int BranchId { get; set; }
    public int EmployeeId { get; set; }
    public Employee? Employee { get; set; }
    public int ShiftId { get; set; }
    public Shift? Shift { get; set; }
    public DateOnly From { get; set; }
    public DateOnly To { get; set; }
}

/// <summary>Commission for a service or product. An empty staff or item means "any".</summary>
public class CommissionRule : BaseEntity, ITenantOwned
{
    public int TenantId { get; set; }
    public int? EmployeeId { get; set; }
    public ItemKind Kind { get; set; }
    public int? ItemId { get; set; }
    public decimal Percent { get; set; }
    /// <summary>Fixed rupees for each unit, added to the percentage.</summary>
    public decimal Amount { get; set; }
}

/// <summary>Extra commission on the month's revenue once it reaches a level; only the highest level reached applies.</summary>
public class CommissionSlab : BaseEntity, ITenantOwned
{
    public int TenantId { get; set; }
    public decimal MinRevenue { get; set; }
    public decimal Percent { get; set; }
}

public class StaffRole : BaseEntity, ITenantOwned
{
    public int TenantId { get; set; }
    public string Name { get; set; } = "";
    public string Permissions { get; set; } = "";
}

public class Review : BaseEntity, IBranchOwned
{
    public int TenantId { get; set; }
    public int BranchId { get; set; }
    public int CustomerId { get; set; }
    public Customer? Customer { get; set; }
    public int AppointmentId { get; set; }
    public int EmployeeId { get; set; }
    public Employee? Employee { get; set; }
    public int Rating { get; set; }
    public string? Comment { get; set; }
    public string? OwnerReply { get; set; }
    public DateTime? RepliedUtc { get; set; }
}
