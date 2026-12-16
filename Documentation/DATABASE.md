# Database

SQL Server. One database; every salon's rows share tables and are separated by `TenantId` (see `ARCHITECTURE.md`).

* **Schema script**: `Database/schema.sql` (idempotent, generated from the migration). **ER diagram**: `Database/ER-diagram.md` (Mermaid, generated from the entity classes).
* **Migrations**: one migration, `InitialCreate`, covering all 61 entity tables plus the ASP.NET Identity tables. Applied automatically on start; for controlled releases generate a script with
  `dotnet ef migrations script --idempotent -p src/SalonMitra.Infrastructure -s src/SalonMitra.Web`.
  Anyone who has a development database made from the earlier, separate migrations must drop and recreate it.
* **Integrity**: foreign keys, unique indexes (for example `TenantId + Mobile` for customers, `TenantId + Sku` for products, invoice numbers per salon, one invoice per request id), check constraints on money and quantity, `RowVersion` on appointments, invoices, branch stock, payslips, customers, products and customer memberships.
* **Soft delete**: customers, services, products, suppliers and membership plans have `IsDeleted`; a global filter hides them. On delete the unique keys (mobile, SKU, barcode) are freed so they can be reused.
* **Auditing**: `AuditLogs` for sensitive actions, `Logins` (sign-in history), `StockMovements` for every stock change, `LoyaltyTransactions` for every points change.
* **Hangfire** keeps its own tables in the `HangFire` schema of the same database.
* **Time**: times are stored in UTC and shown in the salon's time zone. Money is `decimal`.

Backups and restore: `Deployment/BACKUP-RESTORE-DR.md`.
