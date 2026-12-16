using SalonMitra.Domain.Enums;
using SalonMitra.Domain.Interfaces;

namespace SalonMitra.Domain.Entities;

public class Holiday : BaseEntity, ITenantOwned
{
    public int TenantId { get; set; }
    public DateOnly Date { get; set; }
    public string Name { get; set; } = "";
    /// <summary>Null closes every branch.</summary>
    public int? BranchId { get; set; }
}

public class LeaveRequest : BaseEntity, IBranchOwned
{
    public int TenantId { get; set; }
    public int BranchId { get; set; }
    public int EmployeeId { get; set; }
    public Employee? Employee { get; set; }
    public LeaveType Type { get; set; }
    public DateOnly From { get; set; }
    public DateOnly To { get; set; }
    public decimal Days { get; set; }
    public string? Reason { get; set; }
    public LeaveStatus Status { get; set; }
}

public class SalaryAdvance : BaseEntity, IBranchOwned
{
    public int TenantId { get; set; }
    public int BranchId { get; set; }
    public int EmployeeId { get; set; }
    public Employee? Employee { get; set; }
    public DateOnly Date { get; set; }
    public decimal Amount { get; set; }
    public decimal Recovered { get; set; }
}

public class Payslip : BaseEntity, IBranchOwned
{
    public int TenantId { get; set; }
    public int BranchId { get; set; }
    public int EmployeeId { get; set; }
    public Employee? Employee { get; set; }
    public int Year { get; set; }
    public int Month { get; set; }
    public decimal DaysPresent { get; set; }
    public decimal PaidLeaveDays { get; set; }
    public decimal UnpaidLeaveDays { get; set; }
    public decimal HoursWorked { get; set; }
    public decimal Basic { get; set; }
    public decimal Allowance { get; set; }
    public decimal Overtime { get; set; }
    public decimal Commission { get; set; }
    public decimal Incentive { get; set; }
    public decimal Bonus { get; set; }
    public decimal LeaveDeduction { get; set; }
    public decimal OtherDeduction { get; set; }
    public decimal AdvanceRecovery { get; set; }
    public decimal Net { get; set; }
    public PayslipStatus Status { get; set; }
    public DateOnly? PaidOn { get; set; }
    public PaymentMode? PaidMode { get; set; }
}
