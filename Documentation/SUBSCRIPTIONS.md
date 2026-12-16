# Subscription guide

A salon has at most one active **term** (plan + dates). A plan defines price, billing cycle (monthly, quarterly, yearly, custom days, lifetime), trial days, grace days, limits and features.

| State | Rule |
|---|---|
| Trial / Active | Everything in the plan works; limits apply (branches, staff, customers, appointments per month, storage). |
| Grace | After the end date, still usable for the plan's grace days, with a warning. |
| Expired | **Read-only**: records can be viewed and the subscription page can be used to pay; actions marked `AllowWhenExpired` still work. |
| Suspended | By the platform admin; sign-in is blocked with a message. |

* **Upgrade or change plan**: unused days of the current term are credited (`SubscriptionRules.UnusedCredit`, counting today) against the new price.
* **Online payment** creates a subscription invoice and a gateway order; the term starts once the payment is confirmed (browser signature or webhook), exactly once.
* **Coupons**: percentage or amount, validity dates and an optional limit of uses.
* **Auto-renewal**: when switched on, three days before the end the system raises a renewal invoice and notifies the owner. **It does not charge a card automatically.** The owner pays the invoice.
* **Cancel**: the owner can cancel; the term runs to its end date.
* **Manual**: the platform admin can extend a term or mark an invoice paid (recorded in the audit).
