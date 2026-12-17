using System.Text.Json.Serialization;
using SalonMitra.Domain.Enums;
using SalonMitra.Domain.Interfaces;

namespace SalonMitra.Domain.Entities;

public class Employee : BaseEntity, IBranchOwned
{
    public int TenantId { get; set; }
    public int BranchId { get; set; }
    public Branch? Branch { get; set; }
    public string FullName { get; set; } = "";
    public string? Mobile { get; set; }
    public string Designation { get; set; } = "";
    public decimal CommissionPercent { get; set; }
    public TimeOnly? ShiftStart { get; set; }
    public TimeOnly? ShiftEnd { get; set; }
    public DayOfWeek? WeeklyOff { get; set; }
    public SalaryKind SalaryKind { get; set; }
    public decimal SalaryAmount { get; set; }
    public decimal Allowance { get; set; }
    public decimal MonthlyTarget { get; set; }
    public decimal TargetIncentive { get; set; }
    public string? UserId { get; set; }
    public bool IsActive { get; set; } = true;
    public string Code { get; set; } = "";
    public string? Email { get; set; }
    public DateOnly? JoinedOn { get; set; }
    public DateOnly? LeftOn { get; set; }
    public string? Address { get; set; }
    public string? EmergencyContact { get; set; }
    public string? Skills { get; set; }
    public int? PhotoFileId { get; set; }
    public int? ShiftId { get; set; }
    public bool PublishStylistProfile { get; set; }
    public string? StylistDisplayName { get; set; }
    public string? StylistSpecializations { get; set; }
    public int? StylistExperienceYears { get; set; }
    /// <summary>Comma-separated service ids this person performs; empty means all.</summary>
    public string EligibleServices { get; set; } = "";

    public bool CanPerform(IEnumerable<int> serviceIds)
    {
        if (EligibleServices.Length == 0) return true;
        var mine = EligibleServices.Split(',', StringSplitOptions.RemoveEmptyEntries);
        return serviceIds.All(id => mine.Contains(id.ToString()));
    }
}

public class Attendance : BaseEntity, IBranchOwned
{
    public int TenantId { get; set; }
    public int BranchId { get; set; }
    public int EmployeeId { get; set; }
    public DateOnly Date { get; set; }
    public DateTime CheckInUtc { get; set; }
    public DateTime? CheckOutUtc { get; set; }
    public DateTime? BreakStartUtc { get; set; }
    public int BreakMinutes { get; set; }
    public int LateMinutes { get; set; }
    public int EarlyMinutes { get; set; }
    public int OvertimeMinutes { get; set; }
    public AttendanceStatus Status { get; set; }
    public string? Note { get; set; }
}

public class Customer : BaseEntity, ITenantOwned, ISoftDelete
{
    public bool IsDeleted { get; set; }
    public int TenantId { get; set; }
    public string FullName { get; set; } = "";
    public string Mobile { get; set; } = "";
    public string? Email { get; set; }
    public DateOnly? DateOfBirth { get; set; }
    public string? Notes { get; set; }
    public bool MarketingOptIn { get; set; }
    public int LoyaltyPoints { get; set; }
    public string? Gender { get; set; }
    public DateOnly? Anniversary { get; set; }
    public string? Address { get; set; }
    public string? AllergyNotes { get; set; }
    /// <summary>Seen by the salon owner only.</summary>
    public string? PrivateNotes { get; set; }
    public string? Tags { get; set; }
    public string? GroupName { get; set; }
    public int? PhotoFileId { get; set; }
    public int? ReferredById { get; set; }
    /// <summary>Shared with friends; the friend types it when joining.</summary>
    public string? ReferralCode { get; set; }
    public bool NoSms { get; set; }
    public bool NoWhatsApp { get; set; }
    public bool AiWhatsAppOptIn { get; set; }
    public bool NoEmail { get; set; }
    /// <summary>The most this customer may owe at once; empty means no limit.</summary>
    public decimal? CreditLimit { get; set; }

