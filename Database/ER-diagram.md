# Entity relationship diagram

Generated from the entity classes in `src/SalonMitra.Domain/Entities`. A relation is drawn where a class has a `<Entity>Id` property. View it in any Mermaid viewer (GitHub renders it).

```mermaid
erDiagram
    Tenant ||--o{ SubscriptionInvoice : has
    Tenant ||--o{ PaymentOrder : has
    Customer ||--o{ PaymentOrder : has
    Tenant ||--o{ CustomerFeedback : has
    Customer ||--o{ CustomerFeedback : has
    Tenant ||--o{ LoyaltyTransaction : has
    Customer ||--o{ LedgerEntry : has
    KhataPage ||--o{ KhataRow : has
    Customer ||--o{ LoyaltyTransaction : has
    Invoice ||--o{ LoyaltyTransaction : has
    Tenant ||--o{ MessageTemplate : has
    Tenant ||--o{ StoredFile : has
    Tenant ||--o{ LoginEvent : has
    Tenant ||--o{ Shift : has
    Tenant ||--o{ ShiftAssignment : has
    Branch ||--o{ ShiftAssignment : has
    Employee ||--o{ ShiftAssignment : has
    Shift ||--o{ ShiftAssignment : has
    Tenant ||--o{ CommissionRule : has
    Employee ||--o{ CommissionRule : has
    Tenant ||--o{ CommissionSlab : has
    Tenant ||--o{ StaffRole : has
    Tenant ||--o{ Review : has
    Branch ||--o{ Review : has
    Customer ||--o{ Review : has
    Appointment ||--o{ Review : has
    Employee ||--o{ Review : has
    Tenant ||--o{ OutboxMessage : has
    Tenant ||--o{ MembershipPlan : has
    Tenant ||--o{ CustomerMembership : has
    Customer ||--o{ CustomerMembership : has
    Invoice ||--o{ CustomerMembership : has
    Tenant ||--o{ Coupon : has
    Tenant ||--o{ Expense : has
    Branch ||--o{ Expense : has
    Tenant ||--o{ CashDay : has
    Branch ||--o{ CashDay : has
    Tenant ||--o{ CashEntry : has
    Branch ||--o{ CashEntry : has
    Tenant ||--o{ Holiday : has
    Branch ||--o{ Holiday : has
    Tenant ||--o{ LeaveRequest : has
    Branch ||--o{ LeaveRequest : has
    Employee ||--o{ LeaveRequest : has
    Tenant ||--o{ SalaryAdvance : has
    Branch ||--o{ SalaryAdvance : has
    Employee ||--o{ SalaryAdvance : has
    Tenant ||--o{ Payslip : has
    Branch ||--o{ Payslip : has
    Employee ||--o{ Payslip : has
    Tenant ||--o{ TenantSubscription : has
    Tenant ||--o{ ThemeSetting : has
    Tenant ||--o{ AuditLog : has
    Branch ||--o{ AuditLog : has
    Tenant ||--o{ Branch : has
    Tenant ||--o{ HeldBill : has
    Branch ||--o{ HeldBill : has
    Tenant ||--o{ CreditNote : has
    Branch ||--o{ CreditNote : has
    Invoice ||--o{ CreditNote : has
    Tenant ||--o{ CreditNoteLine : has
    CreditNote ||--o{ CreditNoteLine : has
    InvoiceLine ||--o{ CreditNoteLine : has
    Tenant ||--o{ Supplier : has
    Tenant ||--o{ Purchase : has
    Branch ||--o{ Purchase : has
    Supplier ||--o{ Purchase : has
    Tenant ||--o{ PurchaseLine : has
    Purchase ||--o{ PurchaseLine : has
    Product ||--o{ PurchaseLine : has
    Tenant ||--o{ SupplierPayment : has
    Supplier ||--o{ SupplierPayment : has
    Purchase ||--o{ SupplierPayment : has
    Tenant ||--o{ ServiceMaterial : has
    Product ||--o{ ServiceMaterial : has
    Tenant ||--o{ Employee : has
    Branch ||--o{ Employee : has
    Shift ||--o{ Employee : has
    Tenant ||--o{ Attendance : has
    Branch ||--o{ Attendance : has
    Employee ||--o{ Attendance : has
    Tenant ||--o{ Customer : has
    Tenant ||--o{ SalonService : has
    Tenant ||--o{ ServiceBranch : has
    Branch ||--o{ ServiceBranch : has
    Tenant ||--o{ Category : has
    Tenant ||--o{ Product : has
    Tenant ||--o{ BranchStock : has
    Branch ||--o{ BranchStock : has
    Product ||--o{ BranchStock : has
    Tenant ||--o{ StockMovement : has
    Branch ||--o{ StockMovement : has
    Product ||--o{ StockMovement : has
    Employee ||--o{ StockMovement : has
    Tenant ||--o{ Appointment : has
    Branch ||--o{ Appointment : has
    Customer ||--o{ Appointment : has
    Employee ||--o{ Appointment : has
    Tenant ||--o{ AppointmentItem : has
    Appointment ||--o{ AppointmentItem : has
    Tenant ||--o{ Invoice : has
    Branch ||--o{ Invoice : has
    Customer ||--o{ Invoice : has
    Appointment ||--o{ Invoice : has
    Tenant ||--o{ InvoiceLine : has
    Invoice ||--o{ InvoiceLine : has
    Employee ||--o{ InvoiceLine : has
    Payslip ||--o{ InvoiceLine : has
    Tenant ||--o{ Payment : has
    Invoice ||--o{ Payment : has
    Tenant ||--o{ Notification : has
    Tenant ||--o{ SupportTicket : has
    Tenant ||--o{ TicketReply : has
    SupportTicket ||--o{ TicketReply : has
    SubscriptionInvoice {
        int TenantId
        int PlanId
        intx SubscriptionId
        SubscriptionChange Kind
        decimal Price
        decimal Credit
        decimal Discount
        decimal Tax
        decimal Total
        stringx CouponCode
        InvoicePaymentStatus Status
        stringx PaidBy
        DateTimex PaidUtc
        stringx Reference
    }
    SubscriptionCoupon {
        string Code
        decimal Percent
        decimal Amount
        DateOnly ValidFrom
        DateOnly ValidTo
        intx MaxUses
        int Used
        bool IsActive
    }
    PaymentOrder {
        int TenantId
        PaymentPurpose Purpose
        int ReferenceId
        intx CustomerId
        decimal Amount
        string ProviderOrderId
        stringx ProviderPaymentId
        GatewayStatus Status
        stringx Note
    }
    PaymentLog {
        long Id
        string EventId
        string Event
        stringx ProviderOrderId
        DateTime CreatedDate
    }
    PlatformSetting {
        string Id
        string Value
    }
    CustomerFeedback {
        int TenantId
        int CustomerId
        intx Rating
        string Text
    }
    LoyaltyTransaction {
        int TenantId
        int CustomerId
        int Points
        string Reason
        intx InvoiceId
    }
    MessageTemplate {
        int TenantId
        string Name
        string Body
    }
    StoredFile {
        intx TenantId
        string Kind
        intx OwnerId
        string Name
        string ContentType
        long Size
        string StorageName
        bool IsPublic
    }
    BackupRun {
        long Id
        DateTime StartedUtc
        string Trigger
        string Path
        longx SizeBytes
        bool Succeeded
        stringx Error
    }
    LoginEvent {
        long Id
        stringx UserId
        intx TenantId
        string Email
        string Outcome
        stringx IpAddress
        stringx Device
        DateTime CreatedDate
    }
    Shift {
        int TenantId
        string Name
        TimeOnly Start
        TimeOnly End
        int BreakMinutes
        int GraceMinutes
    }
    ShiftAssignment {
        int TenantId
        int BranchId
        int EmployeeId
        int ShiftId
        DateOnly From
        DateOnly To
    }
    CommissionRule {
        int TenantId
        intx EmployeeId
        ItemKind Kind
        intx ItemId
        decimal Percent
        decimal Amount
    }
    CommissionSlab {
        int TenantId
        decimal MinRevenue
        decimal Percent
    }
    StaffRole {
        int TenantId
        string Name
        string Permissions
    }
    Review {
        int TenantId
        int BranchId
        int CustomerId
        int AppointmentId
        int EmployeeId
        int Rating
        stringx Comment
    }
    OutboxMessage {
        int TenantId
        MessageChannel Channel
        string Recipient
        stringx Subject
        string Body
        MessageStatus Status
        int Attempts
        DateTime NextAttemptUtc
        stringx Error
        stringx DedupeKey
    }
    MembershipPlan {
        bool IsDeleted
        int TenantId
        string Name
        decimal Price
        decimal GstPercent
        int ValidityDays
        intx ServiceId
        intx Sessions
        decimal DiscountPercent
        bool IsActive
    }
    CustomerMembership {
        int TenantId
        int CustomerId
        int PlanId
        int InvoiceId
        DateOnly StartsOn
        DateOnly EndsOn
        intx SessionsLeft
        MembershipStatus Status
        DateOnlyx FrozenOn
    }
    Coupon {
        int TenantId
        string Code
        decimal Percent
        decimal Amount
        decimal MinimumBill
        DateOnly ValidFrom
        DateOnly ValidTo
        intx MaxUses
        int Used
        bool IsActive
    }
    Expense {
        int TenantId
        int BranchId
        DateOnly Date
        string Category
        decimal Amount
        PaymentMode Mode
        stringx Note
        bool Monthly
        ExpenseStatus Status
        intx AttachmentFileId
    }
    CashDay {
        int TenantId
        int BranchId
        DateOnly Date
        decimal Opening
        decimalx Expected
        decimalx Counted
        stringx Note
    }
    CashEntry {
        int TenantId
        int BranchId
        DateOnly Date
        decimal Amount
        string Reason
    }
    Holiday {
        int TenantId
        DateOnly Date
        string Name
        intx BranchId
    }
    LeaveRequest {
        int TenantId
        int BranchId
        int EmployeeId
        LeaveType Type
        DateOnly From
        DateOnly To
        decimal Days
        stringx Reason
        LeaveStatus Status
    }
    SalaryAdvance {
        int TenantId
        int BranchId
        int EmployeeId
        DateOnly Date
        decimal Amount
        decimal Recovered
    }
    Payslip {
        int TenantId
        int BranchId
        int EmployeeId
        int Year
        int Month
        decimal DaysPresent
        decimal PaidLeaveDays
        decimal UnpaidLeaveDays
        decimal HoursWorked
        decimal Basic
        decimal Allowance
        decimal Overtime
        decimal Commission
        decimal Incentive
        decimal Bonus
        decimal LeaveDeduction
        decimal OtherDeduction
        decimal AdvanceRecovery
        decimal Net
        PayslipStatus Status
        DateOnlyx PaidOn
        PaymentModex PaidMode
    }
    Tenant {
        string Name
        string Slug
        string Code
        DateTimex SupportAccessUntilUtc
        stringx GstNumber
        TenantStatus Status
        bool PricesIncludeTax
        string TimeZoneId
        string Currency
        string Language
        string DateFormat
        string TimeFormat
        int FinancialYearStartMonth
        string InvoicePrefix
        bool InvoiceYearInNumber
        string InvoiceTemplate
        string PaymentMethods
        bool AutoRenew
        bool NotifyLowStock
        bool NotifyLeave
        bool NotifyBooking
        bool SendAppointmentReminders
        bool SendGreetings
        decimal PointsPer100
        int PointExpiryMonths
        int BirthdayPoints
        int ReferralPoints
        int ReferredPoints
        stringx Address
        stringx Phone
        stringx Email
        stringx About
        stringx InvoiceFooter
        stringx CancellationPolicy
        stringx PrivacyPolicy
        bool OnlineBookingEnabled
        int BookingDaysAhead
        int CancelNoticeHours
        decimal BookingAdvance
        int CasualLeaveDays
        int SickLeaveDays
        int PaidLeaveDays
        decimal OvertimeHourlyRate
        decimal PointValue
        int MinimumRedeemPoints
    }
    SubscriptionPlan {
        string Name
        string Code
        stringx Description
        decimal Price
        decimal TaxPercent
        intx ValidityDays
        int TrialDays
        int GraceDays
        intx MaxBranches
        intx MaxStaff
        intx MaxCustomers
        intx MaxAppointments
        intx MaxStorageMb
        string Currency
        BillingCycle Cycle
        bool IsActive
        bool IsRecommended
        int DisplayOrder
        string Features
    }
    TenantSubscription {
        int TenantId
        int PlanId
        DateOnly StartsOn
        DateOnlyx EndsOn
        int GraceDays
        decimal Amount
        decimal TaxAmount
        bool IsTrial
        DateOnlyx CancelledOn
        intx MaxBranches
        intx MaxStaff
        intx MaxCustomers
        intx MaxAppointments
        intx MaxStorageMb
        string Features
    }
    ThemeSetting {
        intx TenantId
        string BrandName
        string PrimaryColor
        string SidebarColor
        string BackgroundColor
        string TextColor
        string FontFamily
        int BorderRadius
        string Mode
        string SecondaryColor
        string AccentColor
        string HeaderColor
        string ButtonColor
        string ButtonTextColor
        int FontSize
        intx LogoFileId
        intx FaviconFileId
        stringx LoginMessage
    }
    AuditLog {
        long Id
        intx TenantId
        intx BranchId
        stringx Entity
        stringx EntityId
        stringx Changes
        DateTime CreatedDate
        stringx UserName
        string Action
        stringx Details
    }
    Branch {
        int TenantId
        string Name
        stringx Address
        stringx Phone
        TimeOnly OpensAt
        TimeOnly ClosesAt
        bool IsActive
        stringx Email
        intx ManagerId
    }
    HeldBill {
        int TenantId
        int BranchId
        string Label
        string Payload
    }
    CreditNote {
        int TenantId
        int BranchId
        int InvoiceId
        int Sequence
        string Number
        string Reason
        decimal Taxable
        decimal Tax
        decimal Total
        decimal MoneyReturned
    }
    CreditNoteLine {
        int TenantId
        int CreditNoteId
        int InvoiceLineId
        string Description
        decimal Quantity
        decimal Total
    }
    Supplier {
        bool IsDeleted
        int TenantId
        string Name
        stringx Phone
        stringx Email
        stringx GstNumber
        stringx Address
        bool IsActive
    }
    Purchase {
        int TenantId
        int BranchId
        int SupplierId
        stringx BillNumber
        DateOnly Date
        PurchaseStatus Status
        decimal SubTotal
        decimal Discount
        decimal Tax
        decimal Total
        decimal Returned
        decimal Paid
    }
    PurchaseLine {
        int TenantId
        int PurchaseId
        int ProductId
        decimal Quantity
        decimal UnitCost
        decimal GstPercent
        decimal Total
        decimal ReturnedQuantity
        stringx BatchNumber
        DateOnlyx ExpiryDate
    }
    SupplierPayment {
        int TenantId
        int SupplierId
        int PurchaseId
        PaymentMode Mode
        decimal Amount
        stringx Reference
    }
    ServiceMaterial {
        int TenantId
        int ServiceId
        int ProductId
        decimal Amount
    }
    Employee {
        int TenantId
        int BranchId
        string FullName
        stringx Mobile
        string Designation
        decimal CommissionPercent
        TimeOnlyx ShiftStart
        TimeOnlyx ShiftEnd
        DayOfWeekx WeeklyOff
        SalaryKind SalaryKind
        decimal SalaryAmount
        decimal Allowance
        decimal MonthlyTarget
        decimal TargetIncentive
        stringx UserId
        bool IsActive
        string Code
        stringx Email
        DateOnlyx JoinedOn
        DateOnlyx LeftOn
        stringx Address
        stringx EmergencyContact
        stringx Skills
        intx PhotoFileId
        intx ShiftId
        string EligibleServices
    }
    Attendance {
        int TenantId
        int BranchId
        int EmployeeId
        DateOnly Date
        DateTime CheckInUtc
        DateTimex CheckOutUtc
        DateTimex BreakStartUtc
        int BreakMinutes
        int LateMinutes
        int EarlyMinutes
        int OvertimeMinutes
        AttendanceStatus Status
        stringx Note
    }
    Customer {
        bool IsDeleted
        int TenantId
        string FullName
        string Mobile
        stringx Email
        DateOnlyx DateOfBirth
        stringx Notes
        bool MarketingOptIn
        int LoyaltyPoints
        stringx Gender
        DateOnlyx Anniversary
        stringx Address
        stringx AllergyNotes
        stringx PrivateNotes
        stringx Tags
        stringx GroupName
        intx PhotoFileId
        intx ReferredById
        stringx ReferralCode
        bool NoSms
        bool NoWhatsApp
        bool NoEmail
        stringx PasswordHash
        bool PortalVerified
        int FailedLogins
        DateTimex LockedUntilUtc
        stringx OtpHash
        DateTimex OtpExpiresUtc
        int OtpAttempts
    }
    SalonService {
        bool IsDeleted
        int TenantId
        string Name
        string Category
        int DurationMinutes
        decimal Price
        decimal GstPercent
        bool IsActive
        stringx Description
        string Gender
        intx PhotoFileId
        decimal DiscountPercent
        int BonusPoints
        string ComboServiceIds
    }
    ServiceBranch {
        int TenantId
        int BranchId
        int ServiceId
        decimalx Price
        bool Available
    }
    Category {
        int TenantId
        string Kind
        string Name
    }
    Product {
        bool IsDeleted
        int TenantId
        string Name
        string Sku
        stringx Barcode
        decimal PurchasePrice
        decimal SellingPrice
        decimal GstPercent
        decimal MinimumStock
        string Unit
        decimal ContentPerUnit
        bool IsActive
        stringx Category
        decimal MaximumStock
        intx PhotoFileId
    }
    BranchStock {
        int TenantId
        int BranchId
        int ProductId
        decimal Quantity
    }
    StockMovement {
        int TenantId
        int BranchId
        int ProductId
        StockMovementType Type
        decimal Quantity
        stringx Reference
        intx ServiceId
        intx EmployeeId
    }
    Appointment {
        int TenantId
        int BranchId
        int CustomerId
        int EmployeeId
        DateTime StartUtc
        DateTime EndUtc
        AppointmentStatus Status
        stringx Notes
        bool BookedOnline
        bool IsWalkIn
        decimal AdvancePaid
    }
    AppointmentItem {
        int TenantId
        int AppointmentId
        int ServiceId
    }
    Invoice {
        int TenantId
        int BranchId
        intx CustomerId
        intx AppointmentId
        int Sequence
        string Number
        Guid RequestId
        InvoiceStatus Status
        decimal SubTotal
        decimal Discount
        decimal Taxable
        decimal Cgst
        decimal Sgst
        decimal Total
        decimal Paid
        int PointsEarned
        int PointsRedeemed
        stringx CouponCode
        DateTimex RefundedUtc
        decimal Credited
        decimal CreditedTaxable
        decimal Igst
        Guid ShareToken
    }
    InvoiceLine {
        int TenantId
        int InvoiceId
        ItemKind Kind
        int ItemId
        string Description
        intx EmployeeId
        decimal Quantity
        decimal UnitPrice
        decimal Discount
        decimal GstPercent
        decimal Taxable
        decimal Tax
        decimal Total
        decimal Commission
        intx PayslipId
        intx MembershipId
        int SessionsUsed
        intx ReversedPayslipId
        decimal CreditedQuantity
        decimal CreditedTaxable
        decimal CreditedTax
    }
    Payment {
        int TenantId
        int InvoiceId
        PaymentMode Mode
        decimal Amount
        stringx Reference
    }
    PlatformAlert {
        string Kind
        string Title
        stringx Url
        DateTimex ReadUtc
    }
    Notification {
        string Audience
        stringx UserId
        string Kind
        int TenantId
        string Title
        stringx Url
        DateTimex ReadUtc
    }
    SupportTicket {
        stringx AssignedToId
        stringx AssignedToName
        int TenantId
        string Subject
        string Category
        TicketPriority Priority
        TicketStatus Status
    }
    TicketReply {
        int TenantId
        int SupportTicketId
        string Body
        bool FromPlatform
    }
    Announcement {
        string Title
        string Body
        DateOnly ShowUntil
    }
    GiftCard {
        int TenantId
        string Code
        decimal InitialValue
        decimal Balance
    }
    GiftCardEntry {
        int GiftCardId
        decimal Amount
    }
    WalletEntry {
        int CustomerId
        decimal Amount
    }
    WaitlistEntry {
        int CustomerId
        int ServiceId
        DateOnly Date
    }
    NoShowFee {
        int AppointmentId
        decimal Amount
    }
    ConsentTemplate {
        string Title
    }
    ConsentRecord {
        int CustomerId
        guid Token
    }
    ConsentPhoto {
        int ConsentRecordId
    }
    ReviewRequest {
        int AppointmentId
        guid Token
    }
    RebookPrompt {
        int CustomerId
        int ServiceId
    }
    ItemImage {
        string Kind
        int ItemId
        int FileId
        decimal FocalX
        decimal FocalY
        decimal Zoom
    }
    HairStyle {
        string Name
        int ServiceId
    }
    ProductBranch {
        int BranchId
        int ProductId
    }
    ShopOrder {
        int CustomerId
        int BranchId
        string Number
        guid RequestId
        int InvoiceId
    }
    ShopOrderLine {
        int ShopOrderId
        int ProductId
    }
    GiftCard ||--o{ GiftCardEntry : has
    ConsentRecord ||--o{ ConsentPhoto : has
    ShopOrder ||--o{ ShopOrderLine : has
```
