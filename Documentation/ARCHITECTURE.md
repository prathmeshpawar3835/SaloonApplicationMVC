# Architecture

## Layers (solution `SalonMitra.sln`, .NET 9)
| Project | Role |
|---|---|
| `SalonMitra.Domain` | Entities, enums, tenancy interfaces (`ITenantOwned`, `IBranchOwned`, `ISoftDelete`). No dependencies. |
| `SalonMitra.Application` | Pure business rules with no database: GST and discount maths, subscription state and proration, commission, availability. Unit tested. |
| `SalonMitra.Infrastructure` | EF Core `AppDbContext` (Identity), migrations, services (billing, appointments, payroll, loyalty, commerce, backup, files, notifications), integrations (Razorpay, messaging). |
| `SalonMitra.Web` | ASP.NET Core MVC. Areas `SuperAdmin`, `Owner`, `Employee`; public controllers for the desk, POS, booking portal, payments and support. |

The spec asks for .NET 10; this build is on .NET 9 because that is the SDK that was available and approved.

## Multi-tenancy
* Every salon is a `Tenant`. Entities carry `TenantId` (`ITenantOwned`) and some a `BranchId` (`IBranchOwned`).
* `AppDbContext` adds a **global query filter** per entity from the current `ITenantContext` (and the signed-in user's branch for branch-owned data).
  Soft-deleted entities (`ISoftDelete`) are also filtered out.
* `SaveChanges` stamps `TenantId` on new rows and **refuses to write a row belonging to another tenant**.
* The tenant comes from the signed-in user's claim; the public booking portal resolves it from the salon's web address.
* Super Admin screens run without a tenant and use `IgnoreQueryFilters` deliberately.

## Security model
Roles: `SuperAdmin`, `Owner`, `Employee`. Staff get named permissions (policy `perm:<name>`) such as Services, Inventory, Attendance, Accounts, Reports.
Antiforgery is automatic on every POST. CSP is `script-src 'self'`, so there is no inline script; behaviour is attached by `data-` attributes in `wwwroot/js/site.js`.
Uploads are typed by their first bytes, size-limited, stored outside the web root and served only through `FilesController`.

## Concurrency and money
Anything that moves stock, money or numbers takes a SQL application lock (`db.LockAsync`) so two counters cannot sell the same last unit, produce the same invoice, or pay the same payroll twice.
Key rows also carry a `RowVersion` so a stale second writer gets "Someone else changed this record" instead of overwriting.
Bills carry a client request id so a double click or retry returns the same invoice.

## Background work
Hangfire (SQL Server storage) runs `send-messages` every minute, `reminders` hourly (appointment and membership reminders, renewal invoices), `backup` daily.
The dashboard is at `/jobs` for the platform admin only. `Jobs:Enabled=false` turns the schedule off.

## Live updates
A SignalR hub (`/hubs/live`) pushes notification and queue changes to the right user or role group.

## Dummy providers
`Razorpay:Mode=Dummy` and `Messaging:Mode=Dummy` swap the real gateways for local stand-ins. They work only when the environment is **not** Production (`TestModes.Allowed`).
