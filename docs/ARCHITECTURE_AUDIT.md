# Architecture audit

## Solution and dependencies

`SalonMitra.sln` has eight projects. `Directory.Build.props` targets `net9.0`, with the UI tests also declaring `net9.0` locally.

| Project | Responsibility and direct application dependency |
| --- | --- |
| `SalonMitra.Domain` | Entities, enums, ownership interfaces and tenant context contract |
| `SalonMitra.Application` | Billing, subscription, attendance and payroll rules. References Domain. |
| `SalonMitra.Infrastructure` | EF Core SQL Server and Identity, domain services, Hangfire job dependencies, Razorpay/messaging, SkiaSharp and Tesseract. References Application. |
| `SalonMitra.Web` | MVC, Razor, filters, validation, DI, static assets, health, SignalR, Hangfire scheduling and auth. References Infrastructure. |
| Unit, Integration, Security and UI tests | xUnit across all suites. Integration hosts the app against real SQL Server. Security reuses the integration fixture. UI uses Playwright and the real app. |

Controllers use scoped services and `AppDbContext` directly. Form DTOs and view models are commonly colocated with controllers. A new repository layer would duplicate existing query access. Preserve the project graph and move duplicated high-risk rules into existing services when feature work needs it.

## Database and transaction model

- SQL Server via `Microsoft.EntityFrameworkCore.SqlServer` and Identity stores, version `9.0.11`. Local SQL Server answered a read-only version query as Express `16.0.1000.6`. The production schema and migration history were not queried. The tracked SQL script, EF snapshot and migrations are the audit basis.
- Migrations in order are `20261215062545_InitialCreate`, `20261215130849_KhataLedger`, `20261215141331_SalonGrowthFeatures`, and `20261215180927_ShopStorefront`. The last three introduce ledger/Khata, growth features and storefront entities. `Database/schema.sql` is the current checked-in idempotent script and creates 86 Identity/application tables plus EF migration history. Hangfire creates its separate storage schema at runtime. Historical `Documentation/UNRESOLVED.md` describes pre-squash migration incompatibility. Check deployed migration IDs before selecting an upgrade path.
- EF applies tenant filters to `ITenantOwned` and branch filters to `IBranchOwned`, with an explicit branch-null path for tenant-wide contexts. `IgnoreQueryFilters()` calls and child joins require independent ownership review. SQL unique indexes guard invoice/order request IDs and provider order/event IDs. Stock has a nonnegative check. The invoice index restricts an appointment to one finalized invoice. Selected critical entities have SQL row versions. `DbLocks` uses transaction-owned SQL Server application locks.
- General decimal precision is `(18,2)` with four decimals for relevant stock quantities. `BillingCalculator.Round` uses two decimals and `MidpointRounding.AwayFromZero`. GST/export splits, refunds, payroll, loyalty and credits need fixture-based reconciliation before changing calculations. `SalonClock` uses `TimeProvider` and ambient salon preferences. Background/cross-tenant uses of the ambient clock need independent tests.
- `Program.cs` runs EF migrations automatically in Development. Startup also invokes `DbSeeder`, loads protected database settings and initializes Hangfire storage. `Jobs:Enabled=false` disables recurring registration but currently does not remove the Hangfire worker registration. Treat app startup and migration bundle generation as separate operations from production schema application.

## HTTP, UI and jobs

- MVC areas are Owner, Employee, SuperAdmin and Shop. Public booking, discovery, payments, receipts and support use root controllers and attribute or conventional routing. Global anti-forgery and entitlement/action filters apply to MVC. Business exceptions use redirects or JSON based on the caller, while production exceptions use the existing friendly route. `/health` checks database connectivity.
- Razor layouts/partials and the current `site.css`, `premium.css`, `shop.css` and `auth.css` are the reusable frontend base. The checked-in frontend includes Bootstrap, Chart.js, SignalR and scanning libraries. Dedicated scripts cover POS, checkout, media, reports, theme and shop. No new frontend runtime is needed to begin improving the existing flows.
- Localization uses `Resources/lang` dictionaries and translation middleware with `en-IN` request culture. The repo also contains `.resx` resources. Verify runtime translations in rendered HTML, browser scripts, exports and outbound communications separately. Existing theme presets, tenant colours and upload-backed branding are persisted and should be carried forward.
- Hangfire SQL Server runs messages, reminders, renewal invoices, rebooking, review requests and backups. Outbox dedupe and retries exist. Review job registration vs worker ownership, tenant-scoped execution and recovery on shutdown. `/jobs` is a platform-admin dashboard.
- Payment code already includes a Razorpay HTTP adapter, local test modes, order and event records and signed callbacks. Messaging integrates SMTP, WhatsApp and SMS. Existing provider behavior has automated local coverage and requires separate provider-sanctioned test-environment verification.

## Deployment and supportability

`Dockerfile`, Compose, Windows CI, deployment templates, IIS/HTTPS, rollback and backup instructions already exist. CI currently builds on Windows and lists unit, integration and security tests. Its SQL and UI availability must be verified on the actual runner. Existing manuals and user-guide PDFs are under `Documentation/`. Preserve and update these as screens and workflows change. No staging or load evidence was provided by this checkout.

Local relational regression runs reported EF warnings for multi-collection queries and row limiting without explicit ordering. Identify the emitting query paths during performance work and establish deterministic paging and measured SQL changes. Test-suite durations are not benchmarks for application requests.

## .NET 10 evaluation

This machine exposes SDK `9.0.320` and MSBuild `17.14.60`. The installed SDKs and runtimes include no .NET 10 installation. Microsoft supports `net10.0` targeting in Visual Studio 18.0 or later. For the requested IDE workflow, use Visual Studio 2026 Community and a matching supported .NET 10 SDK feature band. Microsoft lists .NET 9 support ending November 10, 2026 and .NET 10 LTS support through November 14, 2028. [Visual Studio target support](https://learn.microsoft.com/en-us/dotnet/core/porting/versioning-sdk-msbuild-vs), [Microsoft .NET lifecycle](https://dotnet.microsoft.com/en-us/platform/support/policy/dotnet-core).

Before retargeting, validate EF Core/SQL Server/Identity/MVC Testing and `dotnet-ef` as a compatible set. Recheck the actual SQL Server compatibility level, migrations and generated SQL. Exercise Hangfire job serialization, native SkiaSharp/Tesseract and QuestPDF runtime dependencies on Windows and the intended host. Align the Docker/runtime stack, IIS hosting bundle if applicable, and CI SDK. Prove clean and representative-data migrations plus four suites before treating the TFM change as verified. This audit does not establish host compatibility.
