# SalonMitra implementation progress

## Current checkpoint

- Recovery commit `fd0533e` includes the public discovery upgrade, release runbook and role guides. Earlier checkpoints, the Phase 0 baseline and migration evidence are in [implementation history](docs/IMPLEMENTATION_PROGRESS.md).
- Booking uses a tenant-level SQL transaction lock around the monthly allowance and retains the stylist lock for slot overlap. Walk-ins are created directly in the waiting queue in the same transaction. No schema change.
- The .NET 10 Release build passed without warnings. All eight final focused SQL tests passed, including the monthly allowance race, walk-in persistence and public directory regression. TRX in `artifacts/booking-targeted-final/`.
- Full regression passed 198 tests across four suites with zero failures or skips. Unit 33, SQL integration 142, security 5 and Playwright/Edge 18. TRX in `artifacts/booking-final-regression/`. The invalid discovery query failure from the earlier run is resolved.
- Local publish passed and EF reported no pending model changes. The packaged idempotent SQL script ran twice on a disposable SQL Server database with five recorded migrations. The initial ODBC `sqlcmd` run exposed its default `QUOTED_IDENTIFIER` setting. `Database/apply-schema.ps1` and the runbook now enable it for schema scripts and stop on SQL errors. Package in `artifacts/booking-package/`.
- The published app ran locally with `Production` settings and jobs disabled against a separate disposable SQL database. Both health probes, discovery, the PWA manifest and service worker returned HTTP 200. The first smoke attempt needed a longer request timeout for cold startup.
- A fresh-database SQL backup passed checksum verification and restored into a separate disposable database. `DBCC CHECKDB` passed and all five migration records matched. The local restore statement took 1,297 ms. Evidence in `artifacts/booking-package/restore-rehearsal.log`.
- SQL Server reported existing maximum index key-length warnings on three Identity indexes and the category index during fresh schema creation. Very long values need separate boundary testing before any index redesign.
- [Public route timing](docs/PERFORMANCE_TEST_REPORT.md) records the first local synthetic sample. Representative load, mobile LCP, billing timing and availability remain open.

## Remaining release work

- Browser install on physical devices and push acceptance remain open.
- Preserve the existing workflows while closing the owner, staff, platform, marketplace, localization and operational gaps recorded in the [roadmap](docs/IMPLEMENTATION_ROADMAP.md).
- Run provider test-mode acceptance, staging migration and restore rehearsal, representative load tests and staging smoke tests. Record each result in the [readiness report](docs/PRODUCTION_READINESS_REPORT.md).
