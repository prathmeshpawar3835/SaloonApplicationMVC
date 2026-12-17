# SalonMitra upgrade changelog

## Unreleased

- Serialize booking allowance checks across stylists and create walk-ins directly in the waiting queue within the booking transaction.
- Enable the SQL session setting required by filtered indexes in the schema runner and document the verified local package and restore rehearsal.
- Fixed OTP-only login and added customer session revocation across booking, shop and private profile media.
- Require Razorpay signatures and matching captured INR payments before local settlement. Preserve pending payments when capture evidence is unavailable.
- Added branch-aware customer navigation, an offline fallback, keyboard focus styles, responsive discovery filters and public directory comparison. Device favorites and customer location calculations stay in the browser.
- Added role guides and a release runbook with commands and staging acceptance checks.

- Added .NET 10 Release tooling, production settings, health probes, configurable workers, safer request logs and salon-local shop times. Retained the .NET 9 development target for VS 2022.
- Added pickup holds under the SQL billing lock, quote confirmation, expiry and cancellation rules, stock guards, and atomic handover. Added migration and competing buyer tests. No change to the formula for GST, discount, invoice numbering or rounding.

- Audited the original `f619e6c` checkout and indexed the existing workflows, report keys, project dependencies, SQL schema and production-readiness gaps.
- Pinned the Web project's Hangfire dependency on Newtonsoft.Json to `13.0.3` to address `GHSA-5crp-9r3c-p9vr`.
- Pinned the Playwright project's transitive `System.Formats.Asn1` dependency to `9.0.11` to address `GHSA-447r-wph3-92pm` in its SQL client dependency graph.
- Sent `private,no-store` for customer profile photos and authenticated staff image previews. Retained conditional caching for public storefront images and extended the real HTTP regression test.
- Added a pilot plan covering salon selection, onboarding, transactions, operational measurements and feedback.

The [implementation progress](IMPLEMENTATION_PROGRESS.md) records build and test evidence. This change set has no database migration.
