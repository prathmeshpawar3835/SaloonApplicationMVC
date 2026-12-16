# SalonMitra – verified gap list

Checked on 2026-12-15 by reading the code (controllers, views, entities, services) against `SPECIFICATION.md`.
"Built" means the code exists. It does not mean every path was exercised by a test.
Where this file corrects an earlier statement it says so.

Corrections to the previous answer: **recurring expenses exist** (monthly expenses are posted from the Accounts page) and **a salon can cancel its own subscription** (Owner > Subscription > Cancel). Both were wrongly listed as missing.

## Resolution (updated after the build that followed this audit)

* **Built**: A1–A15 (owner dashboard figures, walk-in and queue, referral codes, OTP code sign-in, reviews and policy pages, ticket assignment and help page, auto-renewal invoice, staff/owner/platform notifications and per-user preferences, backup-failure alert, reconciliation screen, modal booking form and skeleton placeholders, soft delete and row versions, image shrinking, FluentValidation).
* **Built**: B16 and B17 for customers and invoices (server-side paging and advanced filters); other lists keep a capped list with text filter. B23 demo data now has two branches, 13 customers, services, products, membership plans, appointments and attendance per salon (still no sample invoices).
* **Built**: D delivery items except the ZIP policy and PDF manuals: Dockerfile, compose, CI workflow, Database scripts and ER diagram, Deployment guides, manuals and all documents in this folder. One merged migration.
* **Dummy mode added** for Razorpay, WhatsApp, SMS and email (section C is unchanged: live accounts remain unproven).
* **Not changed**: B18–B22, B24 and B25 (differences are documented in UNRESOLVED.md); modals exist for the booking form only, not every form.
* **Tests**: all four suites pass, see TEST_REPORT.md. The browser workflow that was failing now passes on desktop and phone.

## A. Missing – nothing in the code

| # | Spec § | Missing item |
|---|---|---|
| 1 | 9 | Owner dashboard: monthly revenue, yearly revenue, upcoming appointments, walk-in customers, returning customers, staff attendance today, total expenses, gross profit, net profit, upcoming customer birthdays, membership expiry alerts, subscription expiry alert card (only a warning banner exists once the plan has ended) |
| 2 | 10 | Walk-in appointment (no walk-in flag or quick "walk-in now" action) and a waiting-queue screen (the Waiting status exists, there is no queue view) |
| 3 | 24 | Referral codes (referrals are tracked by choosing the referrer on the customer, there is no code) |
| 4 | 29 | Customer sign-in with a mobile one-time code (the code only sets or resets a password) |
| 5 | 29 | Customer reviews are collected and reported to the owner, but not shown on the public booking page; privacy policy and terms are shown only as one folded cancellation text, privacy policy is not shown |
| 6 | 33 | Support ticket assignment; separate FAQ / help-centre pages (only a "Quick help" panel) |
| 7 | 8 | Auto-renewal |
| 8 | 31 | Notifications for staff (the notification table has no user, so employees get none: leave decision, payslip ready, shift change); payroll, payment and membership-expiry notifications to the owner; "new ticket" notification to the platform |
| 9 | 31 | Per-user notification preferences (only salon-wide switches exist) |
| 10 | 37 | Backup failure notification (a failure is only written to backup history and the audit trail) |
| 11 | 30 | Payment reconciliation screen (payment logs and order statuses exist, nothing compares gateway and invoices) |
| 12 | 3 | Modal forms (only the confirm dialog is a modal); skeleton loading placeholders (only the CSS class exists, no screen uses it) |
| 13 | 34 | Soft deletion of master records (records are deactivated, nothing is flagged deleted); RowVersion exists on appointments only, not on invoices, stock, payslips |
| 14 | 38 | Image optimisation (uploaded images are validated, not resized) |
| 15 | 1 | FluentValidation (data annotations and service checks are used instead) |

## B. Built but partial – needs work to meet the wording

| # | Spec § | Item |
|---|---|---|
| 16 | 3, 38 | Tables: search and sorting work on the rows shown; server-side pagination exists only for reports, audit and purchases; customer, staff, invoice and similar lists are capped (customers at 1000) instead of paged |
| 17 | 3 | "Advanced filters": reports, dashboard and history have date/branch filters; most other lists have only a text filter |
| 18 | 22 | Commission approval and payment are done as part of payroll approval and payment (no separate commission approval step); package-redeemed services earn no commission |
| 19 | 17 | Employee history is the profile plus audit trail; there is no dedicated history timeline |
| 20 | 7 | Module management is the per-plan feature switches; there is no separate module screen |
| 21 | 32 | Membership rules and payroll rules are limited (validity, discount, sessions; overtime rate, leave days) |
| 22 | 26 | Accounting and inventory costing rules are applied in code but not yet written down |
| 23 | 42 | Demo data: two salons, staff, one customer, services, one product. Missing: several branches, appointments, membership plans, sample invoices, attendance records, more customers |
| 24 | 2 | Folder layout differs: no `Areas/Customer` (booking is in `Controllers/BookController`), no `Application/Validators`, no `Infrastructure/Repositories` (EF Core is used directly), no `Middleware`/`Filters` folders (in `Infrastructure`) |
| 25 | 1 | .NET 9 instead of .NET 10 (your choice); Docker support not yet added |

## C. Built, needs credentials to prove

Razorpay (orders, verify, webhook, refund), WhatsApp, SMS, email sending, and camera barcode scanning are coded with test-mode handling; none can be proven here without live accounts or a camera. They report "not configured" instead of pretending to send.

## D. Delivery items not yet produced (§37, 41, 43, 45, 46)

Database scripts and ER diagram; `Database/`, `Deployment/`, `Design/` folders; Dockerfile and docker-compose; IIS and Windows Server guides; HTTPS guide; environment examples; staging and production settings; GitHub Actions workflow; deployment checklist and rollback; restore and disaster-recovery documents; README rewrite; installation, architecture, database, module, user, Super Admin, Owner and Employee manuals; API notes; integration, troubleshooting, subscription and theme guides; test report with real counts; security checklist; requirement traceability matrix; unresolved-issues list; final ZIP; migrations merged into one.

## E. Tests

| Spec § | State |
|---|---|
| 40 unit | billing, GST, discount, refund, salary, commission, loyalty, membership, subscription, proration, availability: covered (33 passing) |
| 40 integration | covered (51 passing); background jobs: only the backup and job dashboard are tested, scheduled sending is tested through the queue methods |
| 40 security | 5 tests: cross-tenant ids, staff access, plan limits, markup and bad input, missing token and lock-out. Not yet: expired-subscription access by direct post, malicious upload (covered in an integration test), duplicate webhooks (integration), cross-branch (integration) |
| 40 UI | page-load check passes on desktop and phone; the full-day browser workflow is written and still failing; separate checks for the four logins, subscription creation, attendance, payroll, theme, mobile and desktop navigation are inside that workflow only |
| 40 concurrency | stock, duplicate bill, duplicate payroll, duplicate payment callback: covered; simultaneous appointment booking is covered by an existing integration test |
| 44 workflows | 1–16 and 20 are in the browser workflow (not yet passing); 17–19 are covered by integration tests |
