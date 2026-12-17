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

---

# Added 17 Dec 2026 (second round)

| Feature | Where | Notes |
|---|---|---|
| Walk-in queue | Walk-in queue (menu); `/queue/{salon}/join`, `/ticket/{id}`, `/board`; QR poster at `/Queue/Poster` | Tokens numbered per branch per day under a lock. One mobile once in line. Board shows first names and numbers only. Wait time is an estimate, not a promise. |
| Assistant | Assistant (menu, everyone signed in); chat button on booking pages | Fixed backend questions per role; a language model only words the answer from facts the app supplies. No model connected: automated answer, labelled. Cannot change anything. Providers: Ollama or any OpenAI-compatible endpoint, set under `Ai` in configuration. |
| Earliest free time and Book again | Booking page, My bookings | Searches up to the salon's "days ahead" setting. The booking itself still goes through the normal checks. |
| Customer groups and win-back | Marketing | Best customers, New, Came only once, Slipping away, Lapsed, with counts. Optional automatic "we miss you" message once per lapse, opted-in customers only, at most 50 a day per salon, only when WhatsApp or SMS is set up. |
| Setup progress | Dashboard banner, Set up your salon | Nine steps, all worked out from real data. |
| Plan fit | Subscription | Usage over 80% warns. A smaller plan cannot be requested while current branches, staff or customers exceed its limits. |
| Permissions | Permissions | New: Download report files, See staff salaries (read-only payroll). Staff can be given several branches and switch between them from the top bar. |

**Database (all additive).** `QueueAssistantIndexes`: tables `QueueTokens`, `AiConversations`, `AiMessages`, two indexes on invoices and appointments. `ExportPermission`: data only, copies the reports permission to the new download permission. `WinBackSettings`: two columns on `Tenants`. `StaffBranches`: one table.

**What these are not.**
* The assistant has not been tried against a real Ollama, Groq or Gemini endpoint; tests use a fake provider. It does not stream answers and cannot book, cancel or order for anyone.
* Win-back and queue messages are not real until WhatsApp or SMS is configured.
* A person with several branches works in one at a time. If the same sign-in is used on two devices, switching on one changes the branch stored for the other at its next sign-in.
* Salary permission is read-only; creating, approving and paying salaries stays with the owner.
* The recurring-appointment, buffer-time and automatic stylist-balancing ideas were not built.

---

# Quick billing (17 Dec 2026)

**What changed on Billing (owner and staff with the Billing permission).**
* The customer drop-down is now a search box. Type part of a mobile number or a name: matches show name, mobile, loyalty points, "Member" and any amount owed. Pick one, or press Enter for the first.
* A number or name that matches nobody offers "+ New customer". Name and mobile are both optional. The customer is created when the bill is saved, in the same step as the bill, so a failed bill leaves no half-made customer. The same mobile (compared on its last 10 digits) always reuses the existing customer.
* A new customer with no mobile gets a stand-in number starting with "NO" so the salon's one-customer-per-number rule still holds. The stand-in is never shown in the customer search, and appointment and membership reminders skip such customers; greetings and win-back only go to customers who opted in, and new customers start with consent off. (The Customers list and other screens that print the raw mobile column may still show the stand-in.)
* Leave the box empty for a walk-in. A walk-in must be paid in full; an unpaid balance still needs a named customer.
* A mobile that is typed but is not 10 to 14 digits is refused with a message, not guessed.
* Search box above the tiles: type "hair", Enter adds the first match. "Paid in full by Cash / UPI / Card" buttons, and Ctrl+Enter saves.
* Saving twice (double click, slow network) still makes one bill and one customer.

**Not done.** The signed-in stylist is not pre-selected as the staff member on each line, because a login is not linked to a staff record in a way billing can read (the "Staff" drop-down per line is unchanged). Recent and popular tiles and a repeat-last-bill button were not built. There is no profile-completion prompt after saving. The one-minute figure is a scripted browser run, not measured on a real counter.

**Database.** None.

---

# Find-or-add customer box everywhere (17 Dec 2026)

The box from quick billing is now one shared component (`Views/Shared/_CustomerPicker.cshtml` and `wwwroot/js/customer-picker.js`). Owners, and staff holding the Appointments, Billing or Customers permission, can search or add a customer without leaving the screen on:

* Billing (as before)
* New appointment and Walk-in (Appointments)
* Add to the waiting list
* Send a consent form
* Move a gift-card balance to a wallet (it used to ask for a customer ID number)

Search is at `/CustomerSearch/Find`, limited to the signed-in salon. A customer typed in is found by the last 10 digits of the mobile or created when the form is saved, by `CustomerService.ResolveAsync`. Name and mobile are both optional; a screen that needs a customer still stops with a message when nothing at all is chosen or typed. A name without a mobile is saved with a hidden stand-in number.

**Not covered.** The Customers screen keeps its own full add and edit form. The online booking page for customers is unchanged (customers register themselves). The controllers still load up to 1,000 customers per page for the old drop-downs, which are no longer shown; that is unused work to remove later.
