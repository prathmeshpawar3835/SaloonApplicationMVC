using SalonMitra.Domain.Enums;
using SalonMitra.Domain.Interfaces;

namespace SalonMitra.Domain.Entities;

public abstract class BaseEntity
{
    public int Id { get; set; }
    public DateTime CreatedDate { get; set; }
    public string? CreatedBy { get; set; }
    public DateTime? ModifiedDate { get; set; }
    public string? ModifiedBy { get; set; }
}

public class Tenant : BaseEntity
{
    public string Name { get; set; } = "";
    public string Slug { get; set; } = "";
    public string Code { get; set; } = "";
    /// <summary>Set by the owner to let the platform team look at the account until then.</summary>
    public DateTime? SupportAccessUntilUtc { get; set; }
    public string? GstNumber { get; set; }
    public TenantStatus Status { get; set; }
    public bool PricesIncludeTax { get; set; }
    public string TimeZoneId { get; set; } = "Asia/Kolkata";
    public string Currency { get; set; } = "INR";
    public string Language { get; set; } = "en";
    public string DateFormat { get; set; } = "dd MMM yyyy";
    public string TimeFormat { get; set; } = "hh:mm tt";
    public int FinancialYearStartMonth { get; set; } = 4;
    public string InvoicePrefix { get; set; } = "INV";
    /// <summary>Adds the financial year to invoice numbers, e.g. INV/26-27/000001.</summary>
    public bool InvoiceYearInNumber { get; set; }
    public string InvoiceTemplate { get; set; } = "a4";
    public string PaymentMethods { get; set; } = "Cash,Upi,Card,BankTransfer";
    public bool AutoRenew { get; set; }
    public bool NotifyLowStock { get; set; } = true;
    public bool NotifyLeave { get; set; } = true;
    public bool NotifyBooking { get; set; } = true;
    public bool SendAppointmentReminders { get; set; } = true;
    public bool SendGreetings { get; set; }
    public decimal PointsPer100 { get; set; } = 1;
    /// <summary>Zero means points never expire.</summary>
    public int PointExpiryMonths { get; set; }
    public int BirthdayPoints { get; set; }
    public int ReferralPoints { get; set; }
    public int ReferredPoints { get; set; }
    public string? Address { get; set; }
    public string? Phone { get; set; }
    public string? Email { get; set; }
    public string? About { get; set; }
    public string? InvoiceFooter { get; set; }
    public string? CancellationPolicy { get; set; }
    public string? PrivacyPolicy { get; set; }
    public bool OnlineBookingEnabled { get; set; } = true;
    public int BookingDaysAhead { get; set; } = 30;
    public int CancelNoticeHours { get; set; } = 2;
    /// <summary>Advance asked when booking online; zero for none. Needs the payment gateway.</summary>
    public decimal BookingAdvance { get; set; }
    /// <summary>Charged when a customer does not come; zero switches it off.</summary>
    public decimal NoShowFee { get; set; }
    /// <summary>Send every customer a rating link after a completed visit.</summary>
    public bool AutoReviewRequests { get; set; }
    /// <summary>Message customers who are due back, once a day, if they agreed to marketing.</summary>
    public bool AutoRebookPrompts { get; set; }
    /// <summary>Send one "we miss you" message when a customer who opted in has not visited for <see cref="WinBackDays"/> days.</summary>
    public bool AutoWinBack { get; set; }
    public int WinBackDays { get; set; } = 90;
    /// <summary>Show the salon on the public Discover page.</summary>
    public bool ListInDirectory { get; set; }
    /// <summary>Opens the customer shop at /shop/{slug}. Off until the owner switches it on.</summary>
    public bool ShopEnabled { get; set; }
    public string? City { get; set; }
    /// <summary>Where happy customers are invited to post a public review.</summary>
    public string? GoogleReviewUrl { get; set; }
    /// <summary>Also charge the fee when staff cancel a booking inside the notice period.</summary>
    public bool ChargeLateCancel { get; set; }
    public int CasualLeaveDays { get; set; } = 12;
    public int SickLeaveDays { get; set; } = 6;
    public int PaidLeaveDays { get; set; } = 15;
    public decimal OvertimeHourlyRate { get; set; }
    /// <summary>Rupees one loyalty point is worth; zero switches redemption off.</summary>
    public decimal PointValue { get; set; } = 1;
    public int MinimumRedeemPoints { get; set; } = 50;
}

