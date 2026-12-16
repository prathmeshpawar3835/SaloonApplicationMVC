# Implementation roadmap

Keep a recoverable source checkpoint at each phase and update [progress](IMPLEMENTATION_PROGRESS.md) and [feature parity](FEATURE_PARITY_MATRIX.md) with the build, tests, migration impact and remaining work. Phase numbers correspond to the requested scope. Security, relational integrity and test work recur as each feature ships.

| Phase | First implementation and verification gate |
| --- | --- |
| 0 Audit | Inventory the original code and reports. Run Release build, four suites and dependency scan. Record the baseline separately from changes. |
| 1 Framework and architecture | Patch confirmed dependency advisories. Verify .NET 10 tooling, package graph and hosting, then retarget. Improve runtime configuration, job ownership, health and cancellation through existing services. Preserve rounding and clock behavior with fixtures. |
| 2 UI system | Inventory existing layout/theme tokens. Extend the existing Razor components for navigation, forms, tables, states and dialogs. Prove light/dark/custom, keyboard, reduced motion and critical WCAG 2.2 AA flows across viewport sizes. |
| 3 Customer | Protect private media and account sessions first. Extend the existing Shop/Book/Discover routes with navigable storefront, discovery, stylist/hairstyle features, booking availability and safe checkout. Finish PWA update and consent flows. Test SQL booking and stock races before rollout. |
| 4 Owner/reception | Improve current dashboard, scheduling and POS, CRM/Khata and consent, inventory, HR, stored value, campaigns and reporting. Reconcile metrics and financial outcomes. Define a separately testable offline sync proof before enabling provisional operations. |
| 5 Employee | Improve My Day and mobile navigation, assigned work, attendance and self-service. Verify all salary, commission and colleague access checks. |
| 6 Platform/SaaS | Extend existing plans, usage, lifecycle, reconciliation and admin workflows. Define MRR/ARR and churn and verify approval-based support access and export access on expiry. |
| 7 Integrations | Exercise Razorpay server order/capture/amount/refunds and payment reconciliation with test credentials. Exercise delivery status and retries for WhatsApp, SMS, SMTP and push with consent. |
| 8 Optional AI | After core reliability gates, add opt-in and entitlement-managed provider integrations, retention, cost/limits and manual fallback. Verify authorization and explicit action confirmation. |
| 9 Localization | Expand English, Marathi and Hindi resources through browser scripts, checkout, notifications, exports and help. Verify native wording and Indian number, tax and invoice display. |
| 10 Security | Deliver scoped checks and tests with each feature, then complete OWASP-aligned review across tenants, branches, files, exports, jobs, caches, accounts and payments. |
| 11 Data and migrations | Package incremental changes. Verify scripts on clean SQL, representative pre-change records and sanitized staging. Reconcile keys, counts and monetary balances, then rehearse restore. |
| 12 Performance | Capture representative mobile and load baselines, measure p95 and LCP, then tune measured queries and assets. Verify stock, checkout, booking and report behavior at load. |
| 13 Automation | Extend the four projects for uncovered unit, SQL, security, browser and concurrency cases. Report coverage of critical logic and collect per-suite evidence. |
| 14 DevOps | Verify CI, publish and migration artifacts, staging slots, monitored failures, backups and restore. Run staging smoke tests and record recovery objectives. |
| 15 Onboarding and support | Extend current Setup, support and documentation with verification of existing import, booking link and QR flows. Conduct a pilot and route findings back into verified fixes. |

## Pilot and release gates

Recruit 5–10 salons with at least one small barbershop, ladies' beauty parlour, unisex salon and premium studio. Include a multi-branch salon where available and exercise staff who belong to only one branch. Assign an owner, receptionist and stylist contact at each pilot site. Begin with staging and synthetic data. Start from salon registration and run at least one complete booking, standard bill, checkout and refund rehearsal before collecting operational feedback.

| Measure | Collection approach |
| --- | --- |
| Onboarding duration | Minutes from registration to first available branch, service, staff and publishable booking link. Record blocked setup steps. |
| Billing duration | Median and p90 time from opening a clean POS form to a finalized invoice on routine trained-staff transactions. Record scan, number of lines and tender type. |
| Booking and checkout completion | Confirmed bookings or placed orders divided by eligible started workflows. Record the step and error reference for each abandonment where available. |
| Repeat booking and owner adoption | Repeat customers over the observation window and owner-active days per salon per week. Define cohorts before comparing sites. |
| Operational defects and support | Count by severity and workflow. Link sanitized error reference IDs and record time to resolution. |
| Satisfaction and renewal intent | Weekly 1–5 scores by role, then a closing owner question on renewal intent and the reason. |

Collect weekly feedback with salon category, role, device, language, workflow, expected and actual results, severity and a sanitized reference ID. Keep customer records and provider credentials out of pilot feedback. Triage financial, booking, access and day-to-day operation defects first. Re-run affected SQL, permission and browser flows in staging before expanding the pilot. First review after one week and assess readiness after a full trial window with sufficient observations for each critical workflow.

Production release requires a supported runtime, critical security and financial regression evidence, a staged migration and verified restore, provider integration evidence, responsive/localized flows, measured performance and a completed release checklist. The [readiness report](PRODUCTION_READINESS_REPORT.md) records the current gap.
