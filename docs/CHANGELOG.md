# SalonMitra upgrade changelog

## Unreleased

- Audited the original `f619e6c` checkout and indexed the existing workflows, report keys, project dependencies, SQL schema and production-readiness gaps.
- Pinned the Web project's Hangfire dependency on Newtonsoft.Json to `13.0.3` to address `GHSA-5crp-9r3c-p9vr`.
- Pinned the Playwright project's transitive `System.Formats.Asn1` dependency to `9.0.11` to address `GHSA-447r-wph3-92pm` in its SQL client dependency graph.
- Sent `private,no-store` for customer profile photos and authenticated staff image previews. Retained conditional caching for public storefront images and extended the real HTTP regression test.
- Added a pilot plan covering salon selection, onboarding, transactions, operational measurements and feedback.

The [implementation progress](IMPLEMENTATION_PROGRESS.md) records build and test evidence. This change set has no database migration.
