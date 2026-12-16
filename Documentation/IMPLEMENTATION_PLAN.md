# SalonMitra implementation plan

Built as verified vertical slices. A slice is done only when it builds, its tests pass and its screens have been checked.

## Decisions
- **.NET 9** instead of .NET 10 (owner's choice). .NET 9 is out of support since November 2026; upgrade before selling. The target framework is set once in `Directory.Build.props`.
- Modular monolith: Domain, Application, Infrastructure, Web.
- Single database, shared schema, `TenantId` on tenant data, enforced by EF Core query filters and a save-time guard.
- Money is `decimal(18,2)`, rounded half away from zero. Timestamps are stored in UTC and shown in Asia/Kolkata.
- Expired subscription: data stays readable, changes are blocked.

## Slices
1. Foundation and core salon day: tenancy, login, plans, onboarding, branches, staff, services, products, customers, appointments, POS, stock, loyalty, commission, theme.
2. Purchases, suppliers, stock transfer/audit, material consumption, barcode/QR.
3. Attendance rules, shifts, leave, payroll, commission approval.
4. Memberships, packages, coupons, referrals, expenses, cash register.
5. Customer booking portal, Razorpay, email/SMS/WhatsApp, Hangfire, SignalR.
6. Reports with Excel/PDF export, localisation, PWA, support tickets, backup.
7. Playwright tests, security tests, Docker, IIS, CI, full documentation.