    // Online booking account. Never exported.
    [JsonIgnore] public string? PasswordHash { get; set; }
    [JsonIgnore] public Guid? PortalSessionStamp { get; set; }
    [JsonIgnore] public string? VerifiedEmail { get; set; }
    [JsonIgnore] public DateTime? EmailVerificationSentUtc { get; set; }
    public DateTime? DeletionRequestedUtc { get; set; }
    public bool PortalVerified { get; set; }
    [JsonIgnore] public int FailedLogins { get; set; }
    [JsonIgnore] public DateTime? LockedUntilUtc { get; set; }
    [JsonIgnore] public string? OtpHash { get; set; }
    [JsonIgnore] public DateTime? OtpExpiresUtc { get; set; }
    [JsonIgnore] public int OtpAttempts { get; set; }
}

public class CustomerSession : BaseEntity, ITenantOwned
{
    public int TenantId { get; set; }
    public int CustomerId { get; set; }
    public Guid Key { get; set; }
    [JsonIgnore] public string SecurityStamp { get; set; } = "";
    public string Device { get; set; } = "";
    public DateTime SignedInUtc { get; set; }
    public DateTime ExpiresUtc { get; set; }
    public DateTime? RevokedUtc { get; set; }
}

public class SalonService : BaseEntity, ITenantOwned, ISoftDelete
{
    public bool IsDeleted { get; set; }
    public int TenantId { get; set; }
    public string Name { get; set; } = "";
    public string Category { get; set; } = "";
    public int DurationMinutes { get; set; }
    public decimal Price { get; set; }
    public decimal GstPercent { get; set; }
    public bool IsActive { get; set; } = true;
    /// <summary>Days after which customers are nudged to come back; empty to learn it from their own visits.</summary>
    public int? RebookAfterDays { get; set; }
    public bool IsFeatured { get; set; }
    public string? Description { get; set; }
    public string Gender { get; set; } = "Unisex";
    public int? PhotoFileId { get; set; }
    public decimal DiscountPercent { get; set; }
    /// <summary>Extra loyalty points each time the service is billed.</summary>
    public int BonusPoints { get; set; }
    /// <summary>Comma-separated ids of the services a combo is made of.</summary>
    public string ComboServiceIds { get; set; } = "";
}

/// <summary>What one branch does differently for a service: its own price, or not offered there.</summary>
public class ServiceBranch : BaseEntity, IBranchOwned
{
    public int TenantId { get; set; }
    public int BranchId { get; set; }
    public int ServiceId { get; set; }
    public decimal? Price { get; set; }
    public bool Available { get; set; } = true;
}

/// <summary>Master list for service, product and expense categories.</summary>
public class Category : BaseEntity, ITenantOwned
{
    public int TenantId { get; set; }
    public string Kind { get; set; } = "";
    public string Name { get; set; } = "";
}

public class Product : BaseEntity, ITenantOwned, ISoftDelete
{
    public bool IsDeleted { get; set; }
    public int TenantId { get; set; }
    public string Name { get; set; } = "";
    public string Sku { get; set; } = "";
    public string? Barcode { get; set; }
    public decimal PurchasePrice { get; set; }
    public decimal SellingPrice { get; set; }
    public decimal GstPercent { get; set; }
    public decimal MinimumStock { get; set; }
    /// <summary>Shown on the customer shop, at the branches chosen in ProductBranch.</summary>
    public bool ShowOnline { get; set; }
    public bool IsFeatured { get; set; }
    public string? Description { get; set; }
    public string Unit { get; set; } = "piece";
    /// <summary>How many units one stocked item holds, e.g. 250 for a 250 ml bottle.</summary>
    public decimal ContentPerUnit { get; set; } = 1;
    public bool IsActive { get; set; } = true;
    public string? Category { get; set; }
    public decimal MaximumStock { get; set; }
    public int? PhotoFileId { get; set; }
}

public class BranchStock : BaseEntity, IBranchOwned
{
    public int TenantId { get; set; }
    public int BranchId { get; set; }
    public int ProductId { get; set; }
    public Product? Product { get; set; }
    public decimal Quantity { get; set; }
}

