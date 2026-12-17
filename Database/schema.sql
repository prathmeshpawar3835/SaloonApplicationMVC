IF OBJECT_ID(N'[__EFMigrationsHistory]') IS NULL
BEGIN
    CREATE TABLE [__EFMigrationsHistory] (
        [MigrationId] nvarchar(150) NOT NULL,
        [ProductVersion] nvarchar(32) NOT NULL,
        CONSTRAINT [PK___EFMigrationsHistory] PRIMARY KEY ([MigrationId])
    );
END;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215062545_InitialCreate'
)
BEGIN
    CREATE TABLE [Announcements] (
        [Id] int NOT NULL IDENTITY,
        [Title] nvarchar(max) NOT NULL,
        [Body] nvarchar(max) NOT NULL,
        [ShowUntil] date NOT NULL,
        [CreatedDate] datetime2 NOT NULL,
        [CreatedBy] nvarchar(max) NULL,
        [ModifiedDate] datetime2 NULL,
        [ModifiedBy] nvarchar(max) NULL,
        CONSTRAINT [PK_Announcements] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215062545_InitialCreate'
)
BEGIN
    CREATE TABLE [AspNetRoles] (
        [Id] nvarchar(450) NOT NULL,
        [Name] nvarchar(256) NULL,
        [NormalizedName] nvarchar(256) NULL,
        [ConcurrencyStamp] nvarchar(max) NULL,
        CONSTRAINT [PK_AspNetRoles] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215062545_InitialCreate'
)
BEGIN
    CREATE TABLE [AspNetUsers] (
        [Id] nvarchar(450) NOT NULL,
        [TenantId] int NULL,
        [BranchId] int NULL,
        [FullName] nvarchar(max) NOT NULL,
        [IsActive] bit NOT NULL,
        [MutedKinds] nvarchar(max) NULL,
        [UserName] nvarchar(256) NULL,
        [NormalizedUserName] nvarchar(256) NULL,
        [Email] nvarchar(256) NULL,
        [NormalizedEmail] nvarchar(256) NULL,
        [EmailConfirmed] bit NOT NULL,
        [PasswordHash] nvarchar(max) NULL,
        [SecurityStamp] nvarchar(max) NULL,
        [ConcurrencyStamp] nvarchar(max) NULL,
        [PhoneNumber] nvarchar(max) NULL,
        [PhoneNumberConfirmed] bit NOT NULL,
        [TwoFactorEnabled] bit NOT NULL,
        [LockoutEnd] datetimeoffset NULL,
        [LockoutEnabled] bit NOT NULL,
        [AccessFailedCount] int NOT NULL,
        CONSTRAINT [PK_AspNetUsers] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215062545_InitialCreate'
)
BEGIN
    CREATE TABLE [Attendances] (
        [Id] int NOT NULL IDENTITY,
        [TenantId] int NOT NULL,
        [BranchId] int NOT NULL,
        [EmployeeId] int NOT NULL,
        [Date] date NOT NULL,
        [CheckInUtc] datetime2 NOT NULL,
        [CheckOutUtc] datetime2 NULL,
        [BreakStartUtc] datetime2 NULL,
        [BreakMinutes] int NOT NULL,
        [LateMinutes] int NOT NULL,
        [EarlyMinutes] int NOT NULL,
        [OvertimeMinutes] int NOT NULL,
        [Status] int NOT NULL,
        [Note] nvarchar(max) NULL,
        [CreatedDate] datetime2 NOT NULL,
        [CreatedBy] nvarchar(max) NULL,
        [ModifiedDate] datetime2 NULL,
        [ModifiedBy] nvarchar(max) NULL,
        CONSTRAINT [PK_Attendances] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215062545_InitialCreate'
)
BEGIN
    CREATE TABLE [AuditLogs] (
        [Id] bigint NOT NULL IDENTITY,
        [TenantId] int NULL,
        [BranchId] int NULL,
        [Entity] nvarchar(max) NULL,
        [EntityId] nvarchar(max) NULL,
        [Changes] nvarchar(max) NULL,
        [CreatedDate] datetime2 NOT NULL,
        [UserName] nvarchar(max) NULL,
        [Action] nvarchar(max) NOT NULL,
        [Details] nvarchar(max) NULL,
        CONSTRAINT [PK_AuditLogs] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215062545_InitialCreate'
)
BEGIN
    CREATE TABLE [BackupRuns] (
        [Id] bigint NOT NULL IDENTITY,
        [StartedUtc] datetime2 NOT NULL,
        [Trigger] nvarchar(max) NOT NULL,
        [Path] nvarchar(max) NOT NULL,
        [SizeBytes] bigint NULL,
        [Succeeded] bit NOT NULL,
        [Error] nvarchar(max) NULL,
        CONSTRAINT [PK_BackupRuns] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215062545_InitialCreate'
)
BEGIN
    CREATE TABLE [Branches] (
        [Id] int NOT NULL IDENTITY,
        [TenantId] int NOT NULL,
        [Name] nvarchar(max) NOT NULL,
        [Address] nvarchar(max) NULL,
        [Phone] nvarchar(max) NULL,
        [OpensAt] time NOT NULL,
        [ClosesAt] time NOT NULL,
        [IsActive] bit NOT NULL,
        [Email] nvarchar(max) NULL,
        [ManagerId] int NULL,
        [CreatedDate] datetime2 NOT NULL,
        [CreatedBy] nvarchar(max) NULL,
        [ModifiedDate] datetime2 NULL,
        [ModifiedBy] nvarchar(max) NULL,
        CONSTRAINT [PK_Branches] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215062545_InitialCreate'
)
BEGIN
    CREATE TABLE [CashDays] (
        [Id] int NOT NULL IDENTITY,
        [TenantId] int NOT NULL,
        [BranchId] int NOT NULL,
        [Date] date NOT NULL,
        [Opening] decimal(18,2) NOT NULL,
        [Expected] decimal(18,2) NULL,
        [Counted] decimal(18,2) NULL,
        [Note] nvarchar(max) NULL,
        [CreatedDate] datetime2 NOT NULL,
        [CreatedBy] nvarchar(max) NULL,
        [ModifiedDate] datetime2 NULL,
        [ModifiedBy] nvarchar(max) NULL,
        CONSTRAINT [PK_CashDays] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215062545_InitialCreate'
)
BEGIN
    CREATE TABLE [CashEntries] (
        [Id] int NOT NULL IDENTITY,
        [TenantId] int NOT NULL,
        [BranchId] int NOT NULL,
        [Date] date NOT NULL,
        [Amount] decimal(18,2) NOT NULL,
        [Reason] nvarchar(max) NOT NULL,
        [CreatedDate] datetime2 NOT NULL,
        [CreatedBy] nvarchar(max) NULL,
        [ModifiedDate] datetime2 NULL,
        [ModifiedBy] nvarchar(max) NULL,
        CONSTRAINT [PK_CashEntries] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215062545_InitialCreate'
)
BEGIN
    CREATE TABLE [Categories] (
        [Id] int NOT NULL IDENTITY,
        [TenantId] int NOT NULL,
        [Kind] nvarchar(450) NOT NULL,
        [Name] nvarchar(450) NOT NULL,
        [CreatedDate] datetime2 NOT NULL,
        [CreatedBy] nvarchar(max) NULL,
        [ModifiedDate] datetime2 NULL,
        [ModifiedBy] nvarchar(max) NULL,
        CONSTRAINT [PK_Categories] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215062545_InitialCreate'
)
BEGIN
    CREATE TABLE [CommissionRules] (
        [Id] int NOT NULL IDENTITY,
        [TenantId] int NOT NULL,
        [EmployeeId] int NULL,
        [Kind] int NOT NULL,
        [ItemId] int NULL,
        [Percent] decimal(18,2) NOT NULL,
        [Amount] decimal(18,2) NOT NULL,
        [CreatedDate] datetime2 NOT NULL,
        [CreatedBy] nvarchar(max) NULL,
        [ModifiedDate] datetime2 NULL,
        [ModifiedBy] nvarchar(max) NULL,
        CONSTRAINT [PK_CommissionRules] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215062545_InitialCreate'
)
BEGIN
    CREATE TABLE [CommissionSlabs] (
        [Id] int NOT NULL IDENTITY,
        [TenantId] int NOT NULL,
        [MinRevenue] decimal(18,2) NOT NULL,
        [Percent] decimal(18,2) NOT NULL,
        [CreatedDate] datetime2 NOT NULL,
        [CreatedBy] nvarchar(max) NULL,
        [ModifiedDate] datetime2 NULL,
        [ModifiedBy] nvarchar(max) NULL,
        CONSTRAINT [PK_CommissionSlabs] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215062545_InitialCreate'
)
BEGIN
    CREATE TABLE [Coupons] (
        [Id] int NOT NULL IDENTITY,
        [TenantId] int NOT NULL,
        [Code] nvarchar(450) NOT NULL,
        [Percent] decimal(18,2) NOT NULL,
        [Amount] decimal(18,2) NOT NULL,
        [MinimumBill] decimal(18,2) NOT NULL,
        [ValidFrom] date NOT NULL,
        [ValidTo] date NOT NULL,
        [MaxUses] int NULL,
        [Used] int NOT NULL,
        [IsActive] bit NOT NULL,
        [CreatedDate] datetime2 NOT NULL,
        [CreatedBy] nvarchar(max) NULL,
        [ModifiedDate] datetime2 NULL,
        [ModifiedBy] nvarchar(max) NULL,
        CONSTRAINT [PK_Coupons] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215062545_InitialCreate'
)
BEGIN
    CREATE TABLE [CreditNotes] (
        [Id] int NOT NULL IDENTITY,
        [TenantId] int NOT NULL,
        [BranchId] int NOT NULL,
        [InvoiceId] int NOT NULL,
        [Sequence] int NOT NULL,
        [Number] nvarchar(max) NOT NULL,
        [Reason] nvarchar(max) NOT NULL,
        [Taxable] decimal(18,2) NOT NULL,
        [Tax] decimal(18,2) NOT NULL,
        [Total] decimal(18,2) NOT NULL,
        [MoneyReturned] decimal(18,2) NOT NULL,
        [CreatedDate] datetime2 NOT NULL,
        [CreatedBy] nvarchar(max) NULL,
        [ModifiedDate] datetime2 NULL,
        [ModifiedBy] nvarchar(max) NULL,
        CONSTRAINT [PK_CreditNotes] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215062545_InitialCreate'
)
BEGIN
    CREATE TABLE [Customers] (
        [Id] int NOT NULL IDENTITY,
        [IsDeleted] bit NOT NULL,
        [TenantId] int NOT NULL,
        [FullName] nvarchar(max) NOT NULL,
        [Mobile] nvarchar(450) NOT NULL,
        [Email] nvarchar(max) NULL,
        [DateOfBirth] date NULL,
        [Notes] nvarchar(max) NULL,
        [MarketingOptIn] bit NOT NULL,
        [LoyaltyPoints] int NOT NULL,
        [Gender] nvarchar(max) NULL,
        [Anniversary] date NULL,
        [Address] nvarchar(max) NULL,
        [AllergyNotes] nvarchar(max) NULL,
        [PrivateNotes] nvarchar(max) NULL,
        [Tags] nvarchar(max) NULL,
        [GroupName] nvarchar(max) NULL,
        [PhotoFileId] int NULL,
        [ReferredById] int NULL,
        [ReferralCode] nvarchar(450) NULL,
        [NoSms] bit NOT NULL,
        [NoWhatsApp] bit NOT NULL,
        [NoEmail] bit NOT NULL,
        [PasswordHash] nvarchar(max) NULL,
        [PortalVerified] bit NOT NULL,
        [FailedLogins] int NOT NULL,
        [LockedUntilUtc] datetime2 NULL,
        [OtpHash] nvarchar(max) NULL,
        [OtpExpiresUtc] datetime2 NULL,
        [OtpAttempts] int NOT NULL,
        [RowVersion] rowversion NULL,
        [CreatedDate] datetime2 NOT NULL,
        [CreatedBy] nvarchar(max) NULL,
        [ModifiedDate] datetime2 NULL,
        [ModifiedBy] nvarchar(max) NULL,
        CONSTRAINT [PK_Customers] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_Customers_Points] CHECK ([LoyaltyPoints] >= 0)
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215062545_InitialCreate'
)
BEGIN
    CREATE TABLE [Feedback] (
        [Id] int NOT NULL IDENTITY,
        [TenantId] int NOT NULL,
        [CustomerId] int NOT NULL,
        [Rating] int NULL,
        [Text] nvarchar(max) NOT NULL,
        [CreatedDate] datetime2 NOT NULL,
        [CreatedBy] nvarchar(max) NULL,
        [ModifiedDate] datetime2 NULL,
        [ModifiedBy] nvarchar(max) NULL,
        CONSTRAINT [PK_Feedback] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215062545_InitialCreate'
)
BEGIN
    CREATE TABLE [Files] (
        [Id] int NOT NULL IDENTITY,
        [TenantId] int NULL,
        [Kind] nvarchar(450) NOT NULL,
        [OwnerId] int NULL,
        [Name] nvarchar(max) NOT NULL,
        [ContentType] nvarchar(max) NOT NULL,
        [Size] bigint NOT NULL,
        [StorageName] nvarchar(max) NOT NULL,
        [IsPublic] bit NOT NULL,
        [CreatedDate] datetime2 NOT NULL,
        [CreatedBy] nvarchar(max) NULL,
        [ModifiedDate] datetime2 NULL,
        [ModifiedBy] nvarchar(max) NULL,
        CONSTRAINT [PK_Files] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215062545_InitialCreate'
)
BEGIN
    CREATE TABLE [HeldBills] (
        [Id] int NOT NULL IDENTITY,
        [TenantId] int NOT NULL,
        [BranchId] int NOT NULL,
        [Label] nvarchar(max) NOT NULL,
        [Payload] nvarchar(max) NOT NULL,
        [CreatedDate] datetime2 NOT NULL,
        [CreatedBy] nvarchar(max) NULL,
        [ModifiedDate] datetime2 NULL,
        [ModifiedBy] nvarchar(max) NULL,
        CONSTRAINT [PK_HeldBills] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215062545_InitialCreate'
)
BEGIN
    CREATE TABLE [Holidays] (
        [Id] int NOT NULL IDENTITY,
        [TenantId] int NOT NULL,
        [Date] date NOT NULL,
        [Name] nvarchar(max) NOT NULL,
        [BranchId] int NULL,
        [CreatedDate] datetime2 NOT NULL,
        [CreatedBy] nvarchar(max) NULL,
        [ModifiedDate] datetime2 NULL,
        [ModifiedBy] nvarchar(max) NULL,
        CONSTRAINT [PK_Holidays] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215062545_InitialCreate'
)
BEGIN
    CREATE TABLE [Logins] (
        [Id] bigint NOT NULL IDENTITY,
        [UserId] nvarchar(450) NULL,
        [TenantId] int NULL,
        [Email] nvarchar(max) NOT NULL,
        [Outcome] nvarchar(max) NOT NULL,
        [IpAddress] nvarchar(max) NULL,
        [Device] nvarchar(max) NULL,
        [CreatedDate] datetime2 NOT NULL,
        CONSTRAINT [PK_Logins] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215062545_InitialCreate'
)
BEGIN
    CREATE TABLE [MembershipPlans] (
        [Id] int NOT NULL IDENTITY,
        [IsDeleted] bit NOT NULL,
        [TenantId] int NOT NULL,
        [Name] nvarchar(max) NOT NULL,
        [Price] decimal(18,2) NOT NULL,
        [GstPercent] decimal(18,2) NOT NULL,
        [ValidityDays] int NOT NULL,
        [ServiceId] int NULL,
        [Sessions] int NULL,
        [DiscountPercent] decimal(18,2) NOT NULL,
        [IsActive] bit NOT NULL,
        [CreatedDate] datetime2 NOT NULL,
        [CreatedBy] nvarchar(max) NULL,
        [ModifiedDate] datetime2 NULL,
        [ModifiedBy] nvarchar(max) NULL,
        CONSTRAINT [PK_MembershipPlans] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215062545_InitialCreate'
)
BEGIN
    CREATE TABLE [Messages] (
        [Id] int NOT NULL IDENTITY,
        [TenantId] int NOT NULL,
        [Channel] int NOT NULL,
        [Recipient] nvarchar(max) NOT NULL,
        [Subject] nvarchar(max) NULL,
        [Body] nvarchar(max) NOT NULL,
        [Status] int NOT NULL,
        [Attempts] int NOT NULL,
        [NextAttemptUtc] datetime2 NOT NULL,
        [Error] nvarchar(max) NULL,
        [DedupeKey] nvarchar(450) NULL,
        [CreatedDate] datetime2 NOT NULL,
        [CreatedBy] nvarchar(max) NULL,
        [ModifiedDate] datetime2 NULL,
        [ModifiedBy] nvarchar(max) NULL,
        CONSTRAINT [PK_Messages] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215062545_InitialCreate'
)
BEGIN
    CREATE TABLE [Notifications] (
        [Id] int NOT NULL IDENTITY,
        [Audience] nvarchar(max) NOT NULL,
        [UserId] nvarchar(max) NULL,
        [Kind] nvarchar(max) NOT NULL,
        [TenantId] int NOT NULL,
        [Title] nvarchar(max) NOT NULL,
        [Url] nvarchar(max) NULL,
        [ReadUtc] datetime2 NULL,
        [CreatedDate] datetime2 NOT NULL,
        [CreatedBy] nvarchar(max) NULL,
        [ModifiedDate] datetime2 NULL,
        [ModifiedBy] nvarchar(max) NULL,
        CONSTRAINT [PK_Notifications] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215062545_InitialCreate'
)
BEGIN
    CREATE TABLE [PaymentLogs] (
        [Id] bigint NOT NULL IDENTITY,
        [EventId] nvarchar(450) NOT NULL,
        [Event] nvarchar(max) NOT NULL,
        [ProviderOrderId] nvarchar(max) NULL,
        [CreatedDate] datetime2 NOT NULL,
        CONSTRAINT [PK_PaymentLogs] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215062545_InitialCreate'
)
BEGIN
    CREATE TABLE [PaymentOrders] (
        [Id] int NOT NULL IDENTITY,
        [TenantId] int NOT NULL,
        [Purpose] int NOT NULL,
        [ReferenceId] int NOT NULL,
        [CustomerId] int NULL,
        [Amount] decimal(18,2) NOT NULL,
        [ProviderOrderId] nvarchar(450) NOT NULL,
        [ProviderPaymentId] nvarchar(max) NULL,
        [Status] int NOT NULL,
        [Note] nvarchar(max) NULL,
        [CreatedDate] datetime2 NOT NULL,
        [CreatedBy] nvarchar(max) NULL,
        [ModifiedDate] datetime2 NULL,
        [ModifiedBy] nvarchar(max) NULL,
        CONSTRAINT [PK_PaymentOrders] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215062545_InitialCreate'
)
BEGIN
    CREATE TABLE [Plans] (
        [Id] int NOT NULL IDENTITY,
        [Name] nvarchar(max) NOT NULL,
        [Code] nvarchar(450) NOT NULL,
        [Description] nvarchar(max) NULL,
        [Price] decimal(18,2) NOT NULL,
        [TaxPercent] decimal(18,2) NOT NULL,
        [ValidityDays] int NULL,
        [TrialDays] int NOT NULL,
        [GraceDays] int NOT NULL,
        [MaxBranches] int NULL,
        [MaxStaff] int NULL,
        [MaxCustomers] int NULL,
        [MaxAppointments] int NULL,
        [MaxStorageMb] int NULL,
        [Currency] nvarchar(max) NOT NULL,
        [Cycle] int NOT NULL,
        [IsActive] bit NOT NULL,
        [IsRecommended] bit NOT NULL,
        [DisplayOrder] int NOT NULL,
        [Features] nvarchar(max) NOT NULL,
        [CreatedDate] datetime2 NOT NULL,
        [CreatedBy] nvarchar(max) NULL,
        [ModifiedDate] datetime2 NULL,
        [ModifiedBy] nvarchar(max) NULL,
        CONSTRAINT [PK_Plans] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215062545_InitialCreate'
)
BEGIN
    CREATE TABLE [PlatformAlerts] (
        [Id] int NOT NULL IDENTITY,
        [Kind] nvarchar(max) NOT NULL,
        [Title] nvarchar(max) NOT NULL,
        [Url] nvarchar(max) NULL,
        [ReadUtc] datetime2 NULL,
        [CreatedDate] datetime2 NOT NULL,
        [CreatedBy] nvarchar(max) NULL,
        [ModifiedDate] datetime2 NULL,
        [ModifiedBy] nvarchar(max) NULL,
        CONSTRAINT [PK_PlatformAlerts] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215062545_InitialCreate'
)
BEGIN
    CREATE TABLE [PlatformSettings] (
        [Id] nvarchar(100) NOT NULL,
        [Value] nvarchar(max) NOT NULL,
        CONSTRAINT [PK_PlatformSettings] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215062545_InitialCreate'
)
BEGIN
    CREATE TABLE [Products] (
        [Id] int NOT NULL IDENTITY,
        [IsDeleted] bit NOT NULL,
        [TenantId] int NOT NULL,
        [Name] nvarchar(max) NOT NULL,
        [Sku] nvarchar(450) NOT NULL,
        [Barcode] nvarchar(450) NULL,
        [PurchasePrice] decimal(18,2) NOT NULL,
        [SellingPrice] decimal(18,2) NOT NULL,
        [GstPercent] decimal(18,2) NOT NULL,
        [MinimumStock] decimal(18,2) NOT NULL,
        [Unit] nvarchar(max) NOT NULL,
        [ContentPerUnit] decimal(18,2) NOT NULL,
        [IsActive] bit NOT NULL,
        [Category] nvarchar(max) NULL,
        [MaximumStock] decimal(18,2) NOT NULL,
        [PhotoFileId] int NULL,
        [RowVersion] rowversion NULL,
        [CreatedDate] datetime2 NOT NULL,
        [CreatedBy] nvarchar(max) NULL,
        [ModifiedDate] datetime2 NULL,
        [ModifiedBy] nvarchar(max) NULL,
        CONSTRAINT [PK_Products] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_Products_Prices] CHECK ([SellingPrice] >= 0 AND [PurchasePrice] >= 0)
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215062545_InitialCreate'
)
BEGIN
    CREATE TABLE [ServiceBranches] (
        [Id] int NOT NULL IDENTITY,
        [TenantId] int NOT NULL,
        [BranchId] int NOT NULL,
        [ServiceId] int NOT NULL,
        [Price] decimal(18,2) NULL,
        [Available] bit NOT NULL,
        [CreatedDate] datetime2 NOT NULL,
        [CreatedBy] nvarchar(max) NULL,
        [ModifiedDate] datetime2 NULL,
        [ModifiedBy] nvarchar(max) NULL,
        CONSTRAINT [PK_ServiceBranches] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215062545_InitialCreate'
)
BEGIN
    CREATE TABLE [Services] (
        [Id] int NOT NULL IDENTITY,
        [IsDeleted] bit NOT NULL,
        [TenantId] int NOT NULL,
        [Name] nvarchar(max) NOT NULL,
        [Category] nvarchar(max) NOT NULL,
        [DurationMinutes] int NOT NULL,
        [Price] decimal(18,2) NOT NULL,
        [GstPercent] decimal(18,2) NOT NULL,
        [IsActive] bit NOT NULL,
        [Description] nvarchar(max) NULL,
        [Gender] nvarchar(max) NOT NULL,
        [PhotoFileId] int NULL,
        [DiscountPercent] decimal(18,2) NOT NULL,
        [BonusPoints] int NOT NULL,
        [ComboServiceIds] nvarchar(max) NOT NULL,
        [CreatedDate] datetime2 NOT NULL,
        [CreatedBy] nvarchar(max) NULL,
        [ModifiedDate] datetime2 NULL,
        [ModifiedBy] nvarchar(max) NULL,
        CONSTRAINT [PK_Services] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_Services_Price] CHECK ([Price] >= 0 AND [DurationMinutes] > 0)
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215062545_InitialCreate'
)
BEGIN
    CREATE TABLE [Shifts] (
        [Id] int NOT NULL IDENTITY,
        [TenantId] int NOT NULL,
        [Name] nvarchar(max) NOT NULL,
        [Start] time NOT NULL,
        [End] time NOT NULL,
        [BreakMinutes] int NOT NULL,
        [GraceMinutes] int NOT NULL,
        [CreatedDate] datetime2 NOT NULL,
        [CreatedBy] nvarchar(max) NULL,
        [ModifiedDate] datetime2 NULL,
        [ModifiedBy] nvarchar(max) NULL,
        CONSTRAINT [PK_Shifts] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215062545_InitialCreate'
)
BEGIN
    CREATE TABLE [StaffRoles] (
        [Id] int NOT NULL IDENTITY,
        [TenantId] int NOT NULL,
        [Name] nvarchar(max) NOT NULL,
        [Permissions] nvarchar(max) NOT NULL,
        [CreatedDate] datetime2 NOT NULL,
        [CreatedBy] nvarchar(max) NULL,
        [ModifiedDate] datetime2 NULL,
        [ModifiedBy] nvarchar(max) NULL,
        CONSTRAINT [PK_StaffRoles] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215062545_InitialCreate'
)
BEGIN
    CREATE TABLE [StockMovements] (
        [Id] int NOT NULL IDENTITY,
        [TenantId] int NOT NULL,
        [BranchId] int NOT NULL,
        [ProductId] int NOT NULL,
        [Type] int NOT NULL,
        [Quantity] decimal(18,4) NOT NULL,
        [Reference] nvarchar(max) NULL,
        [ServiceId] int NULL,
        [EmployeeId] int NULL,
        [CreatedDate] datetime2 NOT NULL,
        [CreatedBy] nvarchar(max) NULL,
        [ModifiedDate] datetime2 NULL,
        [ModifiedBy] nvarchar(max) NULL,
        CONSTRAINT [PK_StockMovements] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215062545_InitialCreate'
)
BEGIN
    CREATE TABLE [SubscriptionCoupons] (
        [Id] int NOT NULL IDENTITY,
        [Code] nvarchar(450) NOT NULL,
        [Percent] decimal(18,2) NOT NULL,
        [Amount] decimal(18,2) NOT NULL,
        [ValidFrom] date NOT NULL,
        [ValidTo] date NOT NULL,
        [MaxUses] int NULL,
        [Used] int NOT NULL,
        [IsActive] bit NOT NULL,
        [CreatedDate] datetime2 NOT NULL,
        [CreatedBy] nvarchar(max) NULL,
        [ModifiedDate] datetime2 NULL,
        [ModifiedBy] nvarchar(max) NULL,
        CONSTRAINT [PK_SubscriptionCoupons] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215062545_InitialCreate'
)
BEGIN
    CREATE TABLE [SupplierPayments] (
        [Id] int NOT NULL IDENTITY,
        [TenantId] int NOT NULL,
        [SupplierId] int NOT NULL,
        [PurchaseId] int NOT NULL,
        [Mode] int NOT NULL,
        [Amount] decimal(18,2) NOT NULL,
        [Reference] nvarchar(max) NULL,
        [CreatedDate] datetime2 NOT NULL,
        [CreatedBy] nvarchar(max) NULL,
        [ModifiedDate] datetime2 NULL,
        [ModifiedBy] nvarchar(max) NULL,
        CONSTRAINT [PK_SupplierPayments] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215062545_InitialCreate'
)
BEGIN
    CREATE TABLE [Suppliers] (
        [Id] int NOT NULL IDENTITY,
        [IsDeleted] bit NOT NULL,
        [TenantId] int NOT NULL,
        [Name] nvarchar(max) NOT NULL,
        [Phone] nvarchar(max) NULL,
        [Email] nvarchar(max) NULL,
        [GstNumber] nvarchar(max) NULL,
        [Address] nvarchar(max) NULL,
        [IsActive] bit NOT NULL,
        [CreatedDate] datetime2 NOT NULL,
        [CreatedBy] nvarchar(max) NULL,
        [ModifiedDate] datetime2 NULL,
        [ModifiedBy] nvarchar(max) NULL,
        CONSTRAINT [PK_Suppliers] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215062545_InitialCreate'
)
BEGIN
    CREATE TABLE [Templates] (
        [Id] int NOT NULL IDENTITY,
        [TenantId] int NOT NULL,
        [Name] nvarchar(max) NOT NULL,
        [Body] nvarchar(max) NOT NULL,
        [CreatedDate] datetime2 NOT NULL,
        [CreatedBy] nvarchar(max) NULL,
        [ModifiedDate] datetime2 NULL,
        [ModifiedBy] nvarchar(max) NULL,
        CONSTRAINT [PK_Templates] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215062545_InitialCreate'
)
BEGIN
    CREATE TABLE [Tenants] (
        [Id] int NOT NULL IDENTITY,
        [Name] nvarchar(max) NOT NULL,
        [Slug] nvarchar(450) NOT NULL,
        [Code] nvarchar(max) NOT NULL,
        [SupportAccessUntilUtc] datetime2 NULL,
        [GstNumber] nvarchar(max) NULL,
        [Status] int NOT NULL,
        [PricesIncludeTax] bit NOT NULL,
        [TimeZoneId] nvarchar(max) NOT NULL,
        [Currency] nvarchar(max) NOT NULL,
        [Language] nvarchar(max) NOT NULL,
        [DateFormat] nvarchar(max) NOT NULL,
        [TimeFormat] nvarchar(max) NOT NULL,
        [FinancialYearStartMonth] int NOT NULL,
        [InvoicePrefix] nvarchar(max) NOT NULL,
        [InvoiceYearInNumber] bit NOT NULL,
        [InvoiceTemplate] nvarchar(max) NOT NULL,
        [PaymentMethods] nvarchar(max) NOT NULL,
        [AutoRenew] bit NOT NULL,
        [NotifyLowStock] bit NOT NULL,
        [NotifyLeave] bit NOT NULL,
        [NotifyBooking] bit NOT NULL,
        [SendAppointmentReminders] bit NOT NULL,
        [SendGreetings] bit NOT NULL,
        [PointsPer100] decimal(18,2) NOT NULL,
        [PointExpiryMonths] int NOT NULL,
        [BirthdayPoints] int NOT NULL,
        [ReferralPoints] int NOT NULL,
        [ReferredPoints] int NOT NULL,
        [Address] nvarchar(max) NULL,
        [Phone] nvarchar(max) NULL,
        [Email] nvarchar(max) NULL,
        [About] nvarchar(max) NULL,
        [InvoiceFooter] nvarchar(max) NULL,
        [CancellationPolicy] nvarchar(max) NULL,
        [PrivacyPolicy] nvarchar(max) NULL,
        [OnlineBookingEnabled] bit NOT NULL,
        [BookingDaysAhead] int NOT NULL,
        [CancelNoticeHours] int NOT NULL,
        [BookingAdvance] decimal(18,2) NOT NULL,
        [CasualLeaveDays] int NOT NULL,
        [SickLeaveDays] int NOT NULL,
        [PaidLeaveDays] int NOT NULL,
        [OvertimeHourlyRate] decimal(18,2) NOT NULL,
        [PointValue] decimal(18,2) NOT NULL,
        [MinimumRedeemPoints] int NOT NULL,
        [CreatedDate] datetime2 NOT NULL,
        [CreatedBy] nvarchar(max) NULL,
        [ModifiedDate] datetime2 NULL,
        [ModifiedBy] nvarchar(max) NULL,
        CONSTRAINT [PK_Tenants] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215062545_InitialCreate'
)
BEGIN
    CREATE TABLE [Themes] (
        [Id] int NOT NULL IDENTITY,
        [TenantId] int NULL,
        [BrandName] nvarchar(max) NOT NULL,
        [PrimaryColor] nvarchar(max) NOT NULL,
        [SidebarColor] nvarchar(max) NOT NULL,
        [BackgroundColor] nvarchar(max) NOT NULL,
        [TextColor] nvarchar(max) NOT NULL,
        [FontFamily] nvarchar(max) NOT NULL,
        [BorderRadius] int NOT NULL,
        [Mode] nvarchar(max) NOT NULL,
        [SecondaryColor] nvarchar(max) NOT NULL,
        [AccentColor] nvarchar(max) NOT NULL,
        [HeaderColor] nvarchar(max) NOT NULL,
        [ButtonColor] nvarchar(max) NOT NULL,
        [ButtonTextColor] nvarchar(max) NOT NULL,
        [FontSize] int NOT NULL,
        [LogoFileId] int NULL,
        [FaviconFileId] int NULL,
        [LoginMessage] nvarchar(max) NULL,
        [CreatedDate] datetime2 NOT NULL,
        [CreatedBy] nvarchar(max) NULL,
        [ModifiedDate] datetime2 NULL,
        [ModifiedBy] nvarchar(max) NULL,
        CONSTRAINT [PK_Themes] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215062545_InitialCreate'
)
BEGIN
    CREATE TABLE [Tickets] (
        [Id] int NOT NULL IDENTITY,
        [AssignedToId] nvarchar(max) NULL,
        [AssignedToName] nvarchar(max) NULL,
        [TenantId] int NOT NULL,
        [Subject] nvarchar(max) NOT NULL,
        [Category] nvarchar(max) NOT NULL,
        [Priority] int NOT NULL,
        [Status] int NOT NULL,
        [CreatedDate] datetime2 NOT NULL,
        [CreatedBy] nvarchar(max) NULL,
        [ModifiedDate] datetime2 NULL,
        [ModifiedBy] nvarchar(max) NULL,
        CONSTRAINT [PK_Tickets] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215062545_InitialCreate'
)
BEGIN
    CREATE TABLE [AspNetRoleClaims] (
        [Id] int NOT NULL IDENTITY,
        [RoleId] nvarchar(450) NOT NULL,
        [ClaimType] nvarchar(max) NULL,
        [ClaimValue] nvarchar(max) NULL,
        CONSTRAINT [PK_AspNetRoleClaims] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_AspNetRoleClaims_AspNetRoles_RoleId] FOREIGN KEY ([RoleId]) REFERENCES [AspNetRoles] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215062545_InitialCreate'
)
BEGIN
    CREATE TABLE [AspNetUserClaims] (
        [Id] int NOT NULL IDENTITY,
        [UserId] nvarchar(450) NOT NULL,
        [ClaimType] nvarchar(max) NULL,
        [ClaimValue] nvarchar(max) NULL,
        CONSTRAINT [PK_AspNetUserClaims] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_AspNetUserClaims_AspNetUsers_UserId] FOREIGN KEY ([UserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215062545_InitialCreate'
)
BEGIN
    CREATE TABLE [AspNetUserLogins] (
        [LoginProvider] nvarchar(450) NOT NULL,
        [ProviderKey] nvarchar(450) NOT NULL,
        [ProviderDisplayName] nvarchar(max) NULL,
        [UserId] nvarchar(450) NOT NULL,
        CONSTRAINT [PK_AspNetUserLogins] PRIMARY KEY ([LoginProvider], [ProviderKey]),
        CONSTRAINT [FK_AspNetUserLogins_AspNetUsers_UserId] FOREIGN KEY ([UserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215062545_InitialCreate'
)
BEGIN
    CREATE TABLE [AspNetUserRoles] (
        [UserId] nvarchar(450) NOT NULL,
        [RoleId] nvarchar(450) NOT NULL,
        CONSTRAINT [PK_AspNetUserRoles] PRIMARY KEY ([UserId], [RoleId]),
        CONSTRAINT [FK_AspNetUserRoles_AspNetRoles_RoleId] FOREIGN KEY ([RoleId]) REFERENCES [AspNetRoles] ([Id]) ON DELETE CASCADE,
        CONSTRAINT [FK_AspNetUserRoles_AspNetUsers_UserId] FOREIGN KEY ([UserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215062545_InitialCreate'
)
BEGIN
    CREATE TABLE [AspNetUserTokens] (
        [UserId] nvarchar(450) NOT NULL,
        [LoginProvider] nvarchar(450) NOT NULL,
        [Name] nvarchar(450) NOT NULL,
        [Value] nvarchar(max) NULL,
        CONSTRAINT [PK_AspNetUserTokens] PRIMARY KEY ([UserId], [LoginProvider], [Name]),
        CONSTRAINT [FK_AspNetUserTokens_AspNetUsers_UserId] FOREIGN KEY ([UserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215062545_InitialCreate'
)
BEGIN
    CREATE TABLE [Employees] (
        [Id] int NOT NULL IDENTITY,
        [TenantId] int NOT NULL,
        [BranchId] int NOT NULL,
        [FullName] nvarchar(max) NOT NULL,
        [Mobile] nvarchar(max) NULL,
        [Designation] nvarchar(max) NOT NULL,
        [CommissionPercent] decimal(18,2) NOT NULL,
        [ShiftStart] time NULL,
        [ShiftEnd] time NULL,
        [WeeklyOff] int NULL,
        [SalaryKind] int NOT NULL,
        [SalaryAmount] decimal(18,2) NOT NULL,
        [Allowance] decimal(18,2) NOT NULL,
        [MonthlyTarget] decimal(18,2) NOT NULL,
        [TargetIncentive] decimal(18,2) NOT NULL,
        [UserId] nvarchar(max) NULL,
        [IsActive] bit NOT NULL,
        [Code] nvarchar(max) NOT NULL,
        [Email] nvarchar(max) NULL,
        [JoinedOn] date NULL,
        [LeftOn] date NULL,
        [Address] nvarchar(max) NULL,
        [EmergencyContact] nvarchar(max) NULL,
        [Skills] nvarchar(max) NULL,
        [PhotoFileId] int NULL,
        [ShiftId] int NULL,
        [EligibleServices] nvarchar(max) NOT NULL,
        [CreatedDate] datetime2 NOT NULL,
        [CreatedBy] nvarchar(max) NULL,
        [ModifiedDate] datetime2 NULL,
        [ModifiedBy] nvarchar(max) NULL,
        CONSTRAINT [PK_Employees] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_Employees_Branches_BranchId] FOREIGN KEY ([BranchId]) REFERENCES [Branches] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215062545_InitialCreate'
)
BEGIN
    CREATE TABLE [Expenses] (
        [Id] int NOT NULL IDENTITY,
        [TenantId] int NOT NULL,
        [BranchId] int NOT NULL,
        [Date] date NOT NULL,
        [Category] nvarchar(max) NOT NULL,
        [Amount] decimal(18,2) NOT NULL,
        [Mode] int NOT NULL,
        [Note] nvarchar(max) NULL,
        [Monthly] bit NOT NULL,
        [Status] int NOT NULL,
        [AttachmentFileId] int NULL,
        [CreatedDate] datetime2 NOT NULL,
        [CreatedBy] nvarchar(max) NULL,
        [ModifiedDate] datetime2 NULL,
        [ModifiedBy] nvarchar(max) NULL,
        CONSTRAINT [PK_Expenses] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_Expenses_Amount] CHECK ([Amount] > 0),
        CONSTRAINT [FK_Expenses_Branches_BranchId] FOREIGN KEY ([BranchId]) REFERENCES [Branches] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215062545_InitialCreate'
)
BEGIN
    CREATE TABLE [CreditNoteLines] (
        [Id] int NOT NULL IDENTITY,
        [TenantId] int NOT NULL,
        [CreditNoteId] int NOT NULL,
        [InvoiceLineId] int NOT NULL,
        [Description] nvarchar(max) NOT NULL,
        [Quantity] decimal(18,2) NOT NULL,
        [Total] decimal(18,2) NOT NULL,
        [CreatedDate] datetime2 NOT NULL,
        [CreatedBy] nvarchar(max) NULL,
        [ModifiedDate] datetime2 NULL,
        [ModifiedBy] nvarchar(max) NULL,
        CONSTRAINT [PK_CreditNoteLines] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_CreditNoteLines_CreditNotes_CreditNoteId] FOREIGN KEY ([CreditNoteId]) REFERENCES [CreditNotes] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215062545_InitialCreate'
)
BEGIN
    CREATE TABLE [Invoices] (
        [Id] int NOT NULL IDENTITY,
        [TenantId] int NOT NULL,
        [BranchId] int NOT NULL,
        [CustomerId] int NULL,
        [AppointmentId] int NULL,
        [Sequence] int NOT NULL,
        [Number] nvarchar(450) NOT NULL,
        [RequestId] uniqueidentifier NOT NULL,
        [Status] int NOT NULL,
        [SubTotal] decimal(18,2) NOT NULL,
        [Discount] decimal(18,2) NOT NULL,
        [Taxable] decimal(18,2) NOT NULL,
        [Cgst] decimal(18,2) NOT NULL,
        [Sgst] decimal(18,2) NOT NULL,
        [Total] decimal(18,2) NOT NULL,
        [Paid] decimal(18,2) NOT NULL,
        [PointsEarned] int NOT NULL,
        [PointsRedeemed] int NOT NULL,
        [CouponCode] nvarchar(max) NULL,
        [RefundedUtc] datetime2 NULL,
        [Credited] decimal(18,2) NOT NULL,
        [CreditedTaxable] decimal(18,2) NOT NULL,
        [Igst] decimal(18,2) NOT NULL,
        [ShareToken] uniqueidentifier NOT NULL,
        [RowVersion] rowversion NULL,
        [CreatedDate] datetime2 NOT NULL,
        [CreatedBy] nvarchar(max) NULL,
        [ModifiedDate] datetime2 NULL,
        [ModifiedBy] nvarchar(max) NULL,
        CONSTRAINT [PK_Invoices] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_Invoices_Amounts] CHECK ([Total] >= 0 AND [Paid] >= 0),
        CONSTRAINT [FK_Invoices_Branches_BranchId] FOREIGN KEY ([BranchId]) REFERENCES [Branches] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_Invoices_Customers_CustomerId] FOREIGN KEY ([CustomerId]) REFERENCES [Customers] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215062545_InitialCreate'
)
BEGIN
    CREATE TABLE [LoyaltyTransactions] (
        [Id] int NOT NULL IDENTITY,
        [TenantId] int NOT NULL,
        [CustomerId] int NOT NULL,
        [Points] int NOT NULL,
        [Reason] nvarchar(max) NOT NULL,
        [InvoiceId] int NULL,
        [CreatedDate] datetime2 NOT NULL,
        [CreatedBy] nvarchar(max) NULL,
        [ModifiedDate] datetime2 NULL,
        [ModifiedBy] nvarchar(max) NULL,
        CONSTRAINT [PK_LoyaltyTransactions] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_LoyaltyTransactions_Customers_CustomerId] FOREIGN KEY ([CustomerId]) REFERENCES [Customers] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215062545_InitialCreate'
)
BEGIN
    CREATE TABLE [Memberships] (
        [Id] int NOT NULL IDENTITY,
        [TenantId] int NOT NULL,
        [CustomerId] int NOT NULL,
        [PlanId] int NOT NULL,
        [InvoiceId] int NOT NULL,
        [StartsOn] date NOT NULL,
        [EndsOn] date NOT NULL,
        [SessionsLeft] int NULL,
        [Status] int NOT NULL,
        [FrozenOn] date NULL,
        [RowVersion] rowversion NULL,
        [CreatedDate] datetime2 NOT NULL,
        [CreatedBy] nvarchar(max) NULL,
        [ModifiedDate] datetime2 NULL,
        [ModifiedBy] nvarchar(max) NULL,
        CONSTRAINT [PK_Memberships] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_Memberships_Customers_CustomerId] FOREIGN KEY ([CustomerId]) REFERENCES [Customers] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_Memberships_MembershipPlans_PlanId] FOREIGN KEY ([PlanId]) REFERENCES [MembershipPlans] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215062545_InitialCreate'
)
BEGIN
    CREATE TABLE [SubscriptionInvoices] (
        [Id] int NOT NULL IDENTITY,
        [TenantId] int NOT NULL,
        [PlanId] int NOT NULL,
        [SubscriptionId] int NULL,
        [Kind] int NOT NULL,
        [Price] decimal(18,2) NOT NULL,
        [Credit] decimal(18,2) NOT NULL,
        [Discount] decimal(18,2) NOT NULL,
        [Tax] decimal(18,2) NOT NULL,
        [Total] decimal(18,2) NOT NULL,
        [CouponCode] nvarchar(max) NULL,
        [Status] int NOT NULL,
        [PaidBy] nvarchar(max) NULL,
        [PaidUtc] datetime2 NULL,
        [Reference] nvarchar(max) NULL,
        [CreatedDate] datetime2 NOT NULL,
        [CreatedBy] nvarchar(max) NULL,
        [ModifiedDate] datetime2 NULL,
        [ModifiedBy] nvarchar(max) NULL,
        CONSTRAINT [PK_SubscriptionInvoices] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_SubscriptionInvoices_Plans_PlanId] FOREIGN KEY ([PlanId]) REFERENCES [Plans] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215062545_InitialCreate'
)
BEGIN
    CREATE TABLE [Subscriptions] (
        [Id] int NOT NULL IDENTITY,
        [TenantId] int NOT NULL,
        [PlanId] int NOT NULL,
        [StartsOn] date NOT NULL,
        [EndsOn] date NULL,
        [GraceDays] int NOT NULL,
        [Amount] decimal(18,2) NOT NULL,
        [TaxAmount] decimal(18,2) NOT NULL,
        [IsTrial] bit NOT NULL,
        [CancelledOn] date NULL,
        [MaxBranches] int NULL,
        [MaxStaff] int NULL,
        [MaxCustomers] int NULL,
        [MaxAppointments] int NULL,
        [MaxStorageMb] int NULL,
        [Features] nvarchar(max) NOT NULL,
        [CreatedDate] datetime2 NOT NULL,
        [CreatedBy] nvarchar(max) NULL,
        [ModifiedDate] datetime2 NULL,
        [ModifiedBy] nvarchar(max) NULL,
        CONSTRAINT [PK_Subscriptions] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_Subscriptions_Plans_PlanId] FOREIGN KEY ([PlanId]) REFERENCES [Plans] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215062545_InitialCreate'
)
BEGIN
    CREATE TABLE [ServiceMaterials] (
        [Id] int NOT NULL IDENTITY,
        [TenantId] int NOT NULL,
        [ServiceId] int NOT NULL,
        [ProductId] int NOT NULL,
        [Amount] decimal(18,2) NOT NULL,
        [CreatedDate] datetime2 NOT NULL,
        [CreatedBy] nvarchar(max) NULL,
        [ModifiedDate] datetime2 NULL,
        [ModifiedBy] nvarchar(max) NULL,
        CONSTRAINT [PK_ServiceMaterials] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_ServiceMaterials_Products_ProductId] FOREIGN KEY ([ProductId]) REFERENCES [Products] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215062545_InitialCreate'
)
BEGIN
    CREATE TABLE [Stocks] (
        [Id] int NOT NULL IDENTITY,
        [TenantId] int NOT NULL,
        [BranchId] int NOT NULL,
        [ProductId] int NOT NULL,
        [Quantity] decimal(18,4) NOT NULL,
        [RowVersion] rowversion NULL,
        [CreatedDate] datetime2 NOT NULL,
        [CreatedBy] nvarchar(max) NULL,
        [ModifiedDate] datetime2 NULL,
        [ModifiedBy] nvarchar(max) NULL,
        CONSTRAINT [PK_Stocks] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_Stocks_Quantity] CHECK ([Quantity] >= 0),
        CONSTRAINT [FK_Stocks_Products_ProductId] FOREIGN KEY ([ProductId]) REFERENCES [Products] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215062545_InitialCreate'
)
BEGIN
    CREATE TABLE [Purchases] (
        [Id] int NOT NULL IDENTITY,
        [TenantId] int NOT NULL,
        [BranchId] int NOT NULL,
        [SupplierId] int NOT NULL,
        [BillNumber] nvarchar(max) NULL,
        [Date] date NOT NULL,
        [Status] int NOT NULL,
        [SubTotal] decimal(18,2) NOT NULL,
        [Discount] decimal(18,2) NOT NULL,
        [Tax] decimal(18,2) NOT NULL,
        [Total] decimal(18,2) NOT NULL,
        [Returned] decimal(18,2) NOT NULL,
        [Paid] decimal(18,2) NOT NULL,
        [CreatedDate] datetime2 NOT NULL,
        [CreatedBy] nvarchar(max) NULL,
        [ModifiedDate] datetime2 NULL,
        [ModifiedBy] nvarchar(max) NULL,
        CONSTRAINT [PK_Purchases] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_Purchases_Branches_BranchId] FOREIGN KEY ([BranchId]) REFERENCES [Branches] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_Purchases_Suppliers_SupplierId] FOREIGN KEY ([SupplierId]) REFERENCES [Suppliers] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215062545_InitialCreate'
)
BEGIN
    CREATE TABLE [TicketReplies] (
        [Id] int NOT NULL IDENTITY,
        [TenantId] int NOT NULL,
        [SupportTicketId] int NOT NULL,
        [Body] nvarchar(max) NOT NULL,
        [FromPlatform] bit NOT NULL,
        [CreatedDate] datetime2 NOT NULL,
        [CreatedBy] nvarchar(max) NULL,
        [ModifiedDate] datetime2 NULL,
        [ModifiedBy] nvarchar(max) NULL,
        CONSTRAINT [PK_TicketReplies] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_TicketReplies_Tickets_SupportTicketId] FOREIGN KEY ([SupportTicketId]) REFERENCES [Tickets] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215062545_InitialCreate'
)
BEGIN
    CREATE TABLE [Advances] (
        [Id] int NOT NULL IDENTITY,
        [TenantId] int NOT NULL,
        [BranchId] int NOT NULL,
        [EmployeeId] int NOT NULL,
        [Date] date NOT NULL,
        [Amount] decimal(18,2) NOT NULL,
        [Recovered] decimal(18,2) NOT NULL,
        [CreatedDate] datetime2 NOT NULL,
        [CreatedBy] nvarchar(max) NULL,
        [ModifiedDate] datetime2 NULL,
        [ModifiedBy] nvarchar(max) NULL,
        CONSTRAINT [PK_Advances] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_Advances_Employees_EmployeeId] FOREIGN KEY ([EmployeeId]) REFERENCES [Employees] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215062545_InitialCreate'
)
BEGIN
    CREATE TABLE [Appointments] (
        [Id] int NOT NULL IDENTITY,
        [TenantId] int NOT NULL,
        [BranchId] int NOT NULL,
        [CustomerId] int NOT NULL,
        [EmployeeId] int NOT NULL,
        [StartUtc] datetime2 NOT NULL,
        [EndUtc] datetime2 NOT NULL,
        [Status] int NOT NULL,
        [Notes] nvarchar(max) NULL,
        [BookedOnline] bit NOT NULL,
        [IsWalkIn] bit NOT NULL,
        [AdvancePaid] decimal(18,2) NOT NULL,
        [RowVersion] rowversion NULL,
        [CreatedDate] datetime2 NOT NULL,
        [CreatedBy] nvarchar(max) NULL,
        [ModifiedDate] datetime2 NULL,
        [ModifiedBy] nvarchar(max) NULL,
        CONSTRAINT [PK_Appointments] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_Appointments_Branches_BranchId] FOREIGN KEY ([BranchId]) REFERENCES [Branches] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_Appointments_Customers_CustomerId] FOREIGN KEY ([CustomerId]) REFERENCES [Customers] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_Appointments_Employees_EmployeeId] FOREIGN KEY ([EmployeeId]) REFERENCES [Employees] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215062545_InitialCreate'
)
BEGIN
    CREATE TABLE [Leaves] (
        [Id] int NOT NULL IDENTITY,
        [TenantId] int NOT NULL,
        [BranchId] int NOT NULL,
        [EmployeeId] int NOT NULL,
        [Type] int NOT NULL,
        [From] date NOT NULL,
        [To] date NOT NULL,
        [Days] decimal(18,2) NOT NULL,
        [Reason] nvarchar(max) NULL,
        [Status] int NOT NULL,
        [CreatedDate] datetime2 NOT NULL,
        [CreatedBy] nvarchar(max) NULL,
        [ModifiedDate] datetime2 NULL,
        [ModifiedBy] nvarchar(max) NULL,
        CONSTRAINT [PK_Leaves] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_Leaves_Employees_EmployeeId] FOREIGN KEY ([EmployeeId]) REFERENCES [Employees] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215062545_InitialCreate'
)
BEGIN
    CREATE TABLE [Payslips] (
        [Id] int NOT NULL IDENTITY,
        [TenantId] int NOT NULL,
        [BranchId] int NOT NULL,
        [EmployeeId] int NOT NULL,
        [Year] int NOT NULL,
        [Month] int NOT NULL,
        [DaysPresent] decimal(18,2) NOT NULL,
        [PaidLeaveDays] decimal(18,2) NOT NULL,
        [UnpaidLeaveDays] decimal(18,2) NOT NULL,
        [HoursWorked] decimal(18,2) NOT NULL,
        [Basic] decimal(18,2) NOT NULL,
        [Allowance] decimal(18,2) NOT NULL,
        [Overtime] decimal(18,2) NOT NULL,
        [Commission] decimal(18,2) NOT NULL,
        [Incentive] decimal(18,2) NOT NULL,
        [Bonus] decimal(18,2) NOT NULL,
        [LeaveDeduction] decimal(18,2) NOT NULL,
        [OtherDeduction] decimal(18,2) NOT NULL,
        [AdvanceRecovery] decimal(18,2) NOT NULL,
        [Net] decimal(18,2) NOT NULL,
        [Status] int NOT NULL,
        [PaidOn] date NULL,
        [PaidMode] int NULL,
        [RowVersion] rowversion NULL,
        [CreatedDate] datetime2 NOT NULL,
        [CreatedBy] nvarchar(max) NULL,
        [ModifiedDate] datetime2 NULL,
        [ModifiedBy] nvarchar(max) NULL,
        CONSTRAINT [PK_Payslips] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_Payslips_Employees_EmployeeId] FOREIGN KEY ([EmployeeId]) REFERENCES [Employees] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215062545_InitialCreate'
)
BEGIN
    CREATE TABLE [Reviews] (
        [Id] int NOT NULL IDENTITY,
        [TenantId] int NOT NULL,
        [BranchId] int NOT NULL,
        [CustomerId] int NOT NULL,
        [AppointmentId] int NOT NULL,
        [EmployeeId] int NOT NULL,
        [Rating] int NOT NULL,
        [Comment] nvarchar(max) NULL,
        [CreatedDate] datetime2 NOT NULL,
        [CreatedBy] nvarchar(max) NULL,
        [ModifiedDate] datetime2 NULL,
        [ModifiedBy] nvarchar(max) NULL,
        CONSTRAINT [PK_Reviews] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_Reviews_Customers_CustomerId] FOREIGN KEY ([CustomerId]) REFERENCES [Customers] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_Reviews_Employees_EmployeeId] FOREIGN KEY ([EmployeeId]) REFERENCES [Employees] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215062545_InitialCreate'
)
BEGIN
    CREATE TABLE [ShiftAssignments] (
        [Id] int NOT NULL IDENTITY,
        [TenantId] int NOT NULL,
        [BranchId] int NOT NULL,
        [EmployeeId] int NOT NULL,
        [ShiftId] int NOT NULL,
        [From] date NOT NULL,
        [To] date NOT NULL,
        [CreatedDate] datetime2 NOT NULL,
        [CreatedBy] nvarchar(max) NULL,
        [ModifiedDate] datetime2 NULL,
        [ModifiedBy] nvarchar(max) NULL,
        CONSTRAINT [PK_ShiftAssignments] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_ShiftAssignments_Employees_EmployeeId] FOREIGN KEY ([EmployeeId]) REFERENCES [Employees] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_ShiftAssignments_Shifts_ShiftId] FOREIGN KEY ([ShiftId]) REFERENCES [Shifts] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215062545_InitialCreate'
)
BEGIN
    CREATE TABLE [InvoiceLines] (
        [Id] int NOT NULL IDENTITY,
        [TenantId] int NOT NULL,
        [InvoiceId] int NOT NULL,
        [Kind] int NOT NULL,
        [ItemId] int NOT NULL,
        [Description] nvarchar(max) NOT NULL,
        [EmployeeId] int NULL,
        [Quantity] decimal(18,2) NOT NULL,
        [UnitPrice] decimal(18,2) NOT NULL,
        [Discount] decimal(18,2) NOT NULL,
        [GstPercent] decimal(18,2) NOT NULL,
        [Taxable] decimal(18,2) NOT NULL,
        [Tax] decimal(18,2) NOT NULL,
        [Total] decimal(18,2) NOT NULL,
        [Commission] decimal(18,2) NOT NULL,
        [PayslipId] int NULL,
        [MembershipId] int NULL,
        [SessionsUsed] int NOT NULL,
        [ReversedPayslipId] int NULL,
        [CreditedQuantity] decimal(18,2) NOT NULL,
        [CreditedTaxable] decimal(18,2) NOT NULL,
        [CreditedTax] decimal(18,2) NOT NULL,
        [CreatedDate] datetime2 NOT NULL,
        [CreatedBy] nvarchar(max) NULL,
        [ModifiedDate] datetime2 NULL,
        [ModifiedBy] nvarchar(max) NULL,
        CONSTRAINT [PK_InvoiceLines] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_InvoiceLines_Invoices_InvoiceId] FOREIGN KEY ([InvoiceId]) REFERENCES [Invoices] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215062545_InitialCreate'
)
BEGIN
    CREATE TABLE [Payments] (
        [Id] int NOT NULL IDENTITY,
        [TenantId] int NOT NULL,
        [InvoiceId] int NOT NULL,
        [Mode] int NOT NULL,
        [Amount] decimal(18,2) NOT NULL,
        [Reference] nvarchar(max) NULL,
        [CreatedDate] datetime2 NOT NULL,
        [CreatedBy] nvarchar(max) NULL,
        [ModifiedDate] datetime2 NULL,
        [ModifiedBy] nvarchar(max) NULL,
        CONSTRAINT [PK_Payments] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_Payments_Invoices_InvoiceId] FOREIGN KEY ([InvoiceId]) REFERENCES [Invoices] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215062545_InitialCreate'
)
BEGIN
    CREATE TABLE [PurchaseLines] (
        [Id] int NOT NULL IDENTITY,
        [TenantId] int NOT NULL,
        [PurchaseId] int NOT NULL,
        [ProductId] int NOT NULL,
        [Quantity] decimal(18,4) NOT NULL,
        [UnitCost] decimal(18,2) NOT NULL,
        [GstPercent] decimal(18,2) NOT NULL,
        [Total] decimal(18,2) NOT NULL,
        [ReturnedQuantity] decimal(18,4) NOT NULL,
        [BatchNumber] nvarchar(max) NULL,
        [ExpiryDate] date NULL,
        [CreatedDate] datetime2 NOT NULL,
        [CreatedBy] nvarchar(max) NULL,
        [ModifiedDate] datetime2 NULL,
        [ModifiedBy] nvarchar(max) NULL,
        CONSTRAINT [PK_PurchaseLines] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_PurchaseLines_Products_ProductId] FOREIGN KEY ([ProductId]) REFERENCES [Products] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_PurchaseLines_Purchases_PurchaseId] FOREIGN KEY ([PurchaseId]) REFERENCES [Purchases] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215062545_InitialCreate'
)
BEGIN
    CREATE TABLE [AppointmentItems] (
        [Id] int NOT NULL IDENTITY,
        [TenantId] int NOT NULL,
        [AppointmentId] int NOT NULL,
        [ServiceId] int NOT NULL,
        [CreatedDate] datetime2 NOT NULL,
        [CreatedBy] nvarchar(max) NULL,
        [ModifiedDate] datetime2 NULL,
        [ModifiedBy] nvarchar(max) NULL,
        CONSTRAINT [PK_AppointmentItems] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_AppointmentItems_Appointments_AppointmentId] FOREIGN KEY ([AppointmentId]) REFERENCES [Appointments] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_AppointmentItems_Services_ServiceId] FOREIGN KEY ([ServiceId]) REFERENCES [Services] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215062545_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Advances_EmployeeId] ON [Advances] ([EmployeeId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215062545_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_AppointmentItems_AppointmentId] ON [AppointmentItems] ([AppointmentId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215062545_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_AppointmentItems_ServiceId] ON [AppointmentItems] ([ServiceId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215062545_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Appointments_BranchId] ON [Appointments] ([BranchId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215062545_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Appointments_CustomerId] ON [Appointments] ([CustomerId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215062545_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Appointments_EmployeeId] ON [Appointments] ([EmployeeId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215062545_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Appointments_TenantId_EmployeeId_StartUtc] ON [Appointments] ([TenantId], [EmployeeId], [StartUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215062545_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_AspNetRoleClaims_RoleId] ON [AspNetRoleClaims] ([RoleId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215062545_InitialCreate'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [RoleNameIndex] ON [AspNetRoles] ([NormalizedName]) WHERE [NormalizedName] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215062545_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_AspNetUserClaims_UserId] ON [AspNetUserClaims] ([UserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215062545_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_AspNetUserLogins_UserId] ON [AspNetUserLogins] ([UserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215062545_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_AspNetUserRoles_RoleId] ON [AspNetUserRoles] ([RoleId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215062545_InitialCreate'
)
BEGIN
    CREATE INDEX [EmailIndex] ON [AspNetUsers] ([NormalizedEmail]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215062545_InitialCreate'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [UserNameIndex] ON [AspNetUsers] ([NormalizedUserName]) WHERE [NormalizedUserName] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215062545_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Attendances_EmployeeId_Date] ON [Attendances] ([EmployeeId], [Date]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215062545_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_AuditLogs_TenantId_CreatedDate] ON [AuditLogs] ([TenantId], [CreatedDate]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215062545_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_CashDays_BranchId_Date] ON [CashDays] ([BranchId], [Date]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215062545_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Categories_TenantId_Kind_Name] ON [Categories] ([TenantId], [Kind], [Name]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215062545_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Coupons_TenantId_Code] ON [Coupons] ([TenantId], [Code]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215062545_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_CreditNoteLines_CreditNoteId] ON [CreditNoteLines] ([CreditNoteId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215062545_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_CreditNotes_TenantId_Sequence] ON [CreditNotes] ([TenantId], [Sequence]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215062545_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Customers_TenantId_Mobile] ON [Customers] ([TenantId], [Mobile]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215062545_InitialCreate'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_Customers_TenantId_ReferralCode] ON [Customers] ([TenantId], [ReferralCode]) WHERE [ReferralCode] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215062545_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Employees_BranchId] ON [Employees] ([BranchId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215062545_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Expenses_BranchId] ON [Expenses] ([BranchId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215062545_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Files_TenantId_Kind_OwnerId] ON [Files] ([TenantId], [Kind], [OwnerId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215062545_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Holidays_TenantId_BranchId_Date] ON [Holidays] ([TenantId], [BranchId], [Date]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215062545_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_InvoiceLines_InvoiceId] ON [InvoiceLines] ([InvoiceId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215062545_InitialCreate'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_Invoices_AppointmentId] ON [Invoices] ([AppointmentId]) WHERE [AppointmentId] IS NOT NULL AND [Status] = 0');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215062545_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Invoices_BranchId] ON [Invoices] ([BranchId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215062545_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Invoices_CustomerId] ON [Invoices] ([CustomerId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215062545_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Invoices_ShareToken] ON [Invoices] ([ShareToken]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215062545_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Invoices_TenantId_Number] ON [Invoices] ([TenantId], [Number]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215062545_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Invoices_TenantId_RequestId] ON [Invoices] ([TenantId], [RequestId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215062545_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Leaves_EmployeeId] ON [Leaves] ([EmployeeId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215062545_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Logins_UserId_CreatedDate] ON [Logins] ([UserId], [CreatedDate]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215062545_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_LoyaltyTransactions_CustomerId] ON [LoyaltyTransactions] ([CustomerId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215062545_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_LoyaltyTransactions_TenantId_CustomerId] ON [LoyaltyTransactions] ([TenantId], [CustomerId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215062545_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Memberships_CustomerId] ON [Memberships] ([CustomerId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215062545_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Memberships_PlanId] ON [Memberships] ([PlanId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215062545_InitialCreate'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_Messages_DedupeKey] ON [Messages] ([DedupeKey]) WHERE [DedupeKey] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215062545_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Messages_Status_NextAttemptUtc] ON [Messages] ([Status], [NextAttemptUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215062545_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_PaymentLogs_EventId] ON [PaymentLogs] ([EventId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215062545_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_PaymentOrders_ProviderOrderId] ON [PaymentOrders] ([ProviderOrderId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215062545_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Payments_InvoiceId] ON [Payments] ([InvoiceId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215062545_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Payslips_EmployeeId_Year_Month] ON [Payslips] ([EmployeeId], [Year], [Month]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215062545_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Plans_Code] ON [Plans] ([Code]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215062545_InitialCreate'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_Products_TenantId_Barcode] ON [Products] ([TenantId], [Barcode]) WHERE [Barcode] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215062545_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Products_TenantId_Sku] ON [Products] ([TenantId], [Sku]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215062545_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_PurchaseLines_ProductId] ON [PurchaseLines] ([ProductId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215062545_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_PurchaseLines_PurchaseId] ON [PurchaseLines] ([PurchaseId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215062545_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Purchases_BranchId] ON [Purchases] ([BranchId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215062545_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Purchases_SupplierId] ON [Purchases] ([SupplierId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215062545_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Reviews_AppointmentId] ON [Reviews] ([AppointmentId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215062545_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Reviews_CustomerId] ON [Reviews] ([CustomerId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215062545_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Reviews_EmployeeId] ON [Reviews] ([EmployeeId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215062545_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_ServiceBranches_ServiceId_BranchId] ON [ServiceBranches] ([ServiceId], [BranchId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215062545_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_ServiceMaterials_ProductId] ON [ServiceMaterials] ([ProductId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215062545_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_ServiceMaterials_ServiceId_ProductId] ON [ServiceMaterials] ([ServiceId], [ProductId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215062545_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_ShiftAssignments_EmployeeId] ON [ShiftAssignments] ([EmployeeId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215062545_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_ShiftAssignments_ShiftId] ON [ShiftAssignments] ([ShiftId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215062545_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Stocks_BranchId_ProductId] ON [Stocks] ([BranchId], [ProductId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215062545_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Stocks_ProductId] ON [Stocks] ([ProductId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215062545_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_SubscriptionCoupons_Code] ON [SubscriptionCoupons] ([Code]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215062545_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_SubscriptionInvoices_PlanId] ON [SubscriptionInvoices] ([PlanId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215062545_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_SubscriptionInvoices_TenantId_CreatedDate] ON [SubscriptionInvoices] ([TenantId], [CreatedDate]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215062545_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Subscriptions_PlanId] ON [Subscriptions] ([PlanId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215062545_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Subscriptions_TenantId_StartsOn] ON [Subscriptions] ([TenantId], [StartsOn]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215062545_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Tenants_Slug] ON [Tenants] ([Slug]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215062545_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Themes_TenantId] ON [Themes] ([TenantId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215062545_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_TicketReplies_SupportTicketId] ON [TicketReplies] ([SupportTicketId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215062545_InitialCreate'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261215062545_InitialCreate', N'9.0.11');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215130849_KhataLedger'
)
BEGIN
    ALTER TABLE [Customers] ADD [CreditLimit] decimal(18,2) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215130849_KhataLedger'
)
BEGIN
    CREATE TABLE [KhataPages] (
        [Id] int NOT NULL IDENTITY,
        [TenantId] int NOT NULL,
        [Label] nvarchar(120) NOT NULL,
        [FileId] int NULL,
        [Source] nvarchar(max) NOT NULL,
        [Engine] nvarchar(max) NULL,
        [RawText] nvarchar(max) NULL,
        [Note] nvarchar(max) NULL,
        [Status] int NOT NULL,
        [PostedUtc] datetime2 NULL,
        [CreatedDate] datetime2 NOT NULL,
        [CreatedBy] nvarchar(max) NULL,
        [ModifiedDate] datetime2 NULL,
        [ModifiedBy] nvarchar(max) NULL,
        CONSTRAINT [PK_KhataPages] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215130849_KhataLedger'
)
BEGIN
    CREATE TABLE [LedgerEntries] (
        [Id] int NOT NULL IDENTITY,
        [TenantId] int NOT NULL,
        [CustomerId] int NOT NULL,
        [EntryDate] date NOT NULL,
        [Kind] int NOT NULL,
        [Debit] decimal(18,2) NOT NULL,
        [Credit] decimal(18,2) NOT NULL,
        [Mode] int NULL,
        [Reference] nvarchar(max) NULL,
        [Note] nvarchar(max) NULL,
        [KhataRowId] int NULL,
        [ReversesEntryId] int NULL,
        [CreatedDate] datetime2 NOT NULL,
        [CreatedBy] nvarchar(max) NULL,
        [ModifiedDate] datetime2 NULL,
        [ModifiedBy] nvarchar(max) NULL,
        CONSTRAINT [PK_LedgerEntries] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_LedgerEntries_Amounts] CHECK ([Debit] >= 0 AND [Credit] >= 0 AND ([Debit] > 0 OR [Credit] > 0)),
        CONSTRAINT [FK_LedgerEntries_Customers_CustomerId] FOREIGN KEY ([CustomerId]) REFERENCES [Customers] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215130849_KhataLedger'
)
BEGIN
    CREATE TABLE [KhataRows] (
        [Id] int NOT NULL IDENTITY,
        [TenantId] int NOT NULL,
        [KhataPageId] int NOT NULL,
        [LineNo] int NOT NULL,
        [RawText] nvarchar(max) NULL,
        [Name] nvarchar(120) NOT NULL,
        [Mobile] nvarchar(20) NULL,
        [EntryDate] date NULL,
        [Amount] decimal(18,2) NOT NULL,
        [IsPayment] bit NOT NULL,
        [Confidence] int NOT NULL,
        [CustomerId] int NULL,
        [Status] int NOT NULL,
        [LedgerEntryId] int NULL,
        [CreatedDate] datetime2 NOT NULL,
        [CreatedBy] nvarchar(max) NULL,
        [ModifiedDate] datetime2 NULL,
        [ModifiedBy] nvarchar(max) NULL,
        CONSTRAINT [PK_KhataRows] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_KhataRows_KhataPages_KhataPageId] FOREIGN KEY ([KhataPageId]) REFERENCES [KhataPages] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215130849_KhataLedger'
)
BEGIN
    CREATE INDEX [IX_KhataRows_KhataPageId] ON [KhataRows] ([KhataPageId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215130849_KhataLedger'
)
BEGIN
    CREATE INDEX [IX_KhataRows_TenantId_KhataPageId] ON [KhataRows] ([TenantId], [KhataPageId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215130849_KhataLedger'
)
BEGIN
    CREATE INDEX [IX_LedgerEntries_CustomerId] ON [LedgerEntries] ([CustomerId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215130849_KhataLedger'
)
BEGIN
    CREATE INDEX [IX_LedgerEntries_TenantId_CustomerId_EntryDate] ON [LedgerEntries] ([TenantId], [CustomerId], [EntryDate]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215130849_KhataLedger'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261215130849_KhataLedger', N'9.0.11');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215141331_SalonGrowthFeatures'
)
BEGIN
    ALTER TABLE [Tenants] ADD [AutoRebookPrompts] bit NOT NULL DEFAULT CAST(0 AS bit);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215141331_SalonGrowthFeatures'
)
BEGIN
    ALTER TABLE [Tenants] ADD [AutoReviewRequests] bit NOT NULL DEFAULT CAST(0 AS bit);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215141331_SalonGrowthFeatures'
)
BEGIN
    ALTER TABLE [Tenants] ADD [ChargeLateCancel] bit NOT NULL DEFAULT CAST(0 AS bit);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215141331_SalonGrowthFeatures'
)
BEGIN
    ALTER TABLE [Tenants] ADD [City] nvarchar(max) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215141331_SalonGrowthFeatures'
)
BEGIN
    ALTER TABLE [Tenants] ADD [GoogleReviewUrl] nvarchar(max) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215141331_SalonGrowthFeatures'
)
BEGIN
    ALTER TABLE [Tenants] ADD [ListInDirectory] bit NOT NULL DEFAULT CAST(0 AS bit);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215141331_SalonGrowthFeatures'
)
BEGIN
    ALTER TABLE [Tenants] ADD [NoShowFee] decimal(18,2) NOT NULL DEFAULT 0.0;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215141331_SalonGrowthFeatures'
)
BEGIN
    ALTER TABLE [Services] ADD [RebookAfterDays] int NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215141331_SalonGrowthFeatures'
)
BEGIN
    ALTER TABLE [Reviews] ADD [OwnerReply] nvarchar(max) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215141331_SalonGrowthFeatures'
)
BEGIN
    ALTER TABLE [Reviews] ADD [RepliedUtc] datetime2 NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215141331_SalonGrowthFeatures'
)
BEGIN
    CREATE TABLE [ConsentRecords] (
        [Id] int NOT NULL IDENTITY,
        [TenantId] int NOT NULL,
        [CustomerId] int NOT NULL,
        [TemplateId] int NULL,
        [Title] nvarchar(120) NOT NULL,
        [Body] nvarchar(max) NOT NULL,
        [Questions] nvarchar(max) NOT NULL,
        [Answers] nvarchar(max) NULL,
        [Token] uniqueidentifier NOT NULL,
        [ExpiresUtc] datetime2 NOT NULL,
        [Status] int NOT NULL,
        [SignedName] nvarchar(max) NULL,
        [SignedUtc] datetime2 NULL,
        [SignedFrom] nvarchar(max) NULL,
        [Note] nvarchar(max) NULL,
        [CreatedDate] datetime2 NOT NULL,
        [CreatedBy] nvarchar(max) NULL,
        [ModifiedDate] datetime2 NULL,
        [ModifiedBy] nvarchar(max) NULL,
        CONSTRAINT [PK_ConsentRecords] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_ConsentRecords_Customers_CustomerId] FOREIGN KEY ([CustomerId]) REFERENCES [Customers] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215141331_SalonGrowthFeatures'
)
BEGIN
    CREATE TABLE [ConsentTemplates] (
        [Id] int NOT NULL IDENTITY,
        [TenantId] int NOT NULL,
        [Title] nvarchar(120) NOT NULL,
        [Body] nvarchar(max) NOT NULL,
        [Questions] nvarchar(max) NOT NULL,
        [IsActive] bit NOT NULL,
        [CreatedDate] datetime2 NOT NULL,
        [CreatedBy] nvarchar(max) NULL,
        [ModifiedDate] datetime2 NULL,
        [ModifiedBy] nvarchar(max) NULL,
        CONSTRAINT [PK_ConsentTemplates] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215141331_SalonGrowthFeatures'
)
BEGIN
    CREATE TABLE [GiftCards] (
        [Id] int NOT NULL IDENTITY,
        [TenantId] int NOT NULL,
        [Code] nvarchar(30) NOT NULL,
        [InitialValue] decimal(18,2) NOT NULL,
        [Balance] decimal(18,2) NOT NULL,
        [RecipientName] nvarchar(max) NULL,
        [RecipientMobile] nvarchar(max) NULL,
        [BoughtByCustomerId] int NULL,
        [BranchId] int NULL,
        [SoldMode] int NOT NULL,
        [ExpiresOn] date NULL,
        [IsCancelled] bit NOT NULL,
        [Note] nvarchar(max) NULL,
        [CreatedDate] datetime2 NOT NULL,
        [CreatedBy] nvarchar(max) NULL,
        [ModifiedDate] datetime2 NULL,
        [ModifiedBy] nvarchar(max) NULL,
        CONSTRAINT [PK_GiftCards] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_GiftCards_Balance] CHECK ([Balance] >= 0 AND [Balance] <= [InitialValue])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215141331_SalonGrowthFeatures'
)
BEGIN
    CREATE TABLE [NoShowFees] (
        [Id] int NOT NULL IDENTITY,
        [TenantId] int NOT NULL,
        [BranchId] int NOT NULL,
        [AppointmentId] int NOT NULL,
        [CustomerId] int NOT NULL,
        [Reason] nvarchar(max) NOT NULL,
        [Amount] decimal(18,2) NOT NULL,
        [FromDeposit] decimal(18,2) NOT NULL,
        [FromWallet] decimal(18,2) NOT NULL,
        [Owed] decimal(18,2) NOT NULL,
        [DepositToWallet] decimal(18,2) NOT NULL,
        [LedgerEntryId] int NULL,
        [Status] int NOT NULL,
        [WaivedNote] nvarchar(max) NULL,
        [CreatedDate] datetime2 NOT NULL,
        [CreatedBy] nvarchar(max) NULL,
        [ModifiedDate] datetime2 NULL,
        [ModifiedBy] nvarchar(max) NULL,
        CONSTRAINT [PK_NoShowFees] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_NoShowFees_Customers_CustomerId] FOREIGN KEY ([CustomerId]) REFERENCES [Customers] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215141331_SalonGrowthFeatures'
)
BEGIN
    CREATE TABLE [RebookPrompts] (
        [Id] int NOT NULL IDENTITY,
        [TenantId] int NOT NULL,
        [CustomerId] int NOT NULL,
        [ServiceId] int NOT NULL,
        [How] nvarchar(max) NOT NULL,
        [CreatedDate] datetime2 NOT NULL,
        [CreatedBy] nvarchar(max) NULL,
        [ModifiedDate] datetime2 NULL,
        [ModifiedBy] nvarchar(max) NULL,
        CONSTRAINT [PK_RebookPrompts] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215141331_SalonGrowthFeatures'
)
BEGIN
    CREATE TABLE [ReviewRequests] (
        [Id] int NOT NULL IDENTITY,
        [TenantId] int NOT NULL,
        [AppointmentId] int NOT NULL,
        [CustomerId] int NOT NULL,
        [Token] uniqueidentifier NOT NULL,
        [Status] int NOT NULL,
        [QueuedUtc] datetime2 NULL,
        [ExpiresUtc] datetime2 NOT NULL,
        [CreatedDate] datetime2 NOT NULL,
        [CreatedBy] nvarchar(max) NULL,
        [ModifiedDate] datetime2 NULL,
        [ModifiedBy] nvarchar(max) NULL,
        CONSTRAINT [PK_ReviewRequests] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215141331_SalonGrowthFeatures'
)
BEGIN
    CREATE TABLE [WaitlistEntries] (
        [Id] int NOT NULL IDENTITY,
        [TenantId] int NOT NULL,
        [BranchId] int NOT NULL,
        [CustomerId] int NOT NULL,
        [ServiceId] int NOT NULL,
        [EmployeeId] int NULL,
        [Date] date NOT NULL,
        [FromTime] time NOT NULL,
        [ToTime] time NOT NULL,
        [Notes] nvarchar(max) NULL,
        [Status] int NOT NULL,
        [AddedOnline] bit NOT NULL,
        [AppointmentId] int NULL,
        [NotifiedUtc] datetime2 NULL,
        [CreatedDate] datetime2 NOT NULL,
        [CreatedBy] nvarchar(max) NULL,
        [ModifiedDate] datetime2 NULL,
        [ModifiedBy] nvarchar(max) NULL,
        CONSTRAINT [PK_WaitlistEntries] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_Waitlist_Window] CHECK ([FromTime] < [ToTime]),
        CONSTRAINT [FK_WaitlistEntries_Customers_CustomerId] FOREIGN KEY ([CustomerId]) REFERENCES [Customers] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_WaitlistEntries_Employees_EmployeeId] FOREIGN KEY ([EmployeeId]) REFERENCES [Employees] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_WaitlistEntries_Services_ServiceId] FOREIGN KEY ([ServiceId]) REFERENCES [Services] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215141331_SalonGrowthFeatures'
)
BEGIN
    CREATE TABLE [WalletEntries] (
        [Id] int NOT NULL IDENTITY,
        [TenantId] int NOT NULL,
        [CustomerId] int NOT NULL,
        [Amount] decimal(18,2) NOT NULL,
        [Kind] int NOT NULL,
        [Mode] int NULL,
        [BranchId] int NULL,
        [InvoiceId] int NULL,
        [GiftCardId] int NULL,
        [Note] nvarchar(max) NULL,
        [CreatedDate] datetime2 NOT NULL,
        [CreatedBy] nvarchar(max) NULL,
        [ModifiedDate] datetime2 NULL,
        [ModifiedBy] nvarchar(max) NULL,
        CONSTRAINT [PK_WalletEntries] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_WalletEntries_Amount] CHECK ([Amount] <> 0),
        CONSTRAINT [FK_WalletEntries_Customers_CustomerId] FOREIGN KEY ([CustomerId]) REFERENCES [Customers] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215141331_SalonGrowthFeatures'
)
BEGIN
    CREATE TABLE [ConsentPhotos] (
        [Id] int NOT NULL IDENTITY,
        [TenantId] int NOT NULL,
        [ConsentRecordId] int NOT NULL,
        [FileId] int NOT NULL,
        [Caption] nvarchar(max) NULL,
        [CreatedDate] datetime2 NOT NULL,
        [CreatedBy] nvarchar(max) NULL,
        [ModifiedDate] datetime2 NULL,
        [ModifiedBy] nvarchar(max) NULL,
        CONSTRAINT [PK_ConsentPhotos] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_ConsentPhotos_ConsentRecords_ConsentRecordId] FOREIGN KEY ([ConsentRecordId]) REFERENCES [ConsentRecords] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215141331_SalonGrowthFeatures'
)
BEGIN
    CREATE TABLE [GiftCardEntries] (
        [Id] int NOT NULL IDENTITY,
        [TenantId] int NOT NULL,
        [GiftCardId] int NOT NULL,
        [Amount] decimal(18,2) NOT NULL,
        [Kind] int NOT NULL,
        [InvoiceId] int NULL,
        [Note] nvarchar(max) NULL,
        [CreatedDate] datetime2 NOT NULL,
        [CreatedBy] nvarchar(max) NULL,
        [ModifiedDate] datetime2 NULL,
        [ModifiedBy] nvarchar(max) NULL,
        CONSTRAINT [PK_GiftCardEntries] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_GiftCardEntries_GiftCards_GiftCardId] FOREIGN KEY ([GiftCardId]) REFERENCES [GiftCards] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215141331_SalonGrowthFeatures'
)
BEGIN
    CREATE INDEX [IX_ConsentPhotos_ConsentRecordId] ON [ConsentPhotos] ([ConsentRecordId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215141331_SalonGrowthFeatures'
)
BEGIN
    CREATE INDEX [IX_ConsentRecords_CustomerId] ON [ConsentRecords] ([CustomerId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215141331_SalonGrowthFeatures'
)
BEGIN
    CREATE INDEX [IX_ConsentRecords_TenantId_CustomerId] ON [ConsentRecords] ([TenantId], [CustomerId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215141331_SalonGrowthFeatures'
)
BEGIN
    CREATE UNIQUE INDEX [IX_ConsentRecords_Token] ON [ConsentRecords] ([Token]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215141331_SalonGrowthFeatures'
)
BEGIN
    CREATE INDEX [IX_GiftCardEntries_GiftCardId] ON [GiftCardEntries] ([GiftCardId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215141331_SalonGrowthFeatures'
)
BEGIN
    CREATE UNIQUE INDEX [IX_GiftCards_TenantId_Code] ON [GiftCards] ([TenantId], [Code]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215141331_SalonGrowthFeatures'
)
BEGIN
    CREATE INDEX [IX_NoShowFees_CustomerId] ON [NoShowFees] ([CustomerId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215141331_SalonGrowthFeatures'
)
BEGIN
    CREATE UNIQUE INDEX [IX_NoShowFees_TenantId_AppointmentId] ON [NoShowFees] ([TenantId], [AppointmentId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215141331_SalonGrowthFeatures'
)
BEGIN
    CREATE INDEX [IX_NoShowFees_TenantId_CustomerId] ON [NoShowFees] ([TenantId], [CustomerId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215141331_SalonGrowthFeatures'
)
BEGIN
    CREATE INDEX [IX_RebookPrompts_TenantId_CustomerId_CreatedDate] ON [RebookPrompts] ([TenantId], [CustomerId], [CreatedDate]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215141331_SalonGrowthFeatures'
)
BEGIN
    CREATE UNIQUE INDEX [IX_ReviewRequests_TenantId_AppointmentId] ON [ReviewRequests] ([TenantId], [AppointmentId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215141331_SalonGrowthFeatures'
)
BEGIN
    CREATE UNIQUE INDEX [IX_ReviewRequests_Token] ON [ReviewRequests] ([Token]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215141331_SalonGrowthFeatures'
)
BEGIN
    CREATE INDEX [IX_WaitlistEntries_CustomerId] ON [WaitlistEntries] ([CustomerId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215141331_SalonGrowthFeatures'
)
BEGIN
    CREATE INDEX [IX_WaitlistEntries_EmployeeId] ON [WaitlistEntries] ([EmployeeId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215141331_SalonGrowthFeatures'
)
BEGIN
    CREATE INDEX [IX_WaitlistEntries_ServiceId] ON [WaitlistEntries] ([ServiceId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215141331_SalonGrowthFeatures'
)
BEGIN
    CREATE INDEX [IX_WaitlistEntries_TenantId_BranchId_Date_Status] ON [WaitlistEntries] ([TenantId], [BranchId], [Date], [Status]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215141331_SalonGrowthFeatures'
)
BEGIN
    CREATE INDEX [IX_WalletEntries_CustomerId] ON [WalletEntries] ([CustomerId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215141331_SalonGrowthFeatures'
)
BEGIN
    CREATE INDEX [IX_WalletEntries_TenantId_CustomerId] ON [WalletEntries] ([TenantId], [CustomerId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215141331_SalonGrowthFeatures'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261215141331_SalonGrowthFeatures', N'9.0.11');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215180927_ShopStorefront'
)
BEGIN
    ALTER TABLE [Tenants] ADD [ShopEnabled] bit NOT NULL DEFAULT CAST(0 AS bit);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215180927_ShopStorefront'
)
BEGIN
    ALTER TABLE [Services] ADD [IsFeatured] bit NOT NULL DEFAULT CAST(0 AS bit);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215180927_ShopStorefront'
)
BEGIN
    ALTER TABLE [Products] ADD [Description] nvarchar(max) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215180927_ShopStorefront'
)
BEGIN
    ALTER TABLE [Products] ADD [IsFeatured] bit NOT NULL DEFAULT CAST(0 AS bit);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215180927_ShopStorefront'
)
BEGIN
    ALTER TABLE [Products] ADD [ShowOnline] bit NOT NULL DEFAULT CAST(0 AS bit);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215180927_ShopStorefront'
)
BEGIN
    ALTER TABLE [Branches] ADD [Area] nvarchar(max) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215180927_ShopStorefront'
)
BEGIN
    ALTER TABLE [Branches] ADD [City] nvarchar(max) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215180927_ShopStorefront'
)
BEGIN
    ALTER TABLE [Branches] ADD [Latitude] float NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215180927_ShopStorefront'
)
BEGIN
    ALTER TABLE [Branches] ADD [Longitude] float NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215180927_ShopStorefront'
)
BEGIN
    CREATE TABLE [HairStyles] (
        [Id] int NOT NULL IDENTITY,
        [TenantId] int NOT NULL,
        [Name] nvarchar(max) NOT NULL,
        [Description] nvarchar(max) NULL,
        [Gender] nvarchar(max) NOT NULL,
        [ServiceId] int NULL,
        [IsPopular] bit NOT NULL,
        [IsTrending] bit NOT NULL,
        [IsActive] bit NOT NULL,
        [SortOrder] int NOT NULL,
        [CreatedDate] datetime2 NOT NULL,
        [CreatedBy] nvarchar(max) NULL,
        [ModifiedDate] datetime2 NULL,
        [ModifiedBy] nvarchar(max) NULL,
        CONSTRAINT [PK_HairStyles] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215180927_ShopStorefront'
)
BEGIN
    CREATE TABLE [ItemImages] (
        [Id] int NOT NULL IDENTITY,
        [TenantId] int NOT NULL,
        [Kind] nvarchar(450) NOT NULL,
        [ItemId] int NOT NULL,
        [FileId] int NOT NULL,
        [SortOrder] int NOT NULL,
        [FocalX] decimal(5,4) NOT NULL,
        [FocalY] decimal(5,4) NOT NULL,
        [Zoom] decimal(5,2) NOT NULL,
        [Alt] nvarchar(max) NULL,
        [CreatedDate] datetime2 NOT NULL,
        [CreatedBy] nvarchar(max) NULL,
        [ModifiedDate] datetime2 NULL,
        [ModifiedBy] nvarchar(max) NULL,
        CONSTRAINT [PK_ItemImages] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215180927_ShopStorefront'
)
BEGIN
    CREATE TABLE [ProductBranches] (
        [Id] int NOT NULL IDENTITY,
        [TenantId] int NOT NULL,
        [BranchId] int NOT NULL,
        [ProductId] int NOT NULL,
        [CreatedDate] datetime2 NOT NULL,
        [CreatedBy] nvarchar(max) NULL,
        [ModifiedDate] datetime2 NULL,
        [ModifiedBy] nvarchar(max) NULL,
        CONSTRAINT [PK_ProductBranches] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215180927_ShopStorefront'
)
BEGIN
    CREATE TABLE [ShopOrders] (
        [Id] int NOT NULL IDENTITY,
        [TenantId] int NOT NULL,
        [BranchId] int NOT NULL,
        [CustomerId] int NOT NULL,
        [Number] nvarchar(450) NOT NULL,
        [Status] int NOT NULL,
        [Subtotal] decimal(18,2) NOT NULL,
        [Tax] decimal(18,2) NOT NULL,
        [Total] decimal(18,2) NOT NULL,
        [Notes] nvarchar(max) NULL,
        [RequestId] uniqueidentifier NOT NULL,
        [InvoiceId] int NULL,
        [StatusNote] nvarchar(max) NULL,
        [CreatedDate] datetime2 NOT NULL,
        [CreatedBy] nvarchar(max) NULL,
        [ModifiedDate] datetime2 NULL,
        [ModifiedBy] nvarchar(max) NULL,
        CONSTRAINT [PK_ShopOrders] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_ShopOrders_Customers_CustomerId] FOREIGN KEY ([CustomerId]) REFERENCES [Customers] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215180927_ShopStorefront'
)
BEGIN
    CREATE TABLE [ShopOrderLines] (
        [Id] int NOT NULL IDENTITY,
        [TenantId] int NOT NULL,
        [ShopOrderId] int NOT NULL,
        [ProductId] int NOT NULL,
        [Name] nvarchar(max) NOT NULL,
        [Quantity] decimal(18,2) NOT NULL,
        [UnitPrice] decimal(18,2) NOT NULL,
        [GstPercent] decimal(18,2) NOT NULL,
        [Total] decimal(18,2) NOT NULL,
        [CreatedDate] datetime2 NOT NULL,
        [CreatedBy] nvarchar(max) NULL,
        [ModifiedDate] datetime2 NULL,
        [ModifiedBy] nvarchar(max) NULL,
        CONSTRAINT [PK_ShopOrderLines] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_ShopOrderLines_ShopOrders_ShopOrderId] FOREIGN KEY ([ShopOrderId]) REFERENCES [ShopOrders] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215180927_ShopStorefront'
)
BEGIN
    CREATE INDEX [IX_ItemImages_TenantId_Kind_ItemId_SortOrder] ON [ItemImages] ([TenantId], [Kind], [ItemId], [SortOrder]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215180927_ShopStorefront'
)
BEGIN
    CREATE UNIQUE INDEX [IX_ProductBranches_TenantId_BranchId_ProductId] ON [ProductBranches] ([TenantId], [BranchId], [ProductId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215180927_ShopStorefront'
)
BEGIN
    CREATE INDEX [IX_ShopOrderLines_ShopOrderId] ON [ShopOrderLines] ([ShopOrderId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215180927_ShopStorefront'
)
BEGIN
    CREATE INDEX [IX_ShopOrders_CustomerId] ON [ShopOrders] ([CustomerId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215180927_ShopStorefront'
)
BEGIN
    CREATE UNIQUE INDEX [IX_ShopOrders_TenantId_Number] ON [ShopOrders] ([TenantId], [Number]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215180927_ShopStorefront'
)
BEGIN
    CREATE UNIQUE INDEX [IX_ShopOrders_TenantId_RequestId] ON [ShopOrders] ([TenantId], [RequestId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215180927_ShopStorefront'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261215180927_ShopStorefront', N'9.0.11');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217053957_ShopStockReservations'
)
BEGIN
    ALTER TABLE [ShopOrders] ADD [ReservedUntilUtc] datetime2 NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217053957_ShopStockReservations'
)
BEGIN
    CREATE INDEX [IX_ShopOrders_ReservedUntilUtc] ON [ShopOrders] ([ReservedUntilUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217053957_ShopStockReservations'
)
BEGIN
    CREATE INDEX [IX_ShopOrders_TenantId_BranchId_ReservedUntilUtc_Status] ON [ShopOrders] ([TenantId], [BranchId], [ReservedUntilUtc], [Status]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217053957_ShopStockReservations'
)
BEGIN
    CREATE INDEX [IX_Appointments_TenantId_CreatedDate] ON [Appointments] ([TenantId], [CreatedDate]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217053957_ShopStockReservations'
)
BEGIN
    CREATE INDEX [IX_Appointments_TenantId_CustomerId_StartUtc] ON [Appointments] ([TenantId], [CustomerId], [StartUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217053957_ShopStockReservations'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261217053957_ShopStockReservations', N'9.0.11');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217054740_CustomerPortalPrivacy'
)
BEGIN
    ALTER TABLE [Customers] ADD [DeletionRequestedUtc] datetime2 NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217054740_CustomerPortalPrivacy'
)
BEGIN
    ALTER TABLE [Customers] ADD [PortalSessionStamp] uniqueidentifier NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217054740_CustomerPortalPrivacy'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261217054740_CustomerPortalPrivacy', N'9.0.11');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217060139_CustomerEngagementAndShiftBreaks'
)
BEGIN
    ALTER TABLE [Shifts] ADD [BreakStartsAt] time NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217060139_CustomerEngagementAndShiftBreaks'
)
BEGIN
    ALTER TABLE [Messages] ADD [CustomerId] int NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217060139_CustomerEngagementAndShiftBreaks'
)
BEGIN
    ALTER TABLE [Messages] ADD [RequiresMarketingConsent] bit NOT NULL DEFAULT CAST(0 AS bit);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217060139_CustomerEngagementAndShiftBreaks'
)
BEGIN
    ALTER TABLE [Customers] ADD [EmailVerificationSentUtc] datetime2 NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217060139_CustomerEngagementAndShiftBreaks'
)
BEGIN
    ALTER TABLE [Customers] ADD [VerifiedEmail] nvarchar(max) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217060139_CustomerEngagementAndShiftBreaks'
)
BEGIN
    CREATE TABLE [SavedProducts] (
        [Id] int NOT NULL IDENTITY,
        [TenantId] int NOT NULL,
        [CustomerId] int NOT NULL,
        [ProductId] int NOT NULL,
        [CreatedDate] datetime2 NOT NULL,
        [CreatedBy] nvarchar(max) NULL,
        [ModifiedDate] datetime2 NULL,
        [ModifiedBy] nvarchar(max) NULL,
        CONSTRAINT [PK_SavedProducts] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_SavedProducts_Customers_CustomerId] FOREIGN KEY ([CustomerId]) REFERENCES [Customers] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_SavedProducts_Products_ProductId] FOREIGN KEY ([ProductId]) REFERENCES [Products] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217060139_CustomerEngagementAndShiftBreaks'
)
BEGIN
    CREATE INDEX [IX_SavedProducts_CustomerId] ON [SavedProducts] ([CustomerId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217060139_CustomerEngagementAndShiftBreaks'
)
BEGIN
    CREATE INDEX [IX_SavedProducts_ProductId] ON [SavedProducts] ([ProductId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217060139_CustomerEngagementAndShiftBreaks'
)
BEGIN
    CREATE UNIQUE INDEX [IX_SavedProducts_TenantId_CustomerId_ProductId] ON [SavedProducts] ([TenantId], [CustomerId], [ProductId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217060139_CustomerEngagementAndShiftBreaks'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261217060139_CustomerEngagementAndShiftBreaks', N'9.0.11');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217061050_HairstyleCatalogFilters'
)
BEGIN
    ALTER TABLE [HairStyles] ADD [Category] nvarchar(60) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217061050_HairstyleCatalogFilters'
)
BEGIN
    ALTER TABLE [HairStyles] ADD [HairColor] nvarchar(60) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217061050_HairstyleCatalogFilters'
)
BEGIN
    ALTER TABLE [HairStyles] ADD [HairLength] nvarchar(20) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217061050_HairstyleCatalogFilters'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261217061050_HairstyleCatalogFilters', N'9.0.11');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217063001_CustomerSessionTracking'
)
BEGIN
    CREATE TABLE [CustomerSessions] (
        [Id] int NOT NULL IDENTITY,
        [TenantId] int NOT NULL,
        [CustomerId] int NOT NULL,
        [Key] uniqueidentifier NOT NULL,
        [SecurityStamp] nvarchar(32) NOT NULL,
        [Device] nvarchar(100) NOT NULL,
        [SignedInUtc] datetime2 NOT NULL,
        [ExpiresUtc] datetime2 NOT NULL,
        [RevokedUtc] datetime2 NULL,
        [CreatedDate] datetime2 NOT NULL,
        [CreatedBy] nvarchar(max) NULL,
        [ModifiedDate] datetime2 NULL,
        [ModifiedBy] nvarchar(max) NULL,
        CONSTRAINT [PK_CustomerSessions] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_CustomerSessions_Customers_CustomerId] FOREIGN KEY ([CustomerId]) REFERENCES [Customers] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217063001_CustomerSessionTracking'
)
BEGIN
    CREATE INDEX [IX_CustomerSessions_CustomerId] ON [CustomerSessions] ([CustomerId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217063001_CustomerSessionTracking'
)
BEGIN
    CREATE UNIQUE INDEX [IX_CustomerSessions_Key] ON [CustomerSessions] ([Key]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217063001_CustomerSessionTracking'
)
BEGIN
    CREATE INDEX [IX_CustomerSessions_TenantId_CustomerId_ExpiresUtc] ON [CustomerSessions] ([TenantId], [CustomerId], [ExpiresUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217063001_CustomerSessionTracking'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261217063001_CustomerSessionTracking', N'9.0.11');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217065626_PublicStylistProfiles'
)
BEGIN
    ALTER TABLE [Employees] ADD [PublishStylistProfile] bit NOT NULL DEFAULT CAST(0 AS bit);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217065626_PublicStylistProfiles'
)
BEGIN
    ALTER TABLE [Employees] ADD [StylistDisplayName] nvarchar(100) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217065626_PublicStylistProfiles'
)
BEGIN
    ALTER TABLE [Employees] ADD [StylistExperienceYears] int NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217065626_PublicStylistProfiles'
)
BEGIN
    ALTER TABLE [Employees] ADD [StylistSpecializations] nvarchar(300) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217065626_PublicStylistProfiles'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261217065626_PublicStylistProfiles', N'9.0.11');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217070941_CustomerFavouriteStylists'
)
BEGIN
    CREATE TABLE [SavedStylists] (
        [Id] int NOT NULL IDENTITY,
        [TenantId] int NOT NULL,
        [CustomerId] int NOT NULL,
        [EmployeeId] int NOT NULL,
        [CreatedDate] datetime2 NOT NULL,
        [CreatedBy] nvarchar(max) NULL,
        [ModifiedDate] datetime2 NULL,
        [ModifiedBy] nvarchar(max) NULL,
        CONSTRAINT [PK_SavedStylists] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_SavedStylists_Customers_CustomerId] FOREIGN KEY ([CustomerId]) REFERENCES [Customers] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_SavedStylists_Employees_EmployeeId] FOREIGN KEY ([EmployeeId]) REFERENCES [Employees] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217070941_CustomerFavouriteStylists'
)
BEGIN
    CREATE INDEX [IX_SavedStylists_CustomerId] ON [SavedStylists] ([CustomerId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217070941_CustomerFavouriteStylists'
)
BEGIN
    CREATE INDEX [IX_SavedStylists_EmployeeId] ON [SavedStylists] ([EmployeeId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217070941_CustomerFavouriteStylists'
)
BEGIN
    CREATE UNIQUE INDEX [IX_SavedStylists_TenantId_CustomerId_EmployeeId] ON [SavedStylists] ([TenantId], [CustomerId], [EmployeeId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217070941_CustomerFavouriteStylists'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261217070941_CustomerFavouriteStylists', N'9.0.11');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217073334_SalonAiAndWhatsAppBooking'
)
BEGIN
    ALTER TABLE [Customers] ADD [AiWhatsAppOptIn] bit NOT NULL DEFAULT CAST(0 AS bit);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217073334_SalonAiAndWhatsAppBooking'
)
BEGIN
    CREATE TABLE [AiUsages] (
        [Id] int NOT NULL IDENTITY,
        [TenantId] int NOT NULL,
        [CustomerId] int NULL,
        [DayUtc] date NOT NULL,
        [IsImage] bit NOT NULL,
        [CreatedDate] datetime2 NOT NULL,
        [CreatedBy] nvarchar(max) NULL,
        [ModifiedDate] datetime2 NULL,
        [ModifiedBy] nvarchar(max) NULL,
        CONSTRAINT [PK_AiUsages] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217073334_SalonAiAndWhatsAppBooking'
)
BEGIN
    CREATE TABLE [AiWhatsAppMessages] (
        [Id] int NOT NULL IDENTITY,
        [TenantId] int NOT NULL,
        [CustomerId] int NOT NULL,
        [MessageKey] nvarchar(64) NOT NULL,
        [ProtectedPayload] nvarchar(max) NULL,
        [ExpiresUtc] datetime2 NOT NULL,
        [CreatedDate] datetime2 NOT NULL,
        [CreatedBy] nvarchar(max) NULL,
        [ModifiedDate] datetime2 NULL,
        [ModifiedBy] nvarchar(max) NULL,
        CONSTRAINT [PK_AiWhatsAppMessages] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217073334_SalonAiAndWhatsAppBooking'
)
BEGIN
    CREATE INDEX [IX_AiUsages_DayUtc_IsImage_TenantId_CustomerId] ON [AiUsages] ([DayUtc], [IsImage], [TenantId], [CustomerId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217073334_SalonAiAndWhatsAppBooking'
)
BEGIN
    CREATE INDEX [IX_AiWhatsAppMessages_ExpiresUtc] ON [AiWhatsAppMessages] ([ExpiresUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217073334_SalonAiAndWhatsAppBooking'
)
BEGIN
    CREATE UNIQUE INDEX [IX_AiWhatsAppMessages_MessageKey] ON [AiWhatsAppMessages] ([MessageKey]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217073334_SalonAiAndWhatsAppBooking'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261217073334_SalonAiAndWhatsAppBooking', N'9.0.11');
END;

COMMIT;
GO

