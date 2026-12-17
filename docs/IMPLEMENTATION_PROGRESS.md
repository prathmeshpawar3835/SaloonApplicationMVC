# Implementation progress

Current checkpoint, regression results and remaining work are tracked in [PROGRESS.md](../PROGRESS.md).

## Booking quota and release checks

Recovery point `fd0533e`. `AppointmentService` and `ConcurrencyTests` cover the tenant allowance race and atomic walk-in queue entry. The Release build passed, EF detected no model changes and all 198 tests passed. The local publish, clean schema application, package smoke checks and SQL restore evidence are recorded in [PROGRESS.md](../PROGRESS.md). `Database/apply-schema.ps1` and the release runbook now specify the quoted identifier setting required by filtered indexes. No production deployment or migration was run.

## Navigation and offline fallback • recovery point 3432e41

The shared layouts, Shop layout, shop.js, site.js, app-tools.js, experience.css, manifest, generated icon sizes and sw.js add keyboard skip links, stronger focus states, customer quick links, branch-aware booking, install and update controls and a public offline page. Shop location sorting now uses public branch coordinates in the browser. The customer position is not sent by the picker. The previous server distance API remains compatible. ImageService uses the current Skia overload. Release built cleanly, 13 SQL shop cases and 5 Edge shop tests passed in artifacts/app-tools including offline navigation, a strict cache allowlist, checkout and three viewport sizes. Physical device install, update acceptance and push remain open.

## Payment capture • recovery point b60b1a0

Razorpay.cs, CommerceService.cs and PaymentsController.cs verify the exact server order, payment, positive paise amount, INR, capture status and signature. Webhooks authenticate raw bytes and return errors on bad evidence. SQL locks serialize both provider identifiers and the original billing transaction when paying a bill. Payment logging no longer suppresses unrelated database errors. All 10 selected commerce, concurrent payment and HTTP adapter tests passed in artifacts/capture. The adapter test intercepts HTTP locally. It cannot establish external test-mode or live payment success.

## Customer access • recovery point cce3e70

ShopTests, MigrationTests and Playwright ShopFlowTests passed 14 SQL and 4 Edge cases including price review and checkout (artifacts/pickup-quote). The next build passed 23 integration and 5 security tests (artifacts/portal-sessions). PortalService, CustomerSession, Book, Shop and Media now accept OTP-only customers and check the same revocation stamp. PortalTests uses a test inbox to exercise expiry, resend throttling, five failures, one winner on concurrent redemption and sign-out from two browsers. ShopTests checks a revoked profile request. Real SMS delivery is unverified. Codes issued before deployment must be requested again after the hashing change. The first login on legacy accounts rotates pre-upgrade cookies.

## Pickup and session schema • recovery point 1a2fc14

- All 16 .NET 10 browser cases passed (artifacts/net10-browser). An overlapping Release compilation hit a file lock during that run. Subsequent builds succeeded after the browser host exited.
- ShopService, PickupHolds, BillingService, PurchaseService, shop controllers/views and desk order view now use expiring holds under the billing transaction lock. A signed 30-minute checkout quote binds branch, customer, request and prices. Shop__ReservationMinutes defaults to 1440 and accepts 1–10080. The deadline releases the units automatically without cancelling the order. A later confirmation rechecks availability.
- Added migration 20261216183707_PickupHoldsAndPortalSessions, updated the EF snapshot and Database/schema.sql and added pre-pickup.sql, pickup-portal.sql and post-pickup.sql. The two new columns are nullable. Legacy records have no initial reservation or session stamp.
- A missing comma in mr.json caused an initial test fixture startup failure. After correction, 17 targeted integration cases passed in artifacts/pickup-checks2. MigrationTests passed a previous-version SQL Server customer/order/line through two executions of the upgrade script, verifying tax, total, customer points and references in artifacts/pickup-upgrade. No sanitized staging database was used. Review quote and session evidence in the next run.

## Phase 0 checkpoint

Original source at `f619e6ce630db4fe334e5d0b8e3ef138bd4ac60e`, branch `NewUIAndAI_Implementation`, with a clean tracked working tree at intake. No application source changes were used to establish the baseline. Existing databases were not migrated, reset or queried for customer data. The suites create disposable databases with randomized names and manage their teardown.

