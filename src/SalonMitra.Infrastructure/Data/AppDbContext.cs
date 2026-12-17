using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using SalonMitra.Domain.Entities;
using SalonMitra.Domain.Interfaces;
using SalonMitra.Infrastructure.Identity;

namespace SalonMitra.Infrastructure.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options, ITenantContext tenant) : IdentityDbContext<AppUser>(options)
{
    // Read by the query filters on every query, so they follow the current request.
    public int? CurrentTenantId => tenant.TenantId;
    public int? CurrentBranchId => tenant.BranchId;

    public DbSet<Tenant> Tenants => Set<Tenant>();
    public DbSet<SubscriptionPlan> Plans => Set<SubscriptionPlan>();
    public DbSet<TenantSubscription> Subscriptions => Set<TenantSubscription>();
    public DbSet<ThemeSetting> Themes => Set<ThemeSetting>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<Branch> Branches => Set<Branch>();
    public DbSet<Employee> Employees => Set<Employee>();
    public DbSet<Attendance> Attendances => Set<Attendance>();
    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<SalonService> Services => Set<SalonService>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<BranchStock> Stocks => Set<BranchStock>();
    public DbSet<StockMovement> StockMovements => Set<StockMovement>();
    public DbSet<Appointment> Appointments => Set<Appointment>();
    public DbSet<AppointmentItem> AppointmentItems => Set<AppointmentItem>();
    public DbSet<Invoice> Invoices => Set<Invoice>();
    public DbSet<InvoiceLine> InvoiceLines => Set<InvoiceLine>();
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<CustomerLedgerEntry> LedgerEntries => Set<CustomerLedgerEntry>();
    public DbSet<ItemImage> ItemImages => Set<ItemImage>();
    public DbSet<HairStyle> HairStyles => Set<HairStyle>();
    public DbSet<ProductBranch> ProductBranches => Set<ProductBranch>();
    public DbSet<Favourite> Favourites => Set<Favourite>();
    public DbSet<QueueToken> QueueTokens => Set<QueueToken>();
    public DbSet<AiConversation> AiConversations => Set<AiConversation>();
    public DbSet<AiMessage> AiMessages => Set<AiMessage>();
    public DbSet<StaffBranch> StaffBranches => Set<StaffBranch>();
    public DbSet<StockReservation> StockReservations => Set<StockReservation>();
    public DbSet<DataRequest> DataRequests => Set<DataRequest>();
    public DbSet<ShopOrder> ShopOrders => Set<ShopOrder>();
    public DbSet<ShopOrderLine> ShopOrderLines => Set<ShopOrderLine>();
    public DbSet<RebookPrompt> RebookPrompts => Set<RebookPrompt>();
    public DbSet<ReviewRequest> ReviewRequests => Set<ReviewRequest>();
    public DbSet<ConsentTemplate> ConsentTemplates => Set<ConsentTemplate>();
    public DbSet<ConsentRecord> ConsentRecords => Set<ConsentRecord>();
    public DbSet<ConsentPhoto> ConsentPhotos => Set<ConsentPhoto>();
    public DbSet<NoShowFee> NoShowFees => Set<NoShowFee>();
    public DbSet<WaitlistEntry> WaitlistEntries => Set<WaitlistEntry>();
    public DbSet<WalletEntry> WalletEntries => Set<WalletEntry>();
    public DbSet<GiftCard> GiftCards => Set<GiftCard>();
    public DbSet<GiftCardEntry> GiftCardEntries => Set<GiftCardEntry>();
    public DbSet<KhataPage> KhataPages => Set<KhataPage>();
    public DbSet<KhataRow> KhataRows => Set<KhataRow>();

    public DbSet<Supplier> Suppliers => Set<Supplier>();
    public DbSet<Purchase> Purchases => Set<Purchase>();
    public DbSet<PurchaseLine> PurchaseLines => Set<PurchaseLine>();
    public DbSet<SupplierPayment> SupplierPayments => Set<SupplierPayment>();
    public DbSet<ServiceMaterial> ServiceMaterials => Set<ServiceMaterial>();

