# SalonMitra release and verification

## Build and test

Use the .NET 10 SDK from Visual Studio 2026 or the CLI. Run from the solution root on Windows with an installed Edge browser and access to a disposable SQL Server instance. The tests default to local SQL Express and accept SALONMITRA_TEST_SERVER for an isolated test server.

```powershell
dotnet tool restore
dotnet restore SalonMitra.sln -p:NuGetAuditMode=all
dotnet build SalonMitra.sln -c Release --no-restore
dotnet test SalonMitra.sln -c Release --no-build --logger trx --results-directory artifacts/release-results
dotnet publish src/SalonMitra.Web -c Release -f net10.0 --no-build -o artifacts/package/app
dotnet ef migrations script --idempotent -p src/SalonMitra.Infrastructure -s src/SalonMitra.Web --configuration Release --no-build -o artifacts/package/schema.sql
```

## Configure and run

Use ConnectionStrings__Default for the SQL Server connection. Set Storage__Path, DataProtection__Path and Backup__Path to private, persistent locations. Assign the runtime identity only the permissions it needs. Use the deployment identity for schema work. Supply bootstrap credentials through the secret store for provisioning and record their rotation. Schedule jobs on supported hosts and use Jobs__WorkerEnabled=false on instances dedicated to web traffic. Refer to Deployment/appsettings.Staging.example.json and Deployment/appsettings.Production.example.json for the remaining settings.

```powershell
$env:ASPNETCORE_ENVIRONMENT = 'Production'
dotnet artifacts/package/app/SalonMitra.Web.dll
```

Route probes to /health/live and /health/ready. Require HTTPS at the edge. Test forwarded HTTPS handling and cookies with the real proxy. Check provider setup against [Integration configuration and acceptance](EXTERNAL_INTEGRATIONS.md).

## Database upgrade

Restore an approved backup into an isolated staging database. Verify the backup by opening the restored database and reconciling totals. Pause writes during script validation. Capture pre-upgrade aggregates and compare them after upgrade.

```powershell
sqlcmd -S $StagingServer -d $StagingDatabase -E -b -I -i Database/pre-pickup.sql
sqlcmd -S $StagingServer -d $StagingDatabase -E -b -I -i Database/pickup-portal.sql
sqlcmd -S $StagingServer -d $StagingDatabase -E -b -I -i Database/post-pickup.sql
```

The incremental script assumes the original storefront migration is present. For a clean development database, use the reviewed full schema generated above with the same `sqlcmd` options. `-I` enables the quoted identifier setting required by filtered indexes. Retain the previous release package and capture restore timing using the [restore guide](../Deployment/BACKUP-RESTORE-DR.md). For rollback, stop writes, redeploy the previous package, and validate it with the additive schema. If a point-in-time restore is required, account for all writes since the backup before switching.

## Release checklist

- [ ] Release build, dependency audit and all test results recorded for the package.
- [ ] Migration and rollback rehearsed on sanitized staging data with aggregate reconciliation.
- [ ] Backup restore verified and recovery objectives demonstrated.
- [ ] Booking, checkout, POS, payroll, reports and subscription journeys checked in staging.
- [ ] Tenant and branch access checks cover reports, exports, staff pages, media, billing and jobs.
- [ ] English, Marathi, Hindi, themes, keyboard navigation and critical mobile workflows accepted.
- [ ] Razorpay test transactions reconciled and messaging delivery verified with configured providers.
- [ ] Representative performance tests and staging smoke tests meet the documented targets.
- [ ] Production monitoring and alerts exercised. Commercial GST and privacy review recorded.
- [ ] Release sign-off recorded for the tested package.
