# Languages and the help centre

SalonMitra runs in **English, Marathi (मराठी) and Hindi (हिन्दी)**. Every signed-in user and every customer on the booking pages can switch language at any time, and the help centre explains each function in all three.

## How a person changes language

| Who | Where |
|---|---|
| Anyone on the sign-in page | The English / मराठी / हिन्दी links in the top corner |
| Salon owner, staff, platform admin | The same links in the top bar of every page |
| Customer on a booking page | The links in the header of the booking portal |
| Salon default | Owner > Settings > Region and language (used until a person picks their own) |

The choice is stored in a cookie called `sm_lang` (one year, `HttpOnly`, same-site Lax). It follows the person across pages and across sign-in and sign-out on that device. **No database change was needed** and no personal data is stored. A person who uses two devices picks once on each.

## What is translated

* All screen text: menus, headings, buttons, labels, table headings, placeholders, tooltips, confirmation questions and the messages shown after saving or when something is refused.
* Messages that carry values (for example "Only 3 of Haircut can be returned.") through patterns, where the value is kept and the words around it are translated.
* Month and weekday names, `AM`/`PM`, and units such as `30 min`, `3 left`, `days`.
* The help centre, which is written by hand in each language rather than machine translated.

## What is deliberately not translated

| Item | Why |
|---|---|
| Names typed by users (customers, staff, services, products, branches, plan names) | They are data, not interface text. |
| Dates and numbers | They keep the `en-IN` format (for example `15 Dec 2026`, `₹1,200.00`) so reports, Excel exports and PDFs stay consistent. Only the month and day words change. |
| Email, SMS and WhatsApp message bodies sent to customers | They are built on the server in English from templates the owner edits. The owner can write the template in any language. |
| Text produced by JavaScript at run time (a few chart tooltips) | The CSP forbids inline script and the dictionary works on the HTML the server sends. |
| Exported Excel and PDF files | They follow the report's own English headings. |

## How it works

1. `Resources/lang/mr.json` and `hi.json` hold English phrase -> translation pairs (about 1,300 each). A phrase containing `{0}` or `{1}` is a pattern for text with values.
2. `Infrastructure/Localizer.cs` contains `TranslationMiddleware`. For a non-English choice it buffers an HTML response, translates text nodes and the `placeholder`, `title`, `aria-label`, `alt` and `data-confirm` attributes, and leaves `<script>`, `<style>`, `<textarea>` and comments alone. JSON, files, SignalR and health checks are skipped.
3. `Prefs.Current.Language` follows the cookie, so `<html lang>` is correct for screen readers and browsers.
4. The older `Text.resx` tag helper is still active and its phrases were copied into the dictionaries, so nothing translated before has changed.

The page layout is unchanged between languages. Devanagari text is a little longer than English in some labels; the screens were checked at desktop and phone width for sideways scrolling in all three languages (`LanguageScreenTests`).

## Adding a phrase or fixing a translation

Edit the entry in both `mr.json` and `hi.json` (the same English key in each) and restart. A unit test fails if the two files have different keys, if a translation is empty, or if a `{0}` placeholder is missing from either side.

To find untranslated text in development:

```powershell
$env:Localization__LogMissing = "true"
dotnet run --project src/SalonMitra.Web
```

Browse the pages in Marathi or Hindi, then open `/dev/missing-translations` (Development only) to see every English phrase that stayed English, most frequent first. Demo data such as customer names always appears there and can be ignored.

## The help centre

Open **Help** in the menu (or the footer of a booking page). It has four tabs and a search box:

| Tab | Questions | Topics |
|---|---|---|
| Salon owner | 26 | Getting started, appointments, billing, customers, staff and payroll, inventory, marketing and offers, reports and accounts, settings and security, subscription |
| Staff member | 8 | Signing in, today's work, attendance, leave, salary, permissions, password, language |
| Customer | 6 | Booking, cancelling and changing, missing times, past visits and points, privacy, language |
| Platform admin | 7 | Registering salons, plans, suspending, integrations, reconciliation, support tickets, system health |

The tab opened first matches the signed-in role. Customers reach it without signing in from the booking page footer (`/book/{slug}/help`), where the Customer tab opens first. The other tabs are visible to anyone who opens them, because the answers describe how the screens work and contain no salon data. Search filters the questions as you type and opens the matches. The text lives in `Infrastructure/HelpContent.cs`; every entry has all three languages, and a test checks that none is missing or left in English.
