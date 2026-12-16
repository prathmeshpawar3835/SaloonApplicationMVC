-- Run on a quiescent database. Retain the totals for comparison after upgrade.
IF OBJECT_ID(N'dbo.__EFMigrationsHistory', 'U') IS NULL
    THROW 51010, 'Migration history is missing.', 1;
IF NOT EXISTS (SELECT 1 FROM dbo.__EFMigrationsHistory WHERE MigrationId = '20261215180927_ShopStorefront')
    THROW 51011, 'Apply the original storefront migration first.', 1;
IF NOT EXISTS (SELECT 1 FROM dbo.__EFMigrationsHistory WHERE MigrationId = '20261216183707_PickupHoldsAndPortalSessions')
   AND (COL_LENGTH('dbo.Customers','PortalSecurityStamp') IS NOT NULL OR COL_LENGTH('dbo.ShopOrders','ReservedUntilUtc') IS NOT NULL)
    THROW 51012, 'Unexpected schema drift. Reconcile before proceeding.', 1;
IF EXISTS (SELECT 1 FROM dbo.ShopOrders o LEFT JOIN dbo.Customers c ON o.CustomerId=c.Id AND c.TenantId=o.TenantId WHERE c.Id IS NULL)
 OR EXISTS (SELECT 1 FROM dbo.ShopOrderLines l LEFT JOIN dbo.ShopOrders o ON l.ShopOrderId=o.Id AND o.TenantId=l.TenantId WHERE o.Id IS NULL)
    THROW 51013, 'Unmatched customer or order references. Review before proceeding.', 1;
SELECT COUNT_BIG(*) Orders, SUM(Subtotal) Subtotal, SUM(Tax) Tax, SUM(Total) Total,
    (SELECT COUNT_BIG(*) FROM dbo.Customers) Customers, (SELECT COUNT_BIG(*) FROM dbo.ShopOrderLines) OrderLines,
    (SELECT SUM(Quantity) FROM dbo.Stocks) StockUnits FROM dbo.ShopOrders;
