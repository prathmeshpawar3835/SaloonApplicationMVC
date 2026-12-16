# Growth features (added 15 Dec 2026)

Added after a comparison with other salon software. Each has real screens, services, database tables and automated tests. This page also says plainly what each one is **not**.

| # | Feature | Where (menu) | Who | Tables / columns added |
|---|---|---|---|---|
| 1 | Gift cards and customer wallet | Gift cards; Customer ledger | Billing users | `GiftCards`, `GiftCardEntries`, `WalletEntries` |
| 2 | Waiting list | Waiting list; "Join the waiting list" on the booking page | Appointment users, customers | `WaitlistEntries` |
| 3 | Deposits and no-show fees | Deposits and fees; Settings | Appointment users (owner waives) | `NoShowFees`, `Tenants.NoShowFee`, `Tenants.ChargeLateCancel` |
| 4 | Consent forms | Consent forms | Customer users; owner edits templates | `ConsentTemplates`, `ConsentRecords`, `ConsentPhotos` |
| 5 | Review requests and replies | Owner > Reviews; `/review/{link}` | Owner; customers by link | `ReviewRequests`, `Reviews.OwnerReply/RepliedUtc`, `Tenants.AutoReviewRequests/GoogleReviewUrl` |
| 6 | Rebooking prompts | Due to come back | Customer users (owner switches auto-send) | `RebookPrompts`, `Services.RebookAfterDays`, `Tenants.AutoRebookPrompts` |
| 7 | Accounting export | Owner > Accounting export | Report users | none (audit log entry only) |
| 8 | Public Discover page | `/discover`; Settings | Anyone; owner opts in | `Tenants.ListInDirectory`, `Tenants.City` |
| 9 | Branch comparison | Reports > Branch comparison | Report users | none |
| 10 | Smart suggestions | Owner > Smart suggestions | Report users | none |

All changes are in one migration, `SalonGrowthFeatures`. `Database/schema.sql` was regenerated from it.

## How each works
1. **Gift cards and wallet.** A card has a code (`GC` + 10 characters), a value, an optional expiry and a balance that can never go below zero or above its value (database check). At billing choose *Gift card* (type the code) or *Wallet*. Spending is a conditional update, so two tills cannot spend the same balance. Sold cards are a liability, not income, until spent. Cancelling a bill puts the money back. Refunds to a gift card are refused; refunds to the wallet are allowed.
2. **Waiting list.** Staff or a logged-in customer (up to three waiting entries) ask for a service in a date and time window. When an appointment is cancelled or marked no-show, matching entries are notified once. Staff book from the list in one click.
3. **Deposits and fees.** Staff take a deposit on a booking (cash goes through the cash register). When a booking is marked a no-show (or cancelled late, if switched on), the fee is taken from the deposit, then the wallet, and the rest is added to what the customer owes. One fee per appointment. The owner can waive it and the money returns to the wallet.
4. **Consent forms.** The owner writes templates with yes/no questions. Staff make a form for a customer and get a 14-day link to open on a tablet or copy. The customer answers, types their name and signs, or declines. The wording is saved with the signed copy. Staff can attach up to 10 photos (before and after).
5. **Reviews.** Switch on automatic rating links and the hourly job makes one link per finished visit 2 hours after it ends (and queues a WhatsApp or SMS message if one is set up). Without that, copy links from the Reviews page. A rating of 4 or 5 invites the customer to your Google review link; 1 or 2 alerts the owner. The owner can write a reply to each rating; replies are kept on the Reviews page only (they are not shown to customers).
6. **Rebooking.** A customer is "due" when the days since their last completed visit pass the service's own *come back after* setting, or their own average gap for that service (14 to 180 days, needs two visits). Customers with an upcoming booking or a nudge in the last 30 days are left out. Messages go only to customers who agreed to marketing.
7. **Accounting export.** CSV in Xero sales-invoice layout, QuickBooks layout, or a day book with CGST/SGST/IGST. Cancelled bills are omitted and credit notes are negative. Text that could run as a spreadsheet formula is neutralised. Each export is written to the audit log.
8. **Discover.** Public list of salons that opted in and have online booking on. It shows name, city, average rating, service count and starting price, and links to the salon's own booking page. Nothing else is exposed.
9. **Branch comparison.** Sales, bills, average bill, bookings, completed, no-shows and rating for every active branch, with Excel and PDF export like any report.
10. **Smart suggestions.** Six fixed rules: quietest hour, a service down by a third, regulars gone for 90 days, high no-show rate, falling ratings, unanswered low ratings. Each shows its figures.

## What these are not (read this)
* **Not an AI.** Smart suggestions are arithmetic on your own data. There is no machine-learning model and no AI service key.
* **Not an Xero/QuickBooks integration.** It produces files for import. No login, no live sync. Account codes (200 for Xero) and tax names are defaults your accountant may need to change on import; first import should be tried on a small range.
* **Not a full marketplace.** Discover is a directory with ratings and a link. No central cart, payments, ranking, maps or cross-salon accounts.
* **Not chain management beyond what existed.** Branches already shared customers, memberships and staff. The new part is the side-by-side branch report. Central price lists and per-branch pricing are not built.
* **Messages are not real until you configure them.** Review links and rebooking messages go into the same outbox as reminders. With no WhatsApp/SMS account set up, nothing is sent; the screens say so and give manual alternatives (copy link, "Called").
* Consent links are not sent automatically; staff copy them.
* Marathi and Hindi cover the menu, headings, buttons and main messages of the new screens. Some long helper sentences and the messages of the gift card, waiting list, no-show and consent screens still show in English.
* Browser-level (Playwright) tests walk every new page at desktop and phone size, but the booking-page waiting-list form, consent signing on a real tablet and the rating page on a real phone were exercised through HTTP tests, not by a person.
