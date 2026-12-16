# Unresolved issues and known limits

Nothing here is hidden behind a button. Items are ordered by how likely they are to matter on day one.

## Must be done by you before real use
1. **Live provider accounts**: Razorpay, WhatsApp Cloud API, SMS gateway and SMTP have never been tried against real accounts (dummy mode only). Follow `INTEGRATIONS.md > Going live`.
2. **Production deployment never rehearsed**: `Dockerfile`, `docker-compose.yml`, the IIS guide and the CI workflow were written but not run. Docker is not installed on the build machine.
3. **Restore rehearsal**: do one restore of a backup into a clean server and note the time it takes. Copy backups and uploads off the machine.
4. **Reverse proxy**: the app does not read `X-Forwarded-Proto`; add `UseForwardedHeaders` if you terminate TLS in front of it.
5. **Dependency scan** (`dotnet list package --vulnerable`) and an outside security review were not done.
7. **Khata photo reading** needs the Tesseract language files (see `LEDGER_AND_KHATA.md`) and was never run on real handwritten pages; accuracy is unknown and every line is reviewed by a person before posting.
6. **Camera barcode scanning** was not tried with a real camera (typed and scanner input is tested).

## Behaviour that differs from what you might expect
* Language: English, Marathi and Hindi cover the screens and messages, but not dates and numbers (kept as `en-IN`), customer-facing email/SMS/WhatsApp bodies, text built by JavaScript, or Excel/PDF exports. Wording was not reviewed by a native speaker. A phrase added later stays English until it is added to `Resources/lang/mr.json` and `hi.json`. See `LANGUAGES.md`.
* The language choice is stored per browser (a cookie), not on the account, so a person using two devices picks once on each.
* Auto-renewal raises a renewal invoice and notifies the owner; it does not charge a card.
* Monthly salary is not prorated for part months (the attendance-based kind is).
* Refunds put sold stock back but do not return material consumed by a service.
* Package-redeemed services earn no commission.
* A partial refund is attributed to the original sale period and does not claw back commission already paid.
* Commission approval and payment happen as part of payroll, not as a separate step.
* Employee history is the profile plus the audit trail, not a separate timeline screen.
* "Module management" is the per-plan feature list; there is no separate module screen.
* .NET 9 instead of .NET 10, by your choice.
* Hangfire (LGPL) and the vendored JavaScript libraries (Chart.js, SignalR client, ZXing; downloaded with `npm pack` during the build) are third-party code.

## Engineering debt
* The folder layout differs from §2 (no `Areas/Customer`, no repository layer, filters in `Infrastructure`).
* Older development databases made from the previous separate migrations cannot be upgraded in place (one `InitialCreate` now).
* The demo data has no sample invoices.
* Reports and manuals are Markdown only; no PDF manuals.
* One intermittent desktop timeout was seen once in the screen test earlier; not reproduced, cause unknown.

* **Growth features:** suggestions are rule-based (not AI); accounting is file export only; Discover is a plain directory; review and rebooking messages need WhatsApp or SMS set up; some new-screen sentences are English-only in Marathi and Hindi. Details in `GROWTH_FEATURES.md`.