    public DbSet<Holiday> Holidays => Set<Holiday>();
    public DbSet<LeaveRequest> Leaves => Set<LeaveRequest>();
    public DbSet<SalaryAdvance> Advances => Set<SalaryAdvance>();
    public DbSet<Payslip> Payslips => Set<Payslip>();

    public DbSet<MembershipPlan> MembershipPlans => Set<MembershipPlan>();
    public DbSet<CustomerMembership> Memberships => Set<CustomerMembership>();
    public DbSet<Coupon> Coupons => Set<Coupon>();
    public DbSet<Expense> Expenses => Set<Expense>();
    public DbSet<CashDay> CashDays => Set<CashDay>();
    public DbSet<CashEntry> CashEntries => Set<CashEntry>();

    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<PlatformAlert> PlatformAlerts => Set<PlatformAlert>();
    public DbSet<SupportTicket> Tickets => Set<SupportTicket>();
    public DbSet<TicketReply> TicketReplies => Set<TicketReply>();
    public DbSet<Announcement> Announcements => Set<Announcement>();

    public DbSet<OutboxMessage> Messages => Set<OutboxMessage>();

    public DbSet<StoredFile> Files => Set<StoredFile>();
    public DbSet<LoginEvent> Logins => Set<LoginEvent>();
    public DbSet<BackupRun> BackupRuns => Set<BackupRun>();

    public DbSet<SubscriptionInvoice> SubscriptionInvoices => Set<SubscriptionInvoice>();
    public DbSet<SubscriptionCoupon> SubscriptionCoupons => Set<SubscriptionCoupon>();
    public DbSet<PaymentOrder> PaymentOrders => Set<PaymentOrder>();
    public DbSet<PaymentLog> PaymentLogs => Set<PaymentLog>();
    public DbSet<PlatformSetting> PlatformSettings => Set<PlatformSetting>();

    public DbSet<HeldBill> HeldBills => Set<HeldBill>();
    public DbSet<CreditNote> CreditNotes => Set<CreditNote>();
    public DbSet<CreditNoteLine> CreditNoteLines => Set<CreditNoteLine>();

    public DbSet<Shift> Shifts => Set<Shift>();
    public DbSet<ShiftAssignment> ShiftAssignments => Set<ShiftAssignment>();
    public DbSet<CommissionRule> CommissionRules => Set<CommissionRule>();
    public DbSet<CommissionSlab> CommissionSlabs => Set<CommissionSlab>();
    public DbSet<StaffRole> StaffRoles => Set<StaffRole>();
    public DbSet<Review> Reviews => Set<Review>();

    public DbSet<ServiceBranch> ServiceBranches => Set<ServiceBranch>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<CustomerFeedback> Feedback => Set<CustomerFeedback>();
    public DbSet<LoyaltyTransaction> LoyaltyTransactions => Set<LoyaltyTransaction>();
    public DbSet<MessageTemplate> Templates => Set<MessageTemplate>();

    protected override void ConfigureConventions(ModelConfigurationBuilder b)
    {
        base.ConfigureConventions(b);
        b.Properties<decimal>().HavePrecision(18, 2);
    }