public class StockMovement : BaseEntity, IBranchOwned
{
    public int TenantId { get; set; }
    public int BranchId { get; set; }
    public int ProductId { get; set; }
    public StockMovementType Type { get; set; }
    /// <summary>Signed: negative takes stock out.</summary>
    public decimal Quantity { get; set; }
    public string? Reference { get; set; }
    public int? ServiceId { get; set; }
    public int? EmployeeId { get; set; }
}

public class Appointment : BaseEntity, IBranchOwned
{
    public int TenantId { get; set; }
    public int BranchId { get; set; }
    public Branch? Branch { get; set; }
    public int CustomerId { get; set; }
    public Customer? Customer { get; set; }
    public int EmployeeId { get; set; }
    public Employee? Employee { get; set; }
    public DateTime StartUtc { get; set; }
    public DateTime EndUtc { get; set; }
    public AppointmentStatus Status { get; set; }
    public string? Notes { get; set; }
    public bool BookedOnline { get; set; }
    /// <summary>Came in without an appointment and joined the waiting queue.</summary>
    public bool IsWalkIn { get; set; }
    public decimal AdvancePaid { get; set; }
    public List<AppointmentItem> Items { get; set; } = [];
}

public class AppointmentItem : BaseEntity, ITenantOwned
{
    public int TenantId { get; set; }
    public int AppointmentId { get; set; }
    public int ServiceId { get; set; }
    public SalonService? Service { get; set; }
}

public class Invoice : BaseEntity, IBranchOwned
{
    public int TenantId { get; set; }
    public int BranchId { get; set; }
    public Branch? Branch { get; set; }
    public int? CustomerId { get; set; }
    public Customer? Customer { get; set; }
    public int? AppointmentId { get; set; }
    public int Sequence { get; set; }
    public string Number { get; set; } = "";
    /// <summary>Stops the same bill being saved twice.</summary>
    public Guid RequestId { get; set; }
    public InvoiceStatus Status { get; set; }
    public decimal SubTotal { get; set; }
    public decimal Discount { get; set; }
    public decimal Taxable { get; set; }
    public decimal Cgst { get; set; }
    public decimal Sgst { get; set; }
    public decimal Total { get; set; }
    public decimal Paid { get; set; }
    public int PointsEarned { get; set; }
    public int PointsRedeemed { get; set; }
    public string? CouponCode { get; set; }
    public DateTime? RefundedUtc { get; set; }
    public List<InvoiceLine> Lines { get; set; } = [];
    public List<Payment> Payments { get; set; } = [];
    public decimal Balance => Total - Credited - Paid;
    /// <summary>Taken off by credit notes.</summary>
    public decimal Credited { get; set; }
    public decimal CreditedTaxable { get; set; }
    public decimal Igst { get; set; }
    /// <summary>Lets the customer open their own bill from a shared link.</summary>
    public Guid ShareToken { get; set; }
}

public class InvoiceLine : BaseEntity, ITenantOwned
{
    public int TenantId { get; set; }
    public int InvoiceId { get; set; }
    public ItemKind Kind { get; set; }
    public int ItemId { get; set; }
    public string Description { get; set; } = "";
    public int? EmployeeId { get; set; }
    public decimal Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal Discount { get; set; }
    public decimal GstPercent { get; set; }
    public decimal Taxable { get; set; }
    public decimal Tax { get; set; }
    public decimal Total { get; set; }
    public decimal Commission { get; set; }
    public int? PayslipId { get; set; }
    public int? MembershipId { get; set; }
    public int SessionsUsed { get; set; }
    public int? ReversedPayslipId { get; set; }
    public decimal CreditedQuantity { get; set; }
    public decimal CreditedTaxable { get; set; }
    public decimal CreditedTax { get; set; }
}

public class Payment : BaseEntity, ITenantOwned
{
    public int TenantId { get; set; }
    public int InvoiceId { get; set; }
    public PaymentMode Mode { get; set; }
    /// <summary>Negative for money returned.</summary>
    public decimal Amount { get; set; }
    public string? Reference { get; set; }
}
