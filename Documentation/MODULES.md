# Modules

Where each module lives and what it does. See `TRACEABILITY.md` for the mapping to the specification sections.

| Module | Who | Screens |
|---|---|---|
| Platform administration | Super Admin | Dashboard, Salons (create, suspend, extend, support access), Plans, Payments and **Reconcile**, Platform reports, Integrations, Platform (team, alerts, settings), System (backups, audit, sign-in history), Support tickets with assignment, Help/FAQ |
| Subscriptions and commerce | Owner / Admin | Plans with trial, grace, limits; online renewal and upgrade with proration; coupons; auto-renewal reminder invoice; invoice list |
| Onboarding | Public | Free trial sign-up, email verification |
| Owner dashboard | Owner | Sales today/month/year, upcoming appointments, walk-ins, profit, expenses, attendance, birthdays, memberships ending, subscription card, charts |
| Branches | Owner | Branches with hours, manager, branch-wise data |
| Services and catalogue | Owner | Services with image, duration, branch prices, labels, soft delete |
| Customers | Desk / Owner | List with search, filters, paging; history, loyalty, referral code, notes, allergies, tags; delete (owner) |
| Appointments | Desk | Day/week/month views, multi-service, no double booking, walk-in queue, reschedule, advance, status flow; booking form is a modal |
| POS billing | Desk | Cart, barcode and camera scan, GST (CGST/SGST/IGST), discounts, coupons, points, memberships, split payment, hold/resume, partial refund and credit notes, print |
| Inventory and purchasing | Owner | Products, branch stock, adjustments, transfers, stock count, ledger, suppliers, purchase orders and receiving, returns, service material consumption |
| Staff | Owner | Staff accounts and permissions, documents, photo, shifts, attendance with corrections, leave, payroll with payslips, commission rules and slabs |
| Employee portal | Employee | My appointments, attendance, payslips and pay, profile |
| Offers | Owner | Membership plans, coupons, loyalty rules, referral rewards |
| Accounts | Owner | Expenses (one-off and monthly), accounts summary, reports with Excel and PDF export |
| Marketing | Owner | Customer groups, campaigns through WhatsApp/SMS/email (opt-out aware), templates |
| Online booking | Customer | Public booking page per salon, OTP/code sign-in, registration with referral code, my appointments, reviews, terms and privacy |
| Notifications | Everyone | Bell with live updates, per-user muting by kind |
| Theme | Owner | Presets, colours, logo and favicon upload, light/dark |
| Files | System | Typed uploads, image shrinking, storage limit per plan |
| Jobs and backups | System | Hangfire jobs, daily backup with verification |
| Customer ledger and old khata | Owner (receive payment: all desk roles) | Statement with running balance, receive payment across bills, credit limit, dues by age, photo/Excel/typed import of paper khata with review, post and undo (`LEDGER_AND_KHATA.md`) |


See `GROWTH_FEATURES.md` for gift cards and wallet, waiting list, deposits and no-show fees, consent forms, reviews, rebooking prompts, accounting export, Discover, branch comparison and smart suggestions.

## Online store and customer shop
See PREMIUM_UI_AND_SHOP.md: owner Online store, Shop orders, customer area at /shop/{slug}.