| Evidence | Baseline result |
| --- | --- |
| Release solution build | Passed on `9.0.320` with seven pre-existing compiler warnings and zero errors. The initial in-sandbox restore failed `NU1301` because Windows TLS could not acquire credentials. The successful restore/build followed an execution retry. |
| Unit | 33 passed, 0 failed, 0 skipped. VSTest results in `artifacts/phase0-unit/`. |
| Integration and Security | From the original `f619e6c` archive and real SQL Server, Integration 130 passed and Security 5 passed, with zero failures and skips. TRX in `artifacts/phase0-source/artifacts/phase0-tests/`. The earlier sandboxed run failed at SQL TLS fixture startup and is retained separately under `artifacts/phase0-sql/`. |
| UI | 16 passed, 0 failed, 0 skipped with Playwright/Edge and disposable SQL Server database. VSTest results in `artifacts/phase0-ui/`. |
| NuGet audit | One high advisory in Web, transitive Newtonsoft.Json `11.0.1`. See the security audit. |
| Local SQL | Server version query succeeded on Express `16.0.1000.6`. Checked-in EF model and four migrations reviewed. No production data accessed. |

An exit-zero command without discovered test output or a result file is not counted as a run. Use VSTest output and TRX counters to verify the test baseline. Commands below assume the workspace root and existing .NET 9 prerequisites. The production runtime upgrade is tracked separately.

```powershell
dotnet build SalonMitra.sln -c Release --nologo
dotnet vstest tests/SalonMitra.UnitTests/bin/Release/net9.0/SalonMitra.UnitTests.dll /Logger:trx /ResultsDirectory:artifacts/phase0-unit
dotnet vstest tests/SalonMitra.IntegrationTests/bin/Release/net9.0/SalonMitra.IntegrationTests.dll tests/SalonMitra.SecurityTests/bin/Release/net9.0/SalonMitra.SecurityTests.dll /Logger:trx /ResultsDirectory:artifacts/phase0-sql
dotnet vstest tests/SalonMitra.UITests/bin/Release/net9.0/SalonMitra.UITests.dll /Logger:trx /ResultsDirectory:artifacts/phase0-ui
dotnet list SalonMitra.sln package --vulnerable --include-transitive
```

The fixture defaults to local `.\SQLEXPRESS` and installed Edge. Use `SALONMITRA_TEST_SERVER` only with an isolated test server. UI can use `SALONMITRA_UI_CHANNEL` to select an installed compatible browser.

The initial audit documents were copied to `artifacts/phase0-docs-checkpoint.zip` before the first source edits. The Git commit above is the source recovery point. The original solution was rebuilt from `artifacts/phase0-source/` for the SQL baseline comparison and again produced seven original warnings and zero errors. Phase 0 baseline finished with 184 passing cases across the four suites.

## First implementation slice

- `SalonMitra.Web.csproj` pins Hangfire's transitive Newtonsoft.Json dependency to `13.0.3`, above the advisory's patched floor `13.0.1`.
- `MediaController.cs` sends `private,no-store` for customer profiles and same-salon staff media previews, while public storefront images retain their cache lifetime and validators. Existing media authorization and routes are preserved.
- `ShopTests.cs` extends the HTTP media regression to cover private preview, own-profile and public conditional requests. The regression passed with SQL Server.
- `SalonMitra.UITests.csproj` pins the test-only `System.Formats.Asn1` dependency to `9.0.11`. The final NuGet transitive scan reported zero advisories across all eight projects for the current sources.
- Release build after all source changes passed with the same seven original warnings and zero errors. The full application regression on the patched Web build passed **184 tests** (33 Unit, 130 Integration, 5 Security and 16 UI), with no failures or skips. After its test-only package pin, all four Playwright storefront cases passed on the final binary, including checkout and disposable SQL Server teardown. Evidence in `artifacts/phase1-unit/` and the upgraded-build TRX files in `artifacts/phase0-tests/`.
- `artifacts/phase1-slice.patch` is a patch containing the four source/test files in this slice. There is no model change or migration in this slice.

## Phase 1 • 17 December 2026

Recovery commit `88e36b4` contains the original inventory, reports, baseline and media changes. The workspace-local SDK 10.0.405 is under ignored `artifacts/dotnet10`. Use the .NET 10 CLI or [Visual Studio 2026 18.0 or newer](https://learn.microsoft.com/en-us/dotnet/core/porting/versioning-sdk-msbuild-vs) for net10.0. MSBuild 17 retains net9.0 for VS 2022 development. Release packaging and the local EF tool require SDK 10. Use separate output folders or restore after switching SDKs.

Updated Directory.Build.props, EF, Identity, Web and test packages, local EF tool, Dockerfile, CI, production settings, Program, Jobs, Messaging, request preferences, security filter and shop views. Health probes use /health/live and /health/ready. The original /health remains. Background workers can be disabled independently with Jobs__WorkerEnabled. The shop uses the selected salon's clock. Standard request logs use route templates to avoid recording private link values. Customer support can use the reference on the error page.

The first .NET 10 build hit an ambiguous health check options constructor. Explicit typing resolved it. Release then passed, EF reported no pending model changes, and all 33 unit, 130 integration and 5 security tests passed under net10.0 (artifacts/net10-baseline). A fresh transitive scan found no known advisories. No production database, deployment or provider activation was used.
