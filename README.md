# SalonMitra
**Style. Manage. Grow.** Multi-tenant salon management SaaS on ASP.NET Core MVC (.NET 9) and SQL Server.

Platform admin, salon owner, staff and customer portals; subscriptions; appointments with walk-in queue; POS billing with GST; inventory and purchasing;
payroll, attendance, leave and commission; memberships, loyalty and referrals; marketing; accounts and reports; online booking; support tickets;
backups and background jobs.

**Status:** built and tested (167 automated tests passing, see `Documentation/TEST_REPORT.md`), **but not production-proven**: Razorpay, WhatsApp, SMS and email are only
exercised in clearly labelled **dummy mode**, and the Docker/IIS deployment files have not been executed. Read `Documentation/UNRESOLVED.md` first.

## Quick start
```powershell
cd src\SalonMitra.Web
dotnet user-secrets set "Bootstrap:SuperAdminEmail" "admin@salonmitra.test"
dotnet user-secrets set "Bootstrap:SuperAdminPassword" "<strong password>"
dotnet user-secrets set "Demo:Password" "<strong password>"
$env:ASPNETCORE_ENVIRONMENT = "Development"
dotnet run --no-launch-profile --urls http://localhost:5210
```
Development creates the database, applies the migration and adds demo salons (owner@glow.test, owner@urban.test, staff@glow-studio.test; password = `Demo:Password`).
Set `Razorpay:Mode` and `Messaging:Mode` to `Dummy` to try payments and messages without accounts (never in Production).

```powershell
dotnet test
```

## Where to read more
| | |
|---|---|
| Install, tests | `Documentation/INSTALLATION.md` |
| Languages and help centre | `Documentation/LANGUAGES.md` |
| Screen-by-screen user guide (PDF, 95 pages) | `Documentation/SalonMitra-User-Guide.pdf`, rebuilt with `Documentation/guide/build-guide.js` |
| Architecture, database | `Documentation/ARCHITECTURE.md`, `DATABASE.md`, `Database/` |
| Modules and manuals | `Documentation/MODULES.md`, `USER_MANUAL.md` |
| Integrations, subscriptions, themes, API | `INTEGRATIONS.md`, `SUBSCRIPTIONS.md`, `THEMES.md`, `API_NOTES.md` |
| Deploy, back up, roll back | `Deployment/` |
| Tests, security, traceability | `TEST_REPORT.md`, `SECURITY_CHECKLIST.md`, `TRACEABILITY.md` |
| Problems | `TROUBLESHOOTING.md`, `UNRESOLVED.md` |
| The requirements | `Documentation/SPECIFICATION.md`, `GAP_LIST.md` |