    protected override void OnModelCreating(ModelBuilder b)
    {
        base.OnModelCreating(b);

        foreach (var type in b.Model.GetEntityTypes().Select(t => t.ClrType).ToList())
        {
            var method = typeof(IBranchOwned).IsAssignableFrom(type) ? nameof(FilterByBranch)
                : typeof(ITenantOwned).IsAssignableFrom(type) ? nameof(FilterByTenant) : null;
            if (method is null) continue;
            typeof(AppDbContext).GetMethod(method, System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!
                .MakeGenericMethod(type).Invoke(this, [b]);
        }

        b.Entity<Tenant>().HasIndex(x => x.Slug).IsUnique();
        b.Entity<SubscriptionPlan>().HasIndex(x => x.Code).IsUnique();
        b.Entity<TenantSubscription>().HasIndex(x => new { x.TenantId, x.StartsOn });
        b.Entity<ThemeSetting>().HasIndex(x => x.TenantId).IsUnique().HasFilter(null);
        b.Entity<AuditLog>().HasIndex(x => new { x.TenantId, x.CreatedDate });
        b.Entity<Customer>().HasIndex(x => new { x.TenantId, x.Mobile }).IsUnique();
        b.Entity<Product>().HasIndex(x => new { x.TenantId, x.Sku }).IsUnique();
        b.Entity<Product>().HasIndex(x => new { x.TenantId, x.Barcode }).IsUnique().HasFilter("[Barcode] IS NOT NULL");
        b.Entity<BranchStock>().HasIndex(x => new { x.BranchId, x.ProductId }).IsUnique();
        b.Entity<BranchStock>().ToTable(t => t.HasCheckConstraint("CK_Stocks_Quantity", "[Quantity] >= 0"));
        b.Entity<Customer>().HasIndex(c => new { c.TenantId, c.ReferralCode }).IsUnique().HasFilter("[ReferralCode] IS NOT NULL");
        b.Entity<Customer>().ToTable(t => t.HasCheckConstraint("CK_Customers_Points", "[LoyaltyPoints] >= 0"));
        b.Entity<Product>().ToTable(t => t.HasCheckConstraint("CK_Products_Prices", "[SellingPrice] >= 0 AND [PurchasePrice] >= 0"));
        b.Entity<SalonService>().ToTable(t => t.HasCheckConstraint("CK_Services_Price", "[Price] >= 0 AND [DurationMinutes] > 0"));
        b.Entity<Invoice>().ToTable(t => t.HasCheckConstraint("CK_Invoices_Amounts", "[Total] >= 0 AND [Paid] >= 0"));
        b.Entity<Expense>().ToTable(t => t.HasCheckConstraint("CK_Expenses_Amount", "[Amount] > 0"));
        b.Entity<Attendance>().HasIndex(x => new { x.EmployeeId, x.Date }).IsUnique();
        b.Entity<Appointment>().HasIndex(x => new { x.TenantId, x.EmployeeId, x.StartUtc });
        // A second writer holding stale data gets a clear "someone else changed this" instead of silently overwriting.
        foreach (var type in new[] { typeof(Appointment), typeof(Invoice), typeof(BranchStock), typeof(Payslip), typeof(Customer), typeof(Product), typeof(CustomerMembership) })
            b.Entity(type).Property<byte[]>("RowVersion").IsRowVersion();
        b.Entity<Invoice>().HasIndex(x => new { x.TenantId, x.Number }).IsUnique();
        b.Entity<Invoice>().HasIndex(x => new { x.TenantId, x.RequestId }).IsUnique();
        // One live bill per appointment; a refunded one may be billed again.
        b.Entity<Invoice>().HasIndex(x => x.AppointmentId).IsUnique().HasFilter("[AppointmentId] IS NOT NULL AND [Status] = 0");

        b.Entity<BranchStock>().Property(x => x.Quantity).HasPrecision(18, 4);
        b.Entity<StockMovement>().Property(x => x.Quantity).HasPrecision(18, 4);
        b.Entity<PurchaseLine>().Property(x => x.Quantity).HasPrecision(18, 4);
        b.Entity<PurchaseLine>().Property(x => x.ReturnedQuantity).HasPrecision(18, 4);
        b.Entity<ServiceMaterial>().HasIndex(x => new { x.ServiceId, x.ProductId }).IsUnique();

        b.Entity<Holiday>().HasIndex(x => new { x.TenantId, x.BranchId, x.Date }).IsUnique().HasFilter(null);
        b.Entity<ServiceBranch>().HasIndex(x => new { x.ServiceId, x.BranchId }).IsUnique();
        b.Entity<Category>().HasIndex(x => new { x.TenantId, x.Kind, x.Name }).IsUnique();
        b.Entity<LoyaltyTransaction>().HasIndex(x => new { x.TenantId, x.CustomerId });
        b.Entity<CustomerLedgerEntry>().HasIndex(x => new { x.TenantId, x.CustomerId, x.EntryDate });
        b.Entity<ItemImage>().HasIndex(i => new { i.TenantId, i.Kind, i.ItemId, i.SortOrder });
        b.Entity<ItemImage>().Property(i => i.FocalX).HasPrecision(5, 4);
        b.Entity<ItemImage>().Property(i => i.FocalY).HasPrecision(5, 4);
        b.Entity<ItemImage>().Property(i => i.Zoom).HasPrecision(5, 2);
        b.Entity<ProductBranch>().HasIndex(p => new { p.TenantId, p.BranchId, p.ProductId }).IsUnique();
        b.Entity<QueueToken>().HasIndex(q => new { q.TenantId, q.BranchId, q.Day, q.Number }).IsUnique();
        b.Entity<QueueToken>().HasIndex(q => q.PublicId).IsUnique();
        // Dashboards, reports and the calendar all read by branch and date range.
        b.Entity<Invoice>().HasIndex(x => new { x.TenantId, x.BranchId, x.CreatedDate });
        b.Entity<Appointment>().HasIndex(x => new { x.TenantId, x.BranchId, x.StartUtc });
        b.Entity<StaffBranch>().HasIndex(x => new { x.UserId, x.BranchId }).IsUnique();
        b.Entity<AiConversation>().HasIndex(c => new { c.UserId, c.CreatedDate });
        b.Entity<AiMessage>().HasOne(m => m.Conversation).WithMany(c => c.Messages).HasForeignKey(m => m.ConversationId).OnDelete(DeleteBehavior.Cascade);
        b.Entity<AiMessage>().HasIndex(m => new { m.ConversationId, m.Id });
        b.Entity<Favourite>().HasIndex(f => new { f.TenantId, f.CustomerId, f.Kind, f.ItemId }).IsUnique();
        b.Entity<StockReservation>().HasIndex(r => new { r.TenantId, r.BranchId, r.ProductId, r.Status, r.ExpiresUtc });
        b.Entity<StockReservation>().HasIndex(r => r.ShopOrderId);
        b.Entity<StockReservation>().Property(r => r.Quantity).HasPrecision(18, 3);
        b.Entity<DataRequest>().HasIndex(r => new { r.TenantId, r.Status });
        b.Entity<ShopOrder>().HasIndex(o => new { o.TenantId, o.Number }).IsUnique();
        b.Entity<ShopOrder>().HasIndex(o => new { o.TenantId, o.RequestId }).IsUnique();
        b.Entity<ShopOrder>().HasMany(o => o.Lines).WithOne().HasForeignKey(l => l.ShopOrderId).OnDelete(DeleteBehavior.Cascade);
        b.Entity<RebookPrompt>().HasIndex(p => new { p.TenantId, p.CustomerId, p.CreatedDate });
        b.Entity<ReviewRequest>().HasIndex(r => r.Token).IsUnique();
        b.Entity<ReviewRequest>().HasIndex(r => new { r.TenantId, r.AppointmentId }).IsUnique();
        b.Entity<ConsentRecord>().HasIndex(r => r.Token).IsUnique();
        b.Entity<ConsentRecord>().HasIndex(r => new { r.TenantId, r.CustomerId });
        b.Entity<ConsentRecord>().HasMany(r => r.Photos).WithOne().HasForeignKey(p => p.ConsentRecordId).OnDelete(DeleteBehavior.Cascade);
        b.Entity<ConsentTemplate>().Property(t => t.Title).HasMaxLength(120);
        b.Entity<ConsentRecord>().Property(r => r.Title).HasMaxLength(120);
        b.Entity<NoShowFee>().HasIndex(f => new { f.TenantId, f.AppointmentId }).IsUnique();
        b.Entity<NoShowFee>().HasIndex(f => new { f.TenantId, f.CustomerId });
        b.Entity<WaitlistEntry>().HasIndex(w => new { w.TenantId, w.BranchId, w.Date, w.Status });
        b.Entity<WaitlistEntry>().ToTable(t => t.HasCheckConstraint("CK_Waitlist_Window", "[FromTime] < [ToTime]"));
        b.Entity<WalletEntry>().HasIndex(e => new { e.TenantId, e.CustomerId });
        b.Entity<WalletEntry>().ToTable(t => t.HasCheckConstraint("CK_WalletEntries_Amount", "[Amount] <> 0"));
        b.Entity<GiftCard>().HasIndex(g => new { g.TenantId, g.Code }).IsUnique();
        b.Entity<GiftCard>().Property(g => g.Code).HasMaxLength(30);
        b.Entity<GiftCard>().ToTable(t => t.HasCheckConstraint("CK_GiftCards_Balance", "[Balance] >= 0 AND [Balance] <= [InitialValue]"));
        b.Entity<GiftCard>().HasMany(g => g.Entries).WithOne(e => e.GiftCard).HasForeignKey(e => e.GiftCardId).OnDelete(DeleteBehavior.Cascade);
        b.Entity<CustomerLedgerEntry>().ToTable(t => t.HasCheckConstraint("CK_LedgerEntries_Amounts", "[Debit] >= 0 AND [Credit] >= 0 AND ([Debit] > 0 OR [Credit] > 0)"));
        b.Entity<KhataRow>().HasOne<KhataPage>().WithMany(p => p.Rows).HasForeignKey(r => r.KhataPageId).OnDelete(DeleteBehavior.Cascade);
        b.Entity<KhataRow>().HasIndex(x => new { x.TenantId, x.KhataPageId });
        b.Entity<KhataPage>().Property(x => x.Label).HasMaxLength(120);
        b.Entity<KhataRow>().Property(x => x.Name).HasMaxLength(120);
        b.Entity<KhataRow>().Property(x => x.Mobile).HasMaxLength(20);
        b.Entity<Payslip>().HasIndex(x => new { x.EmployeeId, x.Year, x.Month }).IsUnique();

        b.Entity<Coupon>().HasIndex(x => new { x.TenantId, x.Code }).IsUnique();
        b.Entity<CashDay>().HasIndex(x => new { x.BranchId, x.Date }).IsUnique();

        b.Entity<OutboxMessage>().HasIndex(x => x.DedupeKey).IsUnique().HasFilter("[DedupeKey] IS NOT NULL");
        b.Entity<OutboxMessage>().HasIndex(x => new { x.Status, x.NextAttemptUtc });

        b.Entity<StoredFile>().HasIndex(x => new { x.TenantId, x.Kind, x.OwnerId });
        b.Entity<LoginEvent>().HasIndex(x => new { x.UserId, x.CreatedDate });

        b.Entity<SubscriptionInvoice>().HasIndex(x => new { x.TenantId, x.CreatedDate });
        b.Entity<SubscriptionCoupon>().HasIndex(x => x.Code).IsUnique();
        b.Entity<PaymentOrder>().HasIndex(x => x.ProviderOrderId).IsUnique();
        b.Entity<PaymentLog>().HasIndex(x => x.EventId).IsUnique();
        b.Entity<PlatformSetting>().Property(x => x.Id).HasMaxLength(100);

        b.Entity<Invoice>().HasIndex(x => x.ShareToken);
        b.Entity<CreditNote>().HasIndex(x => new { x.TenantId, x.Sequence }).IsUnique();

        b.Entity<Review>().HasIndex(x => x.AppointmentId).IsUnique();

        foreach (var fk in b.Model.GetEntityTypes().Where(t => t.ClrType.Namespace == typeof(Tenant).Namespace).SelectMany(t => t.GetForeignKeys()))
            fk.DeleteBehavior = DeleteBehavior.Restrict;
    }

    private void FilterByTenant<T>(ModelBuilder b) where T : class, ITenantOwned
    {
        if (typeof(ISoftDelete).IsAssignableFrom(typeof(T))) b.Entity<T>().HasQueryFilter(e => e.TenantId == CurrentTenantId && !((ISoftDelete)e).IsDeleted);
        else b.Entity<T>().HasQueryFilter(e => e.TenantId == CurrentTenantId);
    }

    private void FilterByBranch<T>(ModelBuilder b) where T : class, IBranchOwned =>
        b.Entity<T>().HasQueryFilter(e => e.TenantId == CurrentTenantId && (CurrentBranchId == null || e.BranchId == CurrentBranchId));

    public void Audit(string action, string? details = null, int? tenantId = null) =>
        AuditLogs.Add(new AuditLog { TenantId = tenantId ?? tenant.TenantId, BranchId = tenant.BranchId, UserName = tenant.UserName, Action = action, Details = details, CreatedDate = DateTime.UtcNow });

    // Rows whose edits are recorded field by field, and the fields that may be written to the log.
    private static readonly Dictionary<Type, string[]> Tracked = new()
    {
        [typeof(Tenant)] = ["Name", "GstNumber", "PricesIncludeTax", "Status", "Currency", "TimeZoneId", "InvoicePrefix", "PaymentMethods"],
        [typeof(SubscriptionPlan)] = ["Price", "TaxPercent", "ValidityDays", "MaxBranches", "MaxStaff", "MaxCustomers", "Features", "IsActive"],
        [typeof(SalonService)] = ["Price", "GstPercent", "DurationMinutes", "IsActive"],
        [typeof(Product)] = ["SellingPrice", "PurchasePrice", "GstPercent", "IsActive"],
        [typeof(Employee)] = ["CommissionPercent", "SalaryAmount", "Allowance", "BranchId", "IsActive"],
        [typeof(Invoice)] = ["Status", "Paid"],
        [typeof(Payslip)] = ["Status", "Net"],
        [typeof(Expense)] = ["Amount", "Category", "Date"],
    };

    private void RecordChanges()
    {
        foreach (var entry in ChangeTracker.Entries().Where(e => e.State == EntityState.Modified && Tracked.ContainsKey(e.Entity.GetType())).ToList())
        {
            var changes = entry.Properties.Where(p => p.IsModified && Tracked[entry.Entity.GetType()].Contains(p.Metadata.Name) && !Equals(p.OriginalValue, p.CurrentValue))
                .Select(p => $"{p.Metadata.Name}: {p.OriginalValue} -> {p.CurrentValue}").ToList();
            if (changes.Count == 0) continue;
            var id = entry.Property("Id").CurrentValue?.ToString();
            AuditLogs.Add(new AuditLog
            {
                TenantId = (entry.Entity as ITenantOwned)?.TenantId ?? (entry.Entity as Tenant)?.Id ?? tenant.TenantId, BranchId = tenant.BranchId,
                UserName = tenant.UserName, Action = "Changed", Entity = entry.Entity.GetType().Name, EntityId = id,
                Changes = string.Join("; ", changes), CreatedDate = DateTime.UtcNow
            });
        }
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        Guard();
        RecordChanges();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken ct = default)
    {
        Guard();
        RecordChanges();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, ct);
    }

