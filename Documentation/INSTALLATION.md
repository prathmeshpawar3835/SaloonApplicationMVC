# Installation (development)

Needs: .NET 9 SDK (9.0.3xx used), SQL Server (Express is enough), Microsoft Edge (only for the browser tests), Node is **not** required to run.

```powershell
git clone <repo> ; cd NewProjectSLN\src\SalonMitra.Web
dotnet user-secrets set "Bootstrap:SuperAdminEmail" "admin@salonmitra.test"
dotnet user-secrets set "Bootstrap:SuperAdminPassword" "<choose a strong password>"
dotnet user-secrets set "Demo:Password" "<choose a strong password>"
$env:ASPNETCORE_ENVIRONMENT = "Development"
dotnet run --no-launch-profile --urls http://localhost:5210
```

* The database named in `appsettings.Development.json` is created and migrated on start. In Development, **demo data** is added when there are no salons: two salons
  (Glow Studio, Urban Cuts), each with two branches, staff, 12 customers, services, products, membership plans, a supplier, today's appointments and five days of attendance.
* To try payments and messages without accounts, set `Razorpay:Mode` and `Messaging:Mode` to `Dummy` (Integrations screen, or user secrets). Dummy messages appear in the console log.
* JavaScript libraries (Chart.js, SignalR client, ZXing) are vendored under `wwwroot/lib`; nothing is fetched at run time except fonts.

Production: `Deployment/`. Docker: `Dockerfile` and `docker-compose.yml` (untested). Full SQL schema: `Database/schema.sql`.

## Tests
```powershell
dotnet test
```
Integration, security and UI tests create and drop their own temporary databases (`SalonMitraTest_*`, `SalonMitraUi_*`) on `.\SQLEXPRESS`; set `SALONMITRA_TEST_SERVER` to use another server and `SALONMITRA_UI_CHANNEL` to use another browser channel.
UI tests write screenshots of every page to `artifacts/screens/desktop` and `artifacts/screens/phone`.
