# User manual

The full illustrated manual is [SalonMitra-User-Manual.pdf](SalonMitra-User-Manual.pdf). Rebuild it with the steps at the top of guide/build-guide.js.

Three kinds of people sign in at the same address and choose a portal on the sign-in page: **Salon owner**, **Staff**, **Platform admin**. Customers use the salon's public booking page.

## Platform admin (Super Admin)
* **Salons**: create a salon (owner login, first branch, plan), suspend or reactivate, extend a subscription, open *support access* (read-only look at a salon, recorded in the audit).
* **Plans**: price, billing cycle, trial days, grace days, limits (branches, staff, customers, appointments, storage) and the feature list. Salons only see features in their plan.
* **Payments / Reconcile**: subscription invoices, coupons, and a comparison of gateway orders against what was recorded, with a button to re-apply a missed payment.
* **Integrations**: Razorpay, email, WhatsApp, SMS accounts and the Dummy/test mode switches (`INTEGRATIONS.md`).
* **Platform**: add platform team members, platform alerts (failed backup, new ticket, salon reply).
* **System**: backup history and "Back up now", audit trail, sign-in history. `/jobs` shows background jobs.
* **Support**: tickets from salons, assign to a team member, reply; **Help** is a searchable, role-by-role how-to guide in English, Marathi and Hindi (see `LANGUAGES.md`); anyone can switch language from the links at the top of every page.

## Salon owner
1. **Setup**: add services, products, staff, branches. The Dashboard shows today, month and year sales, appointments, walk-ins, profit, expenses, attendance, birthdays, memberships ending and your subscription status.
2. **Appointments**: pick a day/week/month; *New appointment* opens a form; *Walk-in* adds a customer to the waiting queue at the first free time. Change status as the customer arrives and is served; *Bill* opens the POS with the services filled in.
3. **Billing**: scan or search items, choose customer, apply discount, coupon, loyalty points or membership, take one or more payments, print. Hold a bill and resume it later. Refunds make a credit note and put stock and points back.
4. **Customers**: search and filter (gender, owes money, agreed to offers), open a customer for history, points, referral code, notes. Only the owner can delete a customer; the number becomes free and old bills keep the name.
5. **Inventory / Purchases**: products per branch, adjustments, transfers, stock count, suppliers, purchase orders, receive stock, return to supplier, record what is owed.
6. **Staff**: accounts, permissions, shifts, attendance, leave, payroll and payslips, commission rules.
7. **Offers, Accounts, Reports, Marketing, Theme, Settings, Subscription** as in the left menu. Reports export to Excel and PDF.
8. **Subscription**: see the plan, pay or renew online, switch plan (unused days are credited), turn on the renewal reminder invoice, or cancel.

Deleting a service, product, supplier or customer hides it everywhere but keeps every old bill and purchase intact.

## Employee
The portal shows **My appointments** (start and complete), **My attendance** (check in, break, check out), **My salary** (payslips once approved) and **My profile**. Staff with extra permissions see those extra menu items. The bell shows leave decisions, payslips and new appointments; *Preferences* lets you mute kinds of notification.

## Customer
On the salon's booking page: choose branch, services, stylist and a free time; sign in with a password or a one-time code; see and cancel your appointments; share your referral code; leave a review after a visit.

## Customer ledger, udhar and old khata
Customers › pick a customer › **Ledger and khata** shows what they owe with every bill and payment. **Receive payment** settles the oldest dues first. The owner can set a **Credit limit**. To bring in a paper khata, press **Old khata and udhar** on Customers, add a photo, an Excel sheet or type the lines, check each line, tick the right ones and **Post**. A posted page can be undone. Details and limits: `LEDGER_AND_KHATA.md`.