    /// <summary>Stamps the tenant on new rows and refuses any write that reaches another tenant or branch.</summary>
    private void Guard()
    {
        foreach (var entry in ChangeTracker.Entries().Where(e => e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted))
        {
            if (entry.Entity is ITenantOwned owned)
            {
                if (entry.State == EntityState.Added)
                {
                    if (tenant.TenantId is int id) owned.TenantId = id;
                    if (owned.TenantId == 0) throw new InvalidOperationException("Tenant data needs a tenant.");
                }
                else
                {
                    var original = entry.Property(nameof(ITenantOwned.TenantId));
                    if (!Equals(original.OriginalValue, original.CurrentValue) || (tenant.TenantId is int id && owned.TenantId != id))
                        throw new UnauthorizedAccessException("Cross-tenant write blocked.");
                }
                if (owned is IBranchOwned branch && tenant.BranchId is int mine && branch.BranchId != mine)
                    throw new UnauthorizedAccessException("Cross-branch write blocked.");
            }
            if (entry.Entity is BaseEntity audited)
            {
                if (entry.State == EntityState.Added) { audited.CreatedDate = DateTime.UtcNow; audited.CreatedBy = tenant.UserName; }
                else { audited.ModifiedDate = DateTime.UtcNow; audited.ModifiedBy = tenant.UserName; }
            }
        }
    }
}
