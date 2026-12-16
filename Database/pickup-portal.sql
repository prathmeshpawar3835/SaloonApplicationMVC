BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216183707_PickupHoldsAndPortalSessions'
)
BEGIN
    ALTER TABLE [ShopOrders] ADD [ReservedUntilUtc] datetime2 NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216183707_PickupHoldsAndPortalSessions'
)
BEGIN
    ALTER TABLE [Customers] ADD [PortalSecurityStamp] uniqueidentifier NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216183707_PickupHoldsAndPortalSessions'
)
BEGIN
    EXEC(N'CREATE INDEX [IX_ShopOrders_TenantId_BranchId_ReservedUntilUtc] ON [ShopOrders] ([TenantId], [BranchId], [ReservedUntilUtc]) WHERE [ReservedUntilUtc] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216183707_PickupHoldsAndPortalSessions'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261216183707_PickupHoldsAndPortalSessions', N'10.0.16');
END;

COMMIT;
GO

