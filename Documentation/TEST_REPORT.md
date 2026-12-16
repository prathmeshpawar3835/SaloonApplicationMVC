# Test report

Run on 15 Dec 2026, Windows 11, .NET SDK 9.0.320, SQL Server 2022 Express, Microsoft Edge (Playwright). Counts are copied from the final `dotnet test` output of each project.

| Suite | Passed | Failed | What it covers |
|---|---|---|---|
| `SalonMitra.UnitTests` | 33 | 0 | GST and discount maths, refund, salary, commission, loyalty, membership, subscription state and proration, availability |
| `SalonMitra.IntegrationTests` | 130 | 0 | Real database and the running app: tenant isolation, billing/stock/loyalty/commission and refunds, purchasing, payroll, leave, offers, portal, commerce and webhook, messaging queue, backup, concurrency (last-unit race, duplicate bill, payroll twice, duplicate payment callback), soft delete, dummy gateway, dummy messages, image shrinking; shop (10: branch visibility, server-side pricing and stock caps, idempotent orders, billing on hand-over, nearest-branch maths, picture ratios, media visibility, closed shop, staff-page access); customer ledger, receive-payment allocation, credit limit, dues ageing, khata import/post/undo (fake reader) and the line parser |
| `SalonMitra.SecurityTests` | 5 | 0 | Cross-tenant ids, staff reaching owner pages, plan limits, markup and bad input, missing antiforgery token and lock-out |
| `SalonMitra.UITests` | 16 | 0 | Real browser, desktop and phone sized: a full-day workflow from the platform admin creating a custom plan and a salon, through branding, staff, catalogue and stock, check-in, an online booking, serving and billing with a barcode, stock/commission/report checks, payroll and a refund, plus the customer shop at desktop, tablet and phone widths (no sideways scroll, no broken or stretchable pictures) and a register-to-order flow, plus navigation and a missing-page check and a load of 62 screens each with checks for sideways scrolling and script errors; screenshots in `artifacts/screens` |
| **Total** | **184** | **0** | |

## Language and help centre tests (added this round)
* Integration (`LanguageTests`, 12): both dictionaries load and have identical keys; no empty translation and no lost `{0}` placeholder; values, units and month names survive translation; scripts, textareas and input values are left alone; choosing a language changes the page and is remembered on the next request; unknown codes and outside return addresses are refused; forms still carry their antiforgery token; each role gets its own help answers in the chosen language; customers reach help from the booking page; every help entry exists in all three languages.
* UI (`LanguageScreenTests`, 4 cases): the owner screen in Marathi, Hindi and English at desktop and phone size with no sideways scrolling or script errors; the switcher on the sign-in page; help search and opening answers on a phone.
* These ran from a copy of the solution because the original output folder was locked by a running copy of the app. The suite was run once in full; the UI suite was run a second time after one test assertion was corrected and after freeing disk space (the first run of the screen test stopped with "not enough space on the disk", which is not a product fault).
* **Not checked:** the quality of the Marathi and Hindi wording by a native speaker. The text was written by the assistant, using the terms already in the project's resource files. Have someone who reads both review the screens and `Resources/lang/*.json` before launch.

## Honest limits
* Counts are from one machine. The browser tests use Edge only.
* **Never run against real accounts:** Razorpay, WhatsApp, SMS and SMTP are covered only through dummy mode and request-building code.
* Camera barcode scanning was not tried with a real camera.
* The Docker files and the IIS guide were written but never executed.
* There is no load or performance test, and no automated accessibility audit beyond labels and layout checks.
* The screen test records problems (sideways scroll, console errors, failed requests) in `artifacts/screens/*/problems.txt`; both files were empty on the final run (the 62 screens are still loaded in English; the language screens are covered by `LanguageScreenTests`).
* An intermittent desktop timeout in the screen test was seen once earlier and has not recurred; its cause was not found.

## Problems found and fixed while testing this round
* The reconcile screen's `[HttpPost]` had moved onto the wrong action, so the screen returned 404 and "mark invoice paid" was reachable by GET. Fixed.
* Missing pages returned an empty response; they now show a friendly page (GET only, so webhooks and posts keep plain status codes).
* The richer demo data broke two tests that assumed one stock row; the tests now name the row they mean.

## Growth features round
* Integration, new: `StoredValueTests` 7, `WaitlistTests` 3, `NoShowTests` 4, `ConsentTests` 4, `ReviewRequestTests` 4, `RebookTests` 4, `GrowthToolsTests` 4 (30 in all). They cover double-spend with three tills, cross-tenant access, idempotent fees, public token pages, job opt-in and once-only messages, formula neutralising in exports, and the opt-in directory.
* UI: the screen walk now includes /GiftCards, /Waitlist, /NoShowFees, /Consents, /Rebook, /Owner/Reviews, /Owner/Insights, /Owner/Accounting and /discover.
* The first full run had 2 failures (a help topic name, and an older logo test that counted my new consent photo files as logos). Both were fixed (test counted files of every kind; now it counts logos) and the integration suite was run again in full: 120 passed. Unit, Security and UI were not re-run after those two fixes, which touched neither.

Run 16 Dec 2026 after the premium UI and shop work: Unit 33, Integration 130, Security 5, UI 13, all passed. Shop pictures were checked in the browser only with the seeded demo (illustrations); real uploads are covered by the image tests, not by a browser upload test.

After the sign-in redesign: Unit 33, Integration 130, Security 5, UI 16 (three new sign-in checks at desktop, tablet and phone width), all passed.
