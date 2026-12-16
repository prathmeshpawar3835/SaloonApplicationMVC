# Customer ledger, udhar and old khata import

## What it does
* **Customer ledger** (`Customers › a customer › Ledger and khata`): every bill, payment, money returned, credit note and old-khata entry with a running balance, printable. Bills and their payments are read from the invoices; only dues carried over from the paper book, money received against them and corrections are stored as ledger rows (`LedgerEntries`).
* **Receive payment**: one payment settles the old-khata balance first, then the oldest bills, and tells the user where the money went. Refused if it exceeds what is owed or has more than two decimals. Runs under the same per-salon billing lock as bill payments.
* **Credit limit** (owner only, per customer): a bill that would take the dues above the limit is refused; the message says how much and why.
* **Customer dues by age** report (Reports › Money): 0–30, 31–60, 61–90, over 90 days, bills and old-khata entries (money received against the old khata is taken off the oldest entries first). Old-khata balances are left out when one branch is picked, because the ledger has no branch.
* **Customers › Owes money filter, Outstanding figure and the delete guard** now include old-khata balances.
* **Old khata and udhar** (`/Owner/Khata`, owner only): bring pages of the paper book in by
  1. **photo** – read locally with the free Tesseract engine (English, Marathi, Hindi; nothing leaves the server);
  2. **Excel** – columns Name, Mobile, Amount, Date, Type (sample downloadable);
  3. **typing** – an empty page.
  Every route ends on the same **review screen**: the page picture beside editable lines (name, mobile, date, amount, due or payment, customer), a confidence badge per line and suggested customers (by mobile, then by similar name). Lines are posted only when ticked and the owner presses *Post ticked lines*. If any ticked line is wrong, **nothing** is posted and the lines are named. A posted page can be **undone**: opposite entries are added, history stays.

## Free OCR set-up
Tesseract needs language files, which are not shipped (downloading was left to you):
`eng.traineddata`, `mar.traineddata`, `hin.traineddata` from the `tessdata_fast` set of the Tesseract project. Put them in `tessdata` next to the app, or set `Ocr:TessDataPath`. Without them the screen says so and Excel and typing still work.

## Database changes (migration `KhataLedger`)
* New table `LedgerEntries` (tenant, customer, date, kind, debit, credit, mode, reference, note, khata row, reverses-entry; check constraint on amounts).
* New tables `KhataPages` and `KhataRows` (page, uploaded file, engine, raw text, rows with confidence and the ledger entry each posted).
* New column `Customers.CreditLimit` (nullable).
* `Database/schema.sql` regenerated. Existing data is untouched.

## Limits (honest)
* Handwriting accuracy was **not measured on real pages**. Tesseract is much weaker on handwriting than on print; the review screen exists because of that. Neat, ruled, printed or block-letter pages read best.
* The OCR engine could not be exercised for real in tests (no language files downloaded); the tests use a fake reader for the flow and test the image clean-up and the line parser directly.
* PDFs are not read by OCR (photos only). Wallet or advance balances are not built: a payment above the dues is refused.
* Ledger rows have no branch, so branch reports exclude the old khata.
