// The complete user manual: every menu, every screen and the flow of each module.
// Screen texts written earlier are reused from guide-content.js; this file adds the module overviews,
// flows, field explanations and the screens added since. Built by build-guide.js.
const base = require('./guide-content.js');

const S = (key, path, who, purpose, steps, tips = [], details = [], title) => ({ key, path, who, purpose, steps, tips, details, title });
const all = base.parts.flatMap(p => p.groups ? p.groups.flatMap(g => g.screens) : p.screens);
// An earlier screen, with anything out of date replaced and field explanations added.
const old = (key, extra = {}) => {
  const s = all.find(x => x.key === key);
  if (!s) throw new Error('No earlier text for ' + key);
  return { details: [], ...s, ...extra };
};
// An earlier screen with extra field explanations and tips added.
const more = (key, details = [], tips = [], extra = {}) => { const s0 = old(key); return { ...s0, ...extra, details: [...s0.details, ...details], tips: [...s0.tips, ...tips] }; };
// A group is one menu (or a few menus that work together): what it is for, how a job flows, then its screens.
const G = (name, menu, about, flow, screens) => ({ name, menu, about, flow, screens });

module.exports.parts = [
{
  id: 'start', title: 'Part 1. Getting started', intro: 'Signing in and the things that are the same on every screen.',
  groups: [
    G('Signing in', 'Sign-in page',
      'Salon owners, staff and the platform team sign in at /Account/Login. Customers sign in on their salon\'s booking page or shop (Parts 4 and 5).',
      ['Open the application', 'Choose your tab', 'Email and password', 'Code, if two-step is on', 'Your home screen'],
      [
        old('Public_Account_Login_portal_Owner', {
          steps: ['Open the address of the application. The sign-in page appears.', 'Pick who you are with the three tabs: Salon owner, Staff or Platform admin.', 'Type your email and password. The eye button shows the password so you can check it; a warning appears if Caps Lock is on.', 'Press Sign in. The button shows a spinner while you wait.', 'If two-step sign-in is on, type the 6-digit code from your authenticator app (or a recovery code).'],
          details: [['Email', 'The address your account was created with.'], ['Password', 'At least 10 characters with upper and lower case, a digit and a symbol (relaxed only in a development setup).'], ['Forgot password?', 'Starts a reset by email.'], ['Start a free trial', 'Registers a new salon.']]
        }),
        old('Public_Security_Forgot'),
        S('Public_Signup', '/Signup', 'A new salon owner', 'Register your own salon and start the free trial.', ['Press "New salon? Start a free trial" on the sign-in page.', 'Fill the salon name, web address, owner name, email, password and first branch.', 'Press the button to create the salon, then sign in on the Salon owner tab.'], ['The web address becomes part of your booking and shop links, so choose it carefully.'], [['Web address', 'Short name used in /book/{name} and /shop/{name}.'], ['First branch', 'Your main location; add more later under Branches.']], 'Register a new salon')
      ]),
    G('The screen around your work', 'Menu and top bar',
      'Every signed-in screen has the menu on the left, a top bar, and the work area. The menu shows only what your role and permissions allow.',
      [],
      [
        old('Owner_Dashboard', { title: 'The menu and top bar', purpose: 'The standard frame of every signed-in screen.',
          steps: ['The menu on the left lists the screens you may open, grouped under headings. Press a heading to open or close it.', 'On a computer, the panel button at the top left folds the menu to icons only; hover an icon to see its name.', 'The top bar shows the screen title, your salon name, the language links, the bell and your initials.', 'Press your initials for Your account, Help and Sign out.', 'On a phone the menu hides behind the menu button, and the main items sit in a bar at the bottom.'],
          details: [['English / मराठी / हिन्दी', 'Changes the language of the screens; remembered on this device.'], ['Bell', 'Notifications, with the number unread.'], ['Initials', 'Your account, sign-ins and devices, Help, Sign out.']],
          tips: ['Long tables get a search box and pages of 15 rows.', 'Buttons that delete or undo something ask "Are you sure?" first.'] }),
        S('Owner_profile_menu', 'Top bar, your initials', 'Everyone signed in', 'The account menu.', ['Press your initials at the top right.', 'Choose Your account, Help or Sign out.'], [], [], 'Account menu'),
        S('Owner_collapsed', 'Menu folded', 'Everyone on a computer', 'The menu folded to icons to give the work area more room.', ['Press the panel button at the top left.', 'Press it again to bring the names back. The choice is remembered.'], [], [], 'Folded menu'),
        old('Phone_Owner_Dashboard', { title: 'On a phone' })
      ])
  ]
},
{
  id: 'owner', title: 'Part 2. Salon owner and reception', intro: 'Every menu of the salon, in the order you use them. Staff see the same screens when the owner allows them.',
  groups: [
    G('First set-up', 'Set up your salon',
      'A short checklist that takes a new salon from empty to ready for its first bill.',
      ['Salon profile', 'Branch and hours', 'Services', 'Staff', 'Products', 'Branding', 'Ready'],
      [more('Owner_Setup', [['Progress bar', 'Shows how many of the nine steps are done. Each tick clears itself from your real data.'], ['Take your first booking', 'Ticks once any appointment exists.'], ['Make your first bill', 'Ticks once any bill exists.'], ['Connect WhatsApp or SMS', 'Ticks only when a channel is set up. Until then no reminder or offer is sent.']], ['Until the list is complete, the dashboard shows a banner with the next step.'])]),
    G('Dashboard', 'Dashboard',
      'The first screen after signing in: a welcome banner, today\'s figures and recent trends. All figures come from your own bills and bookings.',
      ['Sign in', 'Read today\'s figures', 'Change dates or branch', 'Open the screen that needs attention'],
      [old('Owner_Dashboard', { title: 'Dashboard', steps: ['Read the welcome banner: upcoming appointments and staff present, with shortcut buttons.', 'Choose From, To and Branch and press Show to change the period.', 'Read Sales, last 7 days, Collections by payment mode, Top services, Top staff and Branch comparison.', 'Check Birthdays this week and the subscription link.'], details: [['KPI cards', 'Money and counts for the chosen period.'], ['Charts', 'Drawn from saved bills only.']] })]),
    G('Appointments, waiting list and deposits', 'Appointments · Waiting list · Deposits and fees',
      'Bookings from the counter and from online, people waiting for a full slot, and money taken in advance or charged for not coming.',
      ['Book (desk or online)', 'Confirm', 'Check in', 'In progress', 'Completed', 'Bill'],
      [
        old('Appointments', { details: [['Confirmed', 'The visit is expected.'], ['CheckedIn', 'The customer has arrived.'], ['InProgress', 'The service has started.'], ['Completed', 'The work is done; bill it.'], ['Cancelled / NoShow', 'Frees the slot; a fee may apply.']] }),
        old('Appointments_new', { title: 'New appointment' }),
        old('Appointments_view_month', { title: 'Month view' }),
        S('Owner_Waitlist', '/Waitlist', 'Owner, reception', 'Customers who want a day or time that is full.', ['Add an entry: customer, service, optional stylist, date, from and to time, note; press Add to the list.', 'When a slot opens, the matching free times appear beside the entry and you are notified.', 'Press a free time to book it in one click. Press Remove to drop the entry.', 'Use "With recent history" to see booked, removed and expired entries.'], ['Customers can also join from the booking page when no time suits them (up to three waiting entries each).'], [['Free times that fit', 'Real openings inside the customer\'s window.'], ['Day passed', 'The date is over; the entry can no longer be booked.']], 'Waiting list'),
        S('Owner_NoShowFees', '/NoShowFees', 'Owner, reception', 'Deposits taken for bookings and fees charged for not coming.', ['To take a deposit: choose the booking, amount and how it was paid; press Take deposit.', 'When a booking is marked NoShow (or cancelled late, if switched on) the fee is charged automatically.', 'The fee is taken from the deposit first, then the wallet; the rest is added to what the customer owes.', 'The owner can press Waive with a reason; the money returns to the wallet.'], ['Set the fee amount in Settings, Online booking. 0 switches fees off.', 'Only one fee is charged per appointment.'], [], 'Deposits and no-show fees')
      ]),
    G('Billing and invoices', 'Billing · Invoices',
      'The counter: make a bill for services and products, take payment, keep a balance, print, and refund.',
      ['Choose customer', 'Add services and products', 'Staff, discount, offers', 'Take payment', 'Save: invoice made, stock reduced, commission recorded'],
      [
        old('Billing', { details: [['Qty / Discount', 'Per line.'], ['Staff', 'Who did the service; decides commission.'], ['Bill discount / Coupon', 'Reduces the whole bill.'], ['Loyalty points', 'Redeem at the value set in Offers.'], ['Payment lines', 'Cash, UPI, card, bank, gift card or wallet; several allowed.'], ['Hold bill', 'Park an unfinished bill.']] }),
        old('Billing_item_added', { title: 'Billing: a bill being made' }),
        old('Billing_History', { title: 'Invoices' }),
        S('Owner_Invoice', '/Billing/Invoice/{number}', 'Owner, billing staff', 'One bill, ready to print or share.', ['Open a bill from Invoices.', 'Switch between A4 and thermal print layouts, and press Print.', 'Collect a balance if money is still due.', 'To refund, choose the lines and how the money goes back.'], ['A refund keeps the original bill and makes a credit note.'], [], 'Invoice')
      ]),
    G('Gift cards and wallet', 'Gift cards',
      'Money paid in advance. A gift card has a code; a wallet belongs to one customer. It becomes revenue only when spent on a bill.',
      ['Sell a card', 'Print or share the code', 'Customer pays a bill with it', 'Balance goes down', 'Or move the balance to a wallet'],
      [
        S('Owner_GiftCards', '/GiftCards', 'Billing users', 'Sell cards, check a card and see what is still owed.', ['To sell: enter value, how it was paid, optional name, mobile, expiry and note; press Sell and show the card.', 'To check: type the code and press Check.', 'Filter the list by Active, Used up, Expired, Cancelled or All.'], ['The balance can never go below zero, and two counters cannot spend the same money twice.'], [['Gift card balance owed', 'Value sold but not yet spent.'], ['Customer wallets hold', 'Advance money across all customers.']], 'Gift cards'),
        S('Owner_GiftCard', '/GiftCards/Card/{id}', 'Billing users', 'One card with its code, balance and history.', ['Press Print to give it to the customer.', 'Cancel an unused card if it was sold by mistake.', 'To move the balance to a wallet, enter the customer number and press Move to wallet.'], [], [], 'A gift card')
      ]),
    G('Online shop orders', 'Shop orders',
      'Orders customers place in your online shop. They collect and pay at the branch.',
      ['Customer places order', 'You confirm', 'Mark ready for pickup', 'Bill and hand over', 'Invoice made, stock reduced'],
      [
        S('Owner_ShopOrders_new', '/ShopOrders', 'Billing users', 'A new order waiting to be handled.', ['A notification tells you about a new order.', 'Press Confirm, then pack the items and press Ready for pickup.', 'When the customer comes, choose how they paid and press Bill and hand over.', 'To cancel, type a reason (the customer sees it) and press Cancel.'], ['Choosing "Not paid yet" adds the amount to what the customer owes.', 'Stock is taken only at Bill and hand over; it is not reserved earlier.'], [['To handle', 'Placed, confirmed or ready.'], ['Handed over / Cancelled', 'Finished orders.']], 'Shop orders: handling'),
        S('Owner_ShopOrders', '/ShopOrders', 'Billing users', 'The list after orders have been handled.', ['Use the tabs To handle, Handed over, Cancelled and All.', 'Open the bill from a handed-over order.'], [], [], 'Shop orders: history')
      ]),
    G('Customers, consent forms and rebooking', 'Customers · Consent forms · Due to come back',
      'Customer records, their history and account, signed consent, and reminders to return.',
      ['Add or import customer', 'Visit and bill', 'History builds up', 'Ledger shows dues', 'Reminder when due again'],
      [
        old('Customers'),
        old('Customers_History_1'),
        S('Owner_Customers_Ledger_1', '/Customers/Ledger/{id}', 'Customer users', 'One customer\'s account: everything billed and received with a running balance.', ['Open a customer and press Ledger and khata.', 'Read the statement and press Print to share it.', 'To collect: enter the amount, how paid and a reference; press Receive payment.', 'The owner can set a credit limit.'], ['One payment settles the oldest dues first.', 'A bill that would go above the credit limit is refused with a clear message.'], [['Debit', 'The customer owes more.'], ['Credit', 'Money received or taken off.'], ['Wallet', 'Advance money the customer can spend on a bill.']], 'Customer ledger and udhar'),
        old('Customers_Duplicates'),
        S('Owner_Consents', '/Consents', 'Customer users; owner writes forms', 'Consent forms and who has signed them.', ['Owner: add a form with a title, the text the customer must read and yes/no questions (one per line).', 'Choose a customer and a form and press Create the link.', 'Filter the list by All, Waiting or Signed.'], ['The signed copy keeps the exact wording, even if you change the form later.'], [], 'Consent forms'),
        S('Owner_Consent_details', '/Consents/Details/{id}', 'Customer users', 'One form sent to one customer.', ['Copy the link and send it by WhatsApp or SMS yourself, or press Open to sign on this device.', 'Add before and after photos (up to 10).', 'Cancel the form to stop the link working.'], ['The link works for 14 days.'], [], 'A consent form'),
        S('Customer_consent', '/consent/{link}', 'Customer', 'What the customer sees to read and sign.', ['Read the text.', 'Answer each question Yes or No.', 'Type your full name, tick that you agree and sign; or press decline.'], [], [], 'Signing a consent form'),
        S('Owner_Rebook', '/Rebook', 'Customer users', 'Customers whose usual gap between visits has passed and who have nothing booked.', ['Read the list: service, last visit and how often they usually come.', 'Press Send message (needs WhatsApp or SMS set up and marketing consent), or call them and press Called.', 'The owner can tick automatic messages once a day.'], ['Nobody is asked more than once in 30 days.', 'Set "come back after" days on a service to control the gap.'], [], 'Due to come back')
      ]),
    G('Old khata import', 'Old khata and udhar (from Customers or Settings)',
      'Bring dues from a paper book into customer ledgers. Nothing is posted until you check it.',
      ['Photo, Excel or typing', 'Review every line', 'Tick the correct ones', 'Post', 'Undo if needed'],
      [
        S('Owner_Owner_Khata', '/Owner/Khata', 'Owner', 'Three ways to bring a page in.', ['Photo: choose a clear, flat picture and press Read the page.', 'Excel: download the sample, fill Name, Mobile, Amount, Date, Type and press Load the sheet.', 'Typing: press Start typing for an empty page.'], ['Photo reading needs the free Tesseract language files (eng, mar, hin). Without them Excel and typing still work.', 'Handwriting reads much worse than print, so always check.'], [], 'Bring in the old book'),
        S('Owner_Khata_review', '/Owner/Khata/Review/{id}', 'Owner', 'Check the lines before they reach any account.', ['Compare each line with the picture and correct name, mobile, date and amount.', 'Choose Due or Payment and pick the customer (or leave empty to create one).', 'Tick the lines and post them. If any ticked line is wrong, nothing is posted and the lines are named.', 'A posted page can be undone; opposite entries are added.'], [], [['Green / amber / red', 'How sure the reading is.']], 'Review a khata page')
      ]),
    G('Services and prices', 'Services',
      'What you sell as work: price, time, tax, pictures, branch prices and materials used.',
      ['Create category', 'Add service', 'Branch price or availability', 'Materials used', 'Appears on billing, booking and shop'],
      [
        old('Owner_Services', { details: [['Minutes', 'Used to find free appointment times.'], ['GST %', 'Tax on the bill.'], ['Discount %', 'Shown as an offer to customers.'], ['Come back after', 'Days used by Due to come back.']] }),
        old('Owner_Catalogue'),
        S('Owner_Owner_Catalogue_Pricing_1', '/Owner/Catalogue/Pricing/{service}', 'Owner', 'A different price or availability for one service at each branch.', ['Open a service and choose branch prices.', 'Leave price empty for the standard price, choose Offered here Yes or No, and press Save for that branch.'], [], [], 'Branch prices'),
        S('Owner_Owner_Stock_Materials_1', '/Owner/Stock/Materials/{service}', 'Owner', 'Products used each time a service is billed.', ['Choose a product and the amount used each time; press Add or change.', 'Press Remove to take one away.'], ['Stock and material cost are updated automatically when the service is billed.'], [], 'Materials used by a service')
      ]),
    G('Inventory and purchasing', 'Inventory',
      'Products, stock by branch, suppliers, purchase orders, counting and labels.',
      ['Add product', 'Order from supplier', 'Receive stock', 'Sell or use', 'Count and correct'],
      [old('Owner_Products'), old('Owner_Suppliers'), old('Owner_Purchases'), old('Owner_Stock'), old('Owner_Stock_Count'), old('Owner_Catalogue_Labels', { title: 'Barcode labels' })]),
    G('Staff, attendance, leave and payroll', 'Staff · Attendance',
      'Your team, their permissions, hours, leave, commission and salary.',
      ['Add staff and permissions', 'Set shifts', 'Daily attendance', 'Approve leave', 'Generate payslips', 'Approve and pay'],
      [old('Owner_Staff'), old('Owner_Team'), old('Owner_Team_Profile_1'), old('Owner_Attendance'), old('Owner_Attendance_Month'), old('Owner_Attendance_Shifts'), old('Owner_Leave'), old('Owner_Payroll'),
       S('Owner_Payroll_drafts', '/Owner/Payroll', 'Owner', 'Draft payslips after Generate.', ['Check each draft; add a bonus or deduction and press Save.', 'Press Approve (it cannot be changed afterwards).', 'Choose how it was paid and press Paid.'], [], [], 'Draft payslips')]),
    G('Offers', 'Offers',
      'Memberships, packages, coupons and loyalty points.',
      ['Create plan or coupon', 'Sell or share it', 'Apply at billing', 'Track use in reports'],
      [old('Owner_Offers')]),
    G('Expenses and cash', 'Expenses', 'Daily expenses and the cash register.', ['Open register', 'Add expenses and cash movements', 'Count cash', 'Close register'], [old('Owner_Accounts')]),
    G('Reports, suggestions and accounting export', 'Reports · Smart suggestions · Accounting export',
      'Read the business: 42 reports with charts, rule-based suggestions, and files for your accountant.',
      ['Pick report', 'Choose dates and branch', 'Read cards, chart and table', 'Export or print'],
      [
        old('Owner_Reports', { steps: ['Choose the Report, From, To and Branch, or press a preset (Today, This week, This month, Last month, This year), then press Show.', 'Read the cards at the top: totals and, when the previous period of the same length has data, the change in percent.', 'In the chart pick the figure and the type: line, area, bar or doughnut.', 'Search or sort the table, then use Excel, PDF or Print.'], tips: ['Charts use only the rows of the report. Nothing is estimated.'] }),
        S('Owner_Owner_Reports_key_sales-day', '/Owner/Reports?key=sales-day', 'Report users', 'Daily sales with chart.', ['Choose dates and press Show.', 'Switch the chart type to compare days.'], [], [], 'Report: daily sales'),
        S('Owner_Owner_Reports_key_payments', '/Owner/Reports?key=payments', 'Report users', 'Money by payment mode.', ['Choose dates and press Show.', 'Use the doughnut chart to see the share of each mode.'], [], [], 'Report: payment modes'),
        S('Owner_Owner_Reports_key_gst', '/Owner/Reports?key=gst', 'Report users', 'GST summary for filing.', ['Choose the month and press Show.', 'Export to Excel for your accountant.'], [], [], 'Report: GST summary'),
        S('Owner_Owner_Reports_key_branchcompare', '/Owner/Reports?key=branchcompare', 'Report users', 'Branches side by side: sales, bills, average bill, bookings, no-shows and rating.', ['Choose dates and press Show.'], [], [], 'Report: branch comparison'),
        S('Owner_Owner_Insights', '/Owner/Insights', 'Report users', 'Suggestions from your own data: quiet hours, falling services, lost regulars, no-shows and ratings.', ['Read each suggestion and the figures behind it.', 'Press Open to go to the screen where you can act.'], ['These are fixed rules, not an AI model.'], [], 'Smart suggestions'),
        S('Owner_Owner_Accounting', '/Owner/Accounting', 'Report users', 'Download bills and credit notes for accounting software.', ['Choose From, To and Format (Xero, QuickBooks or day book).', 'Press Download CSV and import it in your software.'], ['This is a file export, not a live connection. Try a small date range first.'], [], 'Accounting export')
      ]),
    G('Walk-in queue', 'Walk-in queue',
      'A digital token line for people who walk in. Customers can join from their own phone by scanning a QR code, follow their place, and leave the line. A screen in the waiting room shows who is being served.',
      ['Print the QR poster', 'Customer scans and joins', 'Staff call the next person', 'Serve', 'Mark done'],
      [
        S('Owner_Queue', '/Queue', 'Owner and staff who manage appointments', 'Add walk-ins, call the next person and see who is waiting.', ['Choose the branch (if you have more than one).', 'To add someone yourself, type the name, optionally a mobile number and a service, tick Priority if needed and press Give a token.', 'Press Call next to move the first person in line to Being served. Choose a stylist first if you want to record who serves them.', 'Press Done when finished, or Back to queue to return the person to the line.', 'Use No-show or Cancel for people who left.'], ['Priority people are called before others. Remove priority from the same row.', 'The waiting time is an estimate: the service time of everyone ahead, shared across the staff present. It is a guide, not a promise.', 'One mobile number cannot be in the line twice. A branch holds up to 200 open tokens.'], [['Joined online', 'The person took the token themselves from the QR code or link.'], ['Waited', 'Minutes between taking the token and being called.']], 'Walk-in queue'),
        S('Owner_Queue_Poster', '/Queue/Poster', 'Owner and staff', 'A printable sheet with a QR code for the shop wall.', ['Press Print QR poster on the queue screen.', 'Press Print. Use Show the booking poster for a poster that opens online booking instead.'], ['The code only contains the link shown under it. Nothing else.'], [], 'QR poster'),
        S('Public_queue_glow-studio_join', '/queue/{salon}/join', 'Customer', 'Take a token from your own phone.', ['Scan the QR code or open the link.', 'Type your name and mobile number, optionally choose a service, and press Get my token.', 'Your ticket page shows your place and estimated wait and refreshes by itself. Press Leave the queue if you cannot wait.'], ['Your number is used only so the salon can reach you. It is never shown on the waiting-room screen.'], [], 'Customer joins the queue'),
        S('Public_queue_glow-studio_board', '/queue/{salon}/board', 'Anyone in the waiting room', 'The full-screen board for a TV or tablet.', ['Open the link from the queue screen on the waiting-room device and leave it open.'], ['It refreshes every 5 seconds and shows token numbers and first names only.'], [], 'Waiting-room screen')
      ]),
    G('Permissions and branches', 'Permissions',
      'One screen to decide what each staff member can open and do, and which branches they can work in.',
      ['Choose a person', 'Tick what they may do', 'Tick branches', 'Save', 'They sign in again'],
      [S('Owner_Permissions', '/Owner/Permissions', 'Owner only', 'See and change what each staff member may do.', ['Choose a person on the left.', 'Tick the permissions. Actions such as giving discounts, refunds and downloading report files sit under their module and bring the module with them.', 'If the salon has several branches, tick two or more under Branches this person can switch between, to let them move between branches. They still work in one at a time.', 'Press Save permissions. The person is signed out so the change applies at once.'], ['See staff salaries lets a person read the payroll page. Creating, approving and paying salaries always stays with the owner.', 'Download report files controls the Excel and PDF buttons on reports. Reading reports on screen is separate.', 'The list at the bottom shows who changed what and when.', 'A person with several branches sees a branch selector at the top of every screen.'], [['Give discounts', 'Type a manual discount on a bill. Coupons and points need no permission.'], ['Refund invoices', 'Reverse a whole invoice and return the money.'], ['Download report files', 'Excel and PDF downloads of reports.'], ['See staff salaries', 'Read-only payroll page.']], 'Permissions')]),
    G('Assistant', 'Assistant',
      'Ask questions about your own salon in plain language. The assistant answers from your data and only for what your role may see. It reads and explains; it cannot change anything.',
      ['Tap a suggestion or type a question', 'Read the answer', 'Open the link under it', 'Give a thumbs up or down'],
      [S('Owner_Assistant', '/Assistant', 'Everyone signed in', 'A chat with answers taken from your own data.', ['Tap a suggested question or type your own and press Ask.', 'Read the answer. The small note below it says whether it was written by AI or is an automated answer from the app\'s own data.', 'Press a link under the answer to open the right screen, for example the sales report or the stock list.', 'Use the thumbs to say if it helped. Press Clear conversation to delete the chat.'], ['If no AI service is connected, you still get the facts, labelled as automated. Nothing is invented.', 'There is a daily limit per person and per salon.', 'Customers see a chat button on the booking pages with questions about prices, stylists, hairstyles and their own bookings. It never books for them: it links to the booking page where they confirm.'], [['AI-written from your data', 'A language model worded the answer using only facts the app gave it.'], ['Automated answer', 'The app answered directly from your data, without AI.']], 'Assistant')]),
    G('Marketing and reviews', 'Marketing · Reviews',
      'Messages to customers who agreed, and the ratings they send back.',
      ['Visit finished', 'Rating link', 'Customer rates', 'Happy: Google invite / Unhappy: alert', 'You reply'],
      [more('Owner_Marketing', [['Best customers', '5 or more bills, or ₹10,000 or more spent, in the last 12 months.'], ['New customers', 'First ever bill in the last 30 days.'], ['Came only once', 'Exactly one bill, more than 30 days ago.'], ['Slipping away', 'Last bill 60 to 90 days ago.'], ['Lapsed', 'Last bill more than 90 days ago.'], ['Win-back messages', 'Optional. One "we miss you" message per lapse to customers who opted in, after the number of days you set (30 to 365). Needs WhatsApp or SMS to be set up. At most 50 a day.']], ['The group names in the To list show how many customers are in each group today.']),
       S('Owner_Owner_Reviews', '/Owner/Reviews', 'Owner', 'Ratings, replies and rating links.', ['Filter by number of stars.', 'Type a reply under a rating and press Reply.', 'Press Make links for last week\'s visits, or switch on automatic links and add your Google review link.'], ['4 or 5 stars invite the customer to Google; 1 or 2 alert you.', 'Replies are shown on this page only, not to customers.'], [], 'Reviews')]),
    G('Online store', 'Online store',
      'Controls what customers see in your shop at /shop/{salon}: products per branch, pictures, hairstyles, featured services, branch locations and banners.',
      ['Open the shop', 'Switch products on per branch', 'Add pictures', 'Set branch location', 'Customers order', 'Handle in Shop orders'],
      [
        S('Owner_Owner_Storefront_tab_settings', '/Owner/Storefront?tab=settings', 'Owner', 'Open or close the shop.', ['Tick Open the shop to customers and press Save.', 'Share the shop address shown at the top.'], ['Your plan needs Online Booking and Inventory.', 'Payment is at the branch; online payment is not connected for shop orders.'], [], 'Open the shop'),
        S('Owner_Owner_Storefront_tab_products', '/Owner/Storefront?tab=products', 'Owner', 'Choose what is sold online and where.', ['Open a product.', 'Write a description, tick Show on the customer shop (and Featured), tick the branches, press Save product.', 'Add pictures by dropping them on the box. Up to 8; the first is the main one.'], ['A product is shown only if it is active, switched on and ticked for the branch.'], [['Description', 'Shown on the product page.'], ['Sold at these branches', 'Customers of other branches do not see it.']], 'Online products'),
        S('Owner_Owner_Storefront_tab_services', '/Owner/Storefront?tab=services', 'Owner', 'Pictures and featured services.', ['Open a service, tick Featured, Save, and add its picture (4:3).', 'Drag the picture and use Zoom to choose what stays in view.'], [], [], 'Services on the shop'),
        S('Owner_Owner_Storefront_tab_styles', '/Owner/Storefront?tab=styles', 'Owner', 'Hairstyle gallery.', ['Add a style: name, for whom, linked service, order, description; mark Popular or Trending.', 'Add 4:5 pictures. Delete style removes it and its pictures.'], ['A linked style lets customers book it in one tap.'], [], 'Hairstyles'),
        S('Owner_Owner_Storefront_tab_branches', '/Owner/Storefront?tab=branches', 'Owner', 'Location for "nearest branch".', ['Enter latitude and longitude from a map app, plus city and area; press Save.', 'Add a 16:9 branch picture.'], ['Without coordinates a branch is listed but has no distance.'], [], 'Branch location and picture'),
        S('Owner_Owner_Storefront_tab_banners', '/Owner/Storefront?tab=banners', 'Owner', 'Pictures at the top of the shop home page.', ['Drop up to 6 wide pictures (21:9).', 'Use Crop to set what stays in view, or delete a banner.'], [], [], 'Home banners')
      ]),
    G('Salon settings and plan', 'Branches · Theme · Settings · Subscription',
      'How your salon looks and behaves, who changed what, and your plan with SalonMitra.',
      ['Branches', 'Theme', 'Settings', 'Activity log', 'Subscription'],
      [old('Owner_Branches'), old('Owner_Theme', { purpose: 'Colours, logo and fonts.', tips: ['The default look is Lavender Premium; your saved theme is kept.', 'The theme applies to your screens, bills and booking page.'] }),
       old('Owner_Settings', { details: [['Salon profile', 'Name, contacts, GSTIN, booking text, invoice footer, policies.'], ['Online booking', 'On/off, days ahead, cancellation notice, advance, no-show fee, city, Discover listing.'], ['Region and language', 'Language, currency, time zone, date and time formats.'], ['Invoices and payments', 'Prefix, financial year, print layout.'], ['Loyalty, leave and overtime', 'Point value, minimum points, yearly leave, overtime rate.']] }),
       old('Owner_Settings_Audit'), old('Owner_Subscription')]),
    G('Your account and help', 'Notifications · Your account · Support · Help',
      'Personal settings and how to get help.', [],
      [old('Notifications'), old('Account_Preferences'), old('Account_Sessions'), old('Account_Password'), old('Security_TwoFactor'), old('Support'), old('Support_Help')])
  ]
},
{
  id: 'staff', title: 'Part 3. Staff member', intro: 'Staff see My day, attendance, salary and profile, plus the menus the owner allowed (described in Part 2).',
  groups: [G('My work', 'My day · My attendance · My salary · My profile', 'A staff member\'s own screens.', ['Sign in on Staff tab', 'See appointments', 'Check in and start', 'Ask for leave', 'See payslip'], base.parts.find(p => p.id === 'staff').screens.map(s => ({ details: [], ...s })))]
},
{
  id: 'customer', title: 'Part 4. Customer: online booking', intro: 'What a customer sees at /book/{salon}, and the public salon directory.',
  groups: [
    G('Booking a visit', 'Booking page', 'Choose services, a day and a time, sign in and confirm.', ['Choose branch and services', 'Pick date', 'Show free times', 'Sign in or register', 'Choose a time', 'Confirm'],
      base.parts.find(p => p.id === 'customer').screens.map(s => ({ details: [], ...s })).concat([
        S('Public_book_earliest', '/book/{salon}', 'Customer', 'Find the soonest free time, or book the same visit again.', ['After ticking services, press Find the earliest free time. The page jumps to the first day that has a free time.', 'In My bookings, press Book again next to a finished visit to repeat the same services and stylist on the earliest free day.', 'Choose a time and confirm as usual.'], ['The chat button at the bottom right answers questions about prices, stylists and your own bookings. It links to the booking page; you always confirm yourself.'], [], 'Earliest time and Book again')
      ])),
    G('Finding a salon', 'Discover', 'A public list of salons that chose to appear.', ['Open /discover', 'Search by name or city', 'View and book'],
      [S('Public_discover', '/discover', 'Anyone', 'Find a salon and go to its booking page.', ['Type a salon name or choose a city and press Search.', 'Press View and book.'], ['A salon appears only when its owner turns on the listing and online booking.'], [], 'Discover salons')])
  ]
},
{
  id: 'shop', title: 'Part 5. Customer: online shop', intro: 'What a customer sees at /shop/{salon}. It uses the same account as online booking.',
  groups: [
    G('Choosing a branch', 'First visit', 'Each branch sells its own range. With one branch it is chosen automatically.', ['Open the shop', 'Use my location, or search city / area', 'Select branch', 'Change any time from the header'],
      [S('Shop_branch_picker', '/shop/{salon}', 'Customer', 'Pick the branch to shop from.', ['Press Use my location to sort nearest first (your position is not saved), or type a city, area or branch.', 'Press Select branch.', 'Change later with the branch button at the top; the cart is checked again and anything not sold there is removed with a message.'], [], [], 'Choose your branch')]),
    G('Browsing', 'Home · Hairstyles · Services · Shop', 'Look around without signing in.', ['Home', 'Styles or services', 'Products', 'Product details'],
      [
        S('Shop_home', '/shop/{salon}', 'Customer', 'Banners, categories, popular and trending styles, featured services, products, offers, branches and reviews.', ['Scroll through the sections.', 'Press See all to open a full list, or Book this look on a style.'], [], [], 'Shop home'),
        S('Shop_styles', '/shop/{salon}/styles', 'Customer', 'The hairstyle gallery.', ['Filter All, Women or Men.', 'Press Book this look to book the linked service.'], [], [], 'Hairstyles'),
        S('Shop_services', '/shop/{salon}/services', 'Customer', 'Services with the chosen branch\'s prices.', ['Pick a category.', 'Press a service to book it.'], [], [], 'Services'),
        S('Shop_products', '/shop/{salon}/products', 'Customer', 'Products sold at your branch.', ['Search, choose a category, price range, In stock only and a sort order; press Apply.', 'Press Add to cart or Details.'], [], [['Stock words', 'In stock, Only N left, Out of stock.']], 'Products'),
        S('Shop_product', '/shop/{salon}/product/{id}', 'Customer', 'One product with its pictures.', ['Press a small picture to view it; press the big one to see it full screen.', 'Set the quantity and press Add to cart, or Buy now to go straight to checkout.'], [], [], 'Product details')
      ]),
    G('Buying and after', 'Cart · Checkout · Orders · Profile', 'From cart to collection.', ['Cart', 'Sign in or create account', 'Checkout', 'Order placed', 'Salon confirms', 'Collect and pay'],
      [
        S('Shop_cart', '/shop/{salon}/cart', 'Customer', 'Review what you are buying.', ['Change quantities or press Remove.', 'Check subtotal, GST and total, then press Checkout.'], ['Prices and stock are checked again by the salon\'s system; you cannot change them.'], [], 'Cart'),
        S('Shop_login', '/shop/{salon}/login', 'Customer', 'Sign in.', ['Type your mobile number and password and press Sign in. Show reveals the password.', 'Forgotten it? Use the booking sign-in page to get a code.'], [], [], 'Sign in'),
        S('Shop_register', '/shop/{salon}/login', 'Customer', 'Create an account.', ['Press Create account, enter name, mobile and a password of 8 or more characters.', 'Tick offers only if you want messages, then press Create my account.'], [], [], 'Create an account'),
        S('Shop_checkout', '/shop/{salon}/checkout', 'Customer', 'Confirm pickup and payment.', ['Check the branch and your details, add a note if you wish.', 'Payment is at the branch when you collect.', 'Press Place order.'], ['Online card or UPI payment is not connected, so nothing is charged online.'], [], 'Checkout'),
        S('Shop_order', '/shop/{salon}/order/{id}', 'Customer', 'Your order and its progress.', ['Note the order number.', 'Follow Placed, Confirmed, Ready, Completed.', 'You can cancel while it is Placed or Confirmed.'], [], [], 'Order confirmation'),
        S('Shop_orders', '/shop/{salon}/orders', 'Customer', 'All your orders.', ['Press an order to open it.'], [], [], 'My orders'),
        S('Shop_account', '/shop/{salon}/account', 'Customer', 'Your profile.', ['Upload a picture, change name, email and offer choice; press Save.', 'Open My orders or My bookings, or Sign out.'], ['To change your mobile number, ask the salon.'], [], 'My profile')
      ])
  ]
},
{
  id: 'admin', title: 'Part 6. Platform admin', intro: base.parts.find(p => p.id === 'admin').intro,
  groups: [G('Running the platform', 'Dashboard · Salons · Plans · Payments · Reports · Integrations · Support · Platform · System · Revenue', 'Manage salons, plans, payments, settings and health.', ['Create plan', 'Register salon', 'Collect subscription', 'Watch reports', 'Support and back up'], base.parts.find(p => p.id === 'admin').screens.map(s => ({ details: [], ...s })))]
}
];