public class SubscriptionPlan : BaseEntity
{
    public string Name { get; set; } = "";
    public string Code { get; set; } = "";
    public string? Description { get; set; }
    public decimal Price { get; set; }
    public decimal TaxPercent { get; set; }
    /// <summary>Null means lifetime.</summary>
    public int? ValidityDays { get; set; }
    public int TrialDays { get; set; }
    public int GraceDays { get; set; }
    /// <summary>Null means unlimited.</summary>
    public int? MaxBranches { get; set; }
    public int? MaxStaff { get; set; }
    public int? MaxCustomers { get; set; }
    /// <summary>Appointments in one calendar month. Null means unlimited.</summary>
    public int? MaxAppointments { get; set; }
    public int? MaxStorageMb { get; set; }
    public string Currency { get; set; } = "INR";
    public BillingCycle Cycle { get; set; }
    public bool IsActive { get; set; } = true;
    public bool IsRecommended { get; set; }
    public int DisplayOrder { get; set; }
    /// <summary>Comma separated feature keys.</summary>
    public string Features { get; set; } = "";
}

/// <summary>Immutable history: a renewal or plan change adds a row. Limits are copied so later plan edits do not change sold terms.</summary>
public class TenantSubscription : BaseEntity
{
    public int TenantId { get; set; }
    public int PlanId { get; set; }
    public SubscriptionPlan? Plan { get; set; }
    public DateOnly StartsOn { get; set; }
    public DateOnly? EndsOn { get; set; }
    public int GraceDays { get; set; }
    public decimal Amount { get; set; }
    public decimal TaxAmount { get; set; }
    public bool IsTrial { get; set; }
    /// <summary>Set when the salon asks not to continue; access runs to the end date.</summary>
    public DateOnly? CancelledOn { get; set; }
    public int? MaxBranches { get; set; }
    public int? MaxStaff { get; set; }
    public int? MaxCustomers { get; set; }
    public int? MaxAppointments { get; set; }
    public int? MaxStorageMb { get; set; }
    public string Features { get; set; } = "";
}

/// <summary>TenantId null is the platform default theme.</summary>
public class ThemeSetting : BaseEntity
{
    public int? TenantId { get; set; }
    public string BrandName { get; set; } = "SalonMitra";
    public string PrimaryColor { get; set; } = "#A78BFA";
    public string SidebarColor { get; set; } = "#2A1A58";
    public string BackgroundColor { get; set; } = "#FAF8F5";
    public string TextColor { get; set; } = "#2B2A33";
    public string FontFamily { get; set; } = "Plus Jakarta Sans";
    public int BorderRadius { get; set; } = 14;
    public string Mode { get; set; } = "light";
    public string SecondaryColor { get; set; } = "#5B3FA8";
    public string AccentColor { get; set; } = "#16836B";
    public string HeaderColor { get; set; } = "#FFFFFF";
    public string ButtonColor { get; set; } = "#5B3FA8";
    public string ButtonTextColor { get; set; } = "#FFFFFF";
    public int FontSize { get; set; } = 15;
    public int? LogoFileId { get; set; }
    public int? FaviconFileId { get; set; }
    public string? LoginMessage { get; set; }
}

public class AuditLog
{
    public long Id { get; set; }
    public int? TenantId { get; set; }
    public int? BranchId { get; set; }
    public string? Entity { get; set; }
    public string? EntityId { get; set; }
    /// <summary>Old and new values of the fields that changed.</summary>
    public string? Changes { get; set; }
    public DateTime CreatedDate { get; set; }
    public string? UserName { get; set; }
    public string Action { get; set; } = "";
    public string? Details { get; set; }
}

public class Branch : BaseEntity, ITenantOwned
{
    public int TenantId { get; set; }
    public string Name { get; set; } = "";
    public string? Address { get; set; }
    public string? Phone { get; set; }
    public TimeOnly OpensAt { get; set; } = new(9, 0);
    public TimeOnly ClosesAt { get; set; } = new(21, 0);
    public bool IsActive { get; set; } = true;
    public string? Email { get; set; }
    public int? ManagerId { get; set; }
    /// <summary>Where the branch is, for the customer site's nearest-branch list. Entered by the owner; never guessed.</summary>
    public double? Latitude { get; set; }
    public double? Longitude { get; set; }
    public string? City { get; set; }
    public string? Area { get; set; }
}
