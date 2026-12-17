namespace SalonMitra.Domain.Enums;

public enum TenantStatus { Active, Suspended, Inactive }
public enum AppointmentStatus { Pending, Confirmed, CheckedIn, Waiting, InProgress, Completed, Cancelled, NoShow }
public enum InvoiceStatus { Finalized, Refunded, Cancelled }
public enum PaymentMode { Cash, Upi, Card, BankTransfer, Online, Wallet, GiftCard }

public static class PaymentModes
{
    /// <summary>Modes that are real money going in or out. Wallet and gift card are stored value spent at the till.</summary>
    public static bool IsMoney(this PaymentMode mode) => mode is not (PaymentMode.Wallet or PaymentMode.GiftCard);
    public static readonly PaymentMode[] Money = [PaymentMode.Cash, PaymentMode.Upi, PaymentMode.Card, PaymentMode.BankTransfer, PaymentMode.Online];
}
public enum LeaveType { Casual, Sick, Paid, Unpaid }
public enum LeaveStatus { Pending, Approved, Rejected, Cancelled }
public enum PayslipStatus { Draft, Approved, Paid }
public enum SalaryKind { Monthly, Daily, Hourly, Attendance }
public enum TicketPriority { Low, Normal, High }
public enum TicketStatus { Open, InProgress, Resolved, Closed }
public enum MessageChannel { Email, WhatsApp, Sms }
public enum MessageStatus { Queued, Sent, Failed, NotConfigured, Suppressed }
public enum BillingCycle { Monthly, Quarterly, HalfYearly, Yearly, Lifetime, Custom }
public enum SubscriptionChange { New, Renewal, Upgrade, Downgrade, Trial }
public enum InvoicePaymentStatus { Pending, Paid, Failed, Cancelled }
public enum PaymentPurpose { Subscription, BookingAdvance, Invoice, Membership }
public enum GatewayStatus { Created, Paid, Failed, Cancelled, Refunded }
public enum AttendanceStatus { Pending, Approved, Rejected }
public enum ItemKind { Service, Product, Membership }
public enum MembershipStatus { Active, Frozen, Cancelled }
public enum StockMovementType { Opening, Adjustment, Sale, Refund, Purchase, PurchaseReturn, TransferOut, TransferIn, Consumption, Damaged, Expired, Wastage }
public enum ExpenseStatus { Approved, Pending, Rejected }
public enum PurchaseStatus { Ordered, Received, Cancelled }
