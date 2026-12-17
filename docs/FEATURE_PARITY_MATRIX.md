# Feature parity matrix

## Customer access changes

Existing password, salon password reset and booking sign-in remain. CustomerSession binds signed cookies to a specific salon, customer and revocation stamp. PortalTests and ShopTests passed OTP-only sign-in, replay, logout across devices and private photo denial after revocation. Online booking and shop feature gates still apply. External SMS, manual accessibility and full subscription permutations remain open.

## Pickup and billing changes

Pickup remains pay-at-branch. Placing an order reserves units for a configurable period. On-hand counts and stock movements still change at invoice time. POS and stock transfers respect active holds. Order completion and invoicing commit together. Eligibility still requires the shop, booking and inventory features for customer orders, and the billing policy and feature for desk processing. The expiry query uses tenant and branch filters. SQL tests in ShopTests exercise two checkouts, cancellation, expiry and simultaneous handover. MigrationTests checks old order relationships and amounts. Manual desk acceptance and a complete subscription combination audit are pending.

Original behavior, data tables and policies are described per module in the [feature inventory](EXISTING_FEATURE_INVENTORY.md). The references below are coverage entry points. Manual acceptance and complete per-feature permission, entitlement and database verification are still open unless explicitly recorded. A test suite passing establishes the cases it executes.

| Original functionality and invariant | Updated status | Permission, subscription and database checks | Automated regression reference | Manual status |
| --- | --- | --- | --- | --- |
| Staff login, lockout, email and TOTP, session revocation | Baseline captured | Identity/role, account scope, security stamp | `AccessTests`, `WebTests`, `SystemTests` | Pending |
| Trial registration and setup | Baseline captured | Public signup switch, tenant and trial/plan provisioning | `WebTests`, `FlowTests` | Pending |
| Owner KPI dashboard, branches and defaults | Baseline captured | Owner, branch filters, branch quota and transaction totals | `ReportTests`, `WebTests`, `SettingsTests` | Pending |
| Branding customization, modes and language | Baseline captured | Owner, Branding writes, theme/locale persistence | `SettingsTests`, `LanguageTests`, `LanguageScreenTests` | Pending |
| Services, catalogue and branch prices | Baseline captured | Services permission, plan limit and ServiceBranches integrity | `ServiceTests`, `CrmInventoryTests` | Pending |
| Desk appointments, walk-ins, waitlist, deposits and fees | Walk-ins enter the waiting queue in one transaction. Booking attempts across stylists share one monthly allowance. | Appointments policy and feature gate, branch-scoped lookups, SQL stylist and tenant quota locks | `ConcurrencyTests` verifies final allowance and persisted queue state. Existing `WebTests`, `WaitlistTests`, `NoShowTests` cover related flows. | Pending |
| CRM, import/export, protected merge | Baseline captured | Customers entitlement, owner-only actions, preserved history | `CrmInventoryTests`, `DeletionAndTestModeTests` | Pending |
| Ledger, dues, credit limit, Khata review/post/undo | Baseline captured | Customers entitlement, owner on Khata, source files and immutable financial history | `LedgerTests`, `KhataParserTests` | Pending |
| Consent forms/photos and token signing | Baseline captured | Customers permission and token/file scope | `ConsentTests` | Pending |
| POS and receipts, split tender, refunds/credit notes and taxes | Baseline captured | Billing, branch, public receipt token, invoice numbers, payment and stock transactions | `BillingCalculatorTests`, `PosTests`, `ConcurrencyTests`, `FlowTests` | Pending |
| Memberships, coupons, referrals and loyalty | Baseline captured | Memberships/Billing, server redemption and balance history | `OfferTests`, `RulesTests`, `PosTests` | Pending |
| Gift cards and wallet | Baseline captured | Billing, issue/expiry and nonnegative balance paths | `StoredValueTests` | Pending |
| Inventory, supplier, purchasing, materials and stock returns | Baseline captured | Inventory, branch and product limits, movement traceability | `PurchasingTests`, `CrmInventoryTests`, `ConcurrencyTests` | Pending |
| Staff, permissions, HR, payroll and payslips | Baseline captured | Owner/employee-self, attendance permission, Staff/Payroll entitlements and privacy | `StaffTests`, `PayrollTests`, `PayrollFlowTests`, `AccessTests` | Pending |
| Employee self-service and assigned work | Baseline captured | Current employee identity, branch and feature checks | `StaffTests`, `AccessTests`, `ScreenTests` | Pending |
| Cash, expenses, accounting exports and insights | Baseline captured | Accounts/Reports policies, branch and export data boundaries | `ReportTests`, `GrowthToolsTests` | Pending |
| Owner and platform reports, comparison and exports | Baseline captured | 42 owner keys and three platform keys listed in inventory. Reports policy/feature or SuperAdmin and branch/transaction reconciliation. | `ReportTests` and per-report cases still required | Pending |
| Discover, public booking, customer accounts/history | Baseline captured | Online Booking, tenant slug and customer-record scope | `GrowthToolsTests`, `PortalTests`, `CommerceTests`, `FlowTests` | Pending |
| Customer shop, media, desk fulfillment and billing | Private media caching fix verified against the existing endpoints. | Owner storefront feature, desk Billing, tenant/branch and customer scope, stock and order references | `ShopTests` passed for visibility, staff preview, own-profile and public conditional requests. `ShopFlowTests` covers the store and orders. | Pending |
| Reviews, rebooking and marketing | Baseline captured | Customer/Marketing features, token ownership and consent | `ReviewRequestTests`, `RebookTests`, `GrowthToolsTests` | Pending |
| Notifications, jobs, help, support, uploads and backups | Baseline captured | Member notifications, SuperAdmin jobs, tenant file permissions, backup scope | `SystemTests`, `LanguageTests`, `ScreenTests` | Pending |
| Subscriptions, plans, webhooks and payments | Baseline captured | Owner/SuperAdmin controls, trial/grace/export, order uniqueness, verified callback paths | `CommerceTests`, `ConcurrencyTests`, `RulesTests` | Pending |
| Platform administration and support approval | Baseline captured | SuperAdmin and owner approval, audit and tenant access | `WebTests`, `CommerceTests`, `FlowTests` | Pending |
| PWA and offline fallback | Baseline captured | Only declared static files cached by service worker | `ScreenTests` for layout. Install and cache acceptance pending. | Pending |

Current suite execution and known baseline failures are recorded in [implementation progress](IMPLEMENTATION_PROGRESS.md).
