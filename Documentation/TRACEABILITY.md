# Requirement traceability

Each specification section (`SPECIFICATION.md`) against where it is built, how it is checked, and what is not proven. "Tests" are the suites in `TEST_REPORT.md`. "Gap" refers to `UNRESOLVED.md` and `GAP_LIST.md`.

| § | Requirement | Where | Checked by | Gap |
|---|---|---|---|---|
| 1 | Technology stack | `src/*`, `Program.cs` | build and all tests | .NET 9 not 10; Hangfire is LGPL |
| 2 | Architecture | four projects | review | folder layout differs (no `Areas/Customer`, no repositories) |
| 3 | UI/UX | `Views`, `wwwroot/css/site.css`, `site.js` | UI screen tests desktop and phone (62 screens, no sideways scroll or script errors) | no external design reference was supplied; no formal accessibility audit |
| 4 | Theme management | `ThemeService`, Owner Theme | integration + UI flow (branding survives) | platform-wide default theme screen not separate |
| 5 | Multi-tenancy | `AppDbContext` filters and guard | integration, security | none known |
| 6 | Authentication | `AccountController`, `SecurityController`, Identity | security, integration | no 2FA |
| 7 | Super Admin portal | `Areas/SuperAdmin` | integration, UI | module management is per-plan feature switches only |
| 8 | Subscriptions | `CommerceService`, `SubscriptionRules`, Owner Subscription | unit, integration | auto-renewal raises an invoice, does not auto-charge |
| 9 | Owner dashboard | `Areas/Owner/.../Dashboard` | UI screen test, integration | none known |
| 10 | Appointments | `AppointmentService`, `Views/Appointments` | unit (availability), integration, UI flow | reminders depend on messaging accounts |
| 11 | CRM | `CustomersController`, `CustomerService` | integration | import/export depth not verified against spec wording |
| 12 | Services | `ServicesController`, `Catalogue` | integration | none known |
| 13 | POS and invoices | `BillingService`, `PosController` | unit, integration, concurrency, UI flow | thermal layout is print CSS only |
| 14 | Inventory | `Products`, `Stock` | integration, concurrency | camera scanning untested on a camera |
| 15 | Purchases and suppliers | `PurchasingControllers` | integration | none known |
| 16 | Material consumption | `Stock/Materials` | integration | refunds do not return consumed material |
| 17 | Employees | `StaffController`, `Team` | integration | no dedicated history timeline (profile + audit) |
| 18 | Employee portal | `Areas/Employee` | UI flow, security | none known |
| 19 | Attendance and shifts | `AttendanceController`, `AttendanceService` | unit, integration, UI flow | none known |
| 20 | Leave | `Leave` | integration | none known |
| 21 | Payroll | `Payroll`, payslips | unit, integration, concurrency | monthly salary is not prorated for part months (attendance kind is) |
| 22 | Commission | `CommissionRule`, `CommissionSlab` | unit, integration | approval happens through payroll; package-redeemed services earn no commission |
| 23 | Memberships and packages | `Offers` | unit, integration | rules limited to validity, discount, sessions |
| 24 | Loyalty and referrals | `Loyalty.cs` | unit, integration | none known |
| 25 | Marketing | `Marketing`, `MessageQueue` | integration | real delivery unproven |
| 26 | Accounting and expenses | `Accounts`, `ReportService` | integration | costing rules documented only in code comments |
| 27 | Reports | `ReportsController` | integration, UI | none known |
| 28 | Multi-branch | `IBranchOwned`, Branches | integration, security | none known |
| 29 | Online booking portal | `BookController`, `PortalService` | integration, UI flow | OTP codes in dummy mode are only in the log |
| 30 | Payment gateway | `Razorpay`, `PaymentsController` | integration (webhook, signatures, dummy) | **real Razorpay unproven** |
| 31 | Notifications | `Notify`, `NotificationFeed`, `LiveHub` | integration | WhatsApp/SMS/email delivery unproven |
| 32 | Settings | Owner Settings, platform Config | integration | none known |
| 33 | Support tickets | `SupportController` | integration | none known |
| 34 | Database design | `Database/`, `DATABASE.md` | integration | none known |
| 35 | Security | `SECURITY_CHECKLIST.md` | security tests | no pen test |
| 36 | Audit logs | `db.Audit`, System page | integration | none known |
| 37 | Backup and recovery | `BackupService`, `Deployment/BACKUP-RESTORE-DR.md` | integration (backup + verify) | restore rehearsal not done; no off-machine copy |
| 38 | Performance | paging, indexes, image shrinking, skeletons | UI | no load test |
| 39 | Mobile/desktop | responsive layout | UI desktop and phone | one browser engine |
| 40 | Testing | `tests/*` | 113 passing | see `TEST_REPORT.md` |
| 41 | Deployment | `Dockerfile`, `docker-compose.yml`, `Deployment/`, `.github/workflows` | none | **never executed** |
| 42 | Demo data | `DbSeeder` | UI tests use it | no sample invoices |
| 43 | Documentation | `Documentation/`, `README.md` | review | PDF manuals not produced; Markdown only |
| 45 | Languages (English, Marathi, Hindi) and help centre | `Infrastructure/Localizer.cs`, `Resources/lang/*.json`, `Infrastructure/HelpContent.cs`, `Views/Support/Help.cshtml` | `LanguageTests`, `LanguageScreenTests` | wording not reviewed by a native speaker; dates, numbers, outgoing messages and exports stay English |
| 44 | End-to-end workflows | `FlowTests`, integration tests | workflows 1–16 and 20 in the browser test; 17–19 in integration tests | none known |
