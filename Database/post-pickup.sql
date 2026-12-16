IF NOT EXISTS (SELECT 1 FROM dbo.__EFMigrationsHistory WHERE MigrationId = '20261216183707_PickupHoldsAndPortalSessions')
 OR COL_LENGTH('dbo.Customers','PortalSecurityStamp') IS NULL OR COL_LENGTH('dbo.ShopOrders','ReservedUntilUtc') IS NULL
 OR NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID('dbo.ShopOrders')
    AND name='IX_ShopOrders_TenantId_BranchId_ReservedUntilUtc' AND has_filter=1 AND is_disabled=0)
    THROW 51014, 'Missing pickup migration, columns or index.', 1;
IF EXISTS (
    SELECT 1 FROM dbo.ShopOrders o JOIN dbo.ShopOrderLines l ON l.ShopOrderId=o.Id AND o.TenantId=l.TenantId
    LEFT JOIN dbo.Stocks s ON s.TenantId=o.TenantId AND s.BranchId=o.BranchId AND s.ProductId=l.ProductId
    WHERE o.ReservedUntilUtc > SYSUTCDATETIME() AND o.Status IN (0,1,2)
    GROUP BY o.TenantId,o.BranchId,l.ProductId HAVING SUM(l.Quantity)>COALESCE(MAX(s.Quantity),0)
)
    THROW 51015, 'Open reservations exceed physical stock.', 1;
SELECT COUNT_BIG(*) Orders, SUM(Subtotal) Subtotal, SUM(Tax) Tax, SUM(Total) Total,
    (SELECT COUNT_BIG(*) FROM dbo.Customers) Customers, (SELECT COUNT_BIG(*) FROM dbo.ShopOrderLines) OrderLines,
    (SELECT SUM(Quantity) FROM dbo.Stocks) StockUnits FROM dbo.ShopOrders;