module.exports.reports = [
  ['Sales', 'Daily sales; Monthly sales; Yearly sales; Service sales; Product sales; Customer sales; Staff sales and commission; Branch sales'],
  ['Money', 'Payment modes; GST summary; Discounts; Refunds; Outstanding payments; Customer dues by age; Gift cards and wallets; Branch comparison; Expenses; Cash register; Profit and loss'],
  ['Customers', 'Appointments; New customers; Returning customers; Memberships; Membership redemptions; Loyalty points; Loyalty history; Referrals; Customer ratings'],
  ['Staff', 'Attendance; Staff performance; Salary; Leave'],
  ['Stock', 'Inventory valuation; Low stock; Expired and expiring stock; Stock movement; Material consumption; Consumption by staff; Service material cost; Supplier ledger; Purchases; Suppliers']
];
module.exports.firstDay = [...base.firstDay,
  ['Open the online shop', 'Online store, Open the shop', 'The shop address works.'],
  ['Put one product online', 'Online store, Products', 'It shows in the shop for the ticked branch.'],
  ['Place a test order as a customer', '/shop/{salon} in a private window', 'An order number appears.'],
  ['Hand the order over', 'Shop orders, Bill and hand over', 'An invoice is made and stock goes down.']];
module.exports.glossary = [...base.glossary,
  ['Udhar / khata', 'Money a customer owes, and the book it was written in.'], ['Ledger', 'A customer\'s running account.'], ['Wallet', 'Advance money a customer can spend.'],
  ['Gift card', 'A code with a money value.'], ['Waiting list', 'Customers wanting a full slot.'], ['Online store / shop', 'The customer website where products are ordered for pickup.']];
