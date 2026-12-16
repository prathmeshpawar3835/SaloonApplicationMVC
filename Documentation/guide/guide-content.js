// Source text of the SalonMitra user guide. Run build-guide.js to turn it into the PDF.
// S(imageKey, path, who, purpose, steps, tips): one screen. The "On this screen" box is read from the
// real page (capture.json), so button and field names always match what the person sees.
const S = (key, path, who, purpose, steps, tips = []) => ({ key, path, who, purpose, steps, tips });

module.exports.parts = [
{
  id: 'basics', title: 'Part 1. Getting around', intro: 'Everything that is the same on every screen. Read this part once; the later parts assume it.',
  screens: [
    S('Public_Account_Login_portal_Owner', '/Account/Login', 'Everyone except customers', 'The sign-in page for salon owners, staff and the platform team.',
      ['Open the address of the application. The sign-in page appears.',
       'Pick who you are with the three tabs: Salon owner, Staff or Platform admin. Each tab has its own accounts.',
       'Type your email and password and press Sign in.',
       'If two-step sign-in is on for your account, type the 6-digit code from your authenticator app (or a recovery code) on the next page.',
       'Forgotten your password? Use the Forgot password link under the form, type your email and follow the message. If no email arrives, ask your owner (staff) or the platform admin (owner) to set a temporary password.'],
      ['Too many wrong attempts lock the account for a short time. Wait and try again, or ask for a reset.',
       'Customers do not use this page. They sign in on their salon\'s booking page (see Part 2).']),
    S('Public_Security_Forgot', '/Security/Forgot', 'Everyone except customers', 'Asks for your email so a password-reset link can be sent.',
      ['Press Forgot password on the sign-in page.', 'Type the email you sign in with and send the request.', 'Open the email, follow the link and choose a new password of at least 10 characters.'],
      ['While email is in test mode no real email leaves the system; the platform admin must turn on real email first.']),
    S('Owner_Dashboard', '/Owner/Dashboard', 'Salon owner', 'This screenshot shows the standard frame of every signed-in screen: the menu on the left, the title and tools on top, the work area in the middle.',
      ['The menu on the left lists the screens you are allowed to open. On a phone it hides behind the menu button at the top left.',
       'The top bar shows the screen title, the language links (English, मराठी, हिन्दी), the bell for notifications, your name and the sign-out button.',
       'Press a language link to change the language of every screen. The choice is remembered on this device.',
       'The bell shows new notifications (low stock, payments, leave requests). Press it, then Mark all as read when you are done.',
       'Press your name to open your account pages: change password, two-step sign-in, sign-ins and devices.'],
      ['Tables have a search box above them; type to filter the rows at once. Click a column heading to sort.',
       'Buttons that delete or undo something always ask "Are you sure?" first.']),
    S('Phone_Owner_Dashboard', '/Owner/Dashboard (phone)', 'Everyone', 'The same screens on a phone. The menu folds away and tables scroll sideways inside their own box.',
      ['Open the application in the phone browser and sign in as usual.', 'Press the menu button at the top left to open or close the menu.', 'Turn the phone sideways for wide tables such as reports.', 'Add the page to the home screen from the browser menu to open it like an app.'],
      ['The layout was checked at phone width for every screen, in all three languages.']),
    S('Phone_Billing', '/Billing (phone)', 'Owner, staff with billing permission', 'The billing counter on a phone: services and products on top, the bill below.', ['Tap a service or product to add it.', 'Scroll down to the bill, check the lines and pay.'], []),
    S('Phone_Appointments', '/Appointments (phone)', 'Owner, reception', 'The day\'s appointments as cards on a phone.', ['Use the arrows to move between days.', 'Tap an appointment to move it, change its status or bill it.'], [])
  ]
},
{
  id: 'customer', title: 'Part 2. Customer: booking online', intro: 'What a salon\'s customer sees. Customers never see the management screens. Each salon has its own address, for example /book/glow-studio.',
  screens: [
    S('Customer_book_glow-studio', '/book/{salon}', 'Customer', 'The salon\'s booking page: branch, services, date and optionally a stylist.',
      ['Open the salon\'s booking link (the owner shares it from Settings).', 'If the salon has more than one branch, choose the Branch.', 'Tick one or more Services. Time and price are shown next to each.', 'Pick the Date. Optionally choose a particular Staff member, or leave it on "anyone".', 'Press Show free times.'],
      ['Times outside opening hours, in the past, already taken, or when the stylist is on leave are not shown.']),
    S('Customer_book_times', '/book/{salon}', 'Customer', 'The free times for the chosen day appear below the form.',
      ['Look at the row "Free times on ..." under the form.', 'If you are not signed in, press Sign in to book. If you are, tap the time you want.'], ['No time suits you? Change the date or the stylist and press Show free times again.']),
    S('Customer_register', '/book/{salon}/login', 'Customer', 'Sign in on the left; create an account on the right.',
      ['Existing customer: type your mobile number and password and press Sign in.', 'New customer: type your name, mobile number and a password of 8 or more characters. If a friend referred you, type their code. Tick Send me offers only if you agree to messages.', 'Press Create account. You return to the booking page, signed in.'],
      ['Already visited the salon but have no password? Ask the salon to set your online password, then sign in.']),
    S('Customer_pick_time', '/book/{salon}', 'Customer', 'Signed in, the free times are now selectable.', ['Tap one of the free times.', 'The chosen time is highlighted.'], []),
    S('Customer_confirm', '/book/{salon}', 'Customer', 'Confirm the booking.', ['Check the services, the day and the time.', 'Press Confirm booking.', 'If the salon asks for an advance, the payment page opens; the salon\'s test mode shows a clearly labelled dummy checkout.'],
      ['The salon can set how many future bookings one customer may hold.']),
    S('Customer_mine', '/book/{salon}/mine', 'Customer', 'My bookings: upcoming and past visits, bills, ratings.',
      ['Open My bookings from the top of the booking page.', 'Press Move to choose another time, or Cancel to cancel. Changes need the notice period the salon has set; inside it, call the salon.', 'After a visit, open the bill and give a rating.'],
      ['Loyalty points, membership balance and anything you owe are shown here too.']),
    S('Customer_book_glow-studio_login', '/book/{salon}/login', 'Customer', 'The sign-in and register page itself, with no booking in progress.', ['Use it to check My bookings later without making a booking.'], []),
    S('Customer_book_glow-studio_help', '/book/{salon}/help', 'Customer', 'The customer help centre, linked from the footer of every booking page.', ['Press Help in the footer.', 'The Customer tab opens first; type in the search box to find a question.'], []),
    S('Customer_book_glow-studio_terms', '/book/{salon}/terms', 'Customer', 'The salon\'s terms and cancellation policy.', ['Press Terms and cancellation policy in the footer.'], []),
    S('Customer_book_glow-studio_privacy', '/book/{salon}/privacy', 'Customer', 'The salon\'s privacy policy.', ['Press Privacy policy in the footer.'], [])
  ],
  check: [['Why does a time I want not show?', 'It is outside opening hours, already taken, in the past or the stylist is on leave or off that day.'], ['How do I change a booking?', 'My bookings, then Move or Cancel, inside the notice period set by the salon.'], ['I visited the salon before but cannot sign in. What now?', 'Ask the salon to set your online password.']]
},
{
  id: 'staff', title: 'Part 3. Staff member', intro: 'Staff see "My day", their attendance, salary and profile, plus any screens the owner has allowed (such as Appointments or Billing).',
  screens: [
    S('Staff_Employee_Dashboard', '/Employee/Dashboard', 'Staff', 'My day: today\'s appointments and leave requests.',
      ['Sign in on the Staff tab.', 'Under My appointments, press Check in when the customer arrives and Start when you begin the service.', 'To ask for leave, fill Type, From, To and Reason under Leave and press Apply.'], ['A pending request can be withdrawn. You are notified when the owner approves or rejects it.']),
    S('Staff_Employee_Dashboard_Attendance', '/Employee/Dashboard/Attendance', 'Staff', 'My attendance for the month.', ['Open My attendance from the menu.', 'Read the table: date, in, out, break, late and status.', 'Press ‹ or › at the top to move between months.'], ['Late marks are counted against your shift, set by the owner.']),
    S('Staff_Employee_Dashboard_Pay', '/Employee/Dashboard/Pay', 'Staff', 'My salary: payslips and my performance.', ['Open My salary from the menu.', 'Under My payslips, open or download a payslip once the owner has approved it.', 'Under My performance see services done, revenue and commission for each month.'], []),
    S('Staff_Employee_Dashboard_Profile', '/Employee/Dashboard/Profile', 'Staff', 'My profile and account safety.', ['Open My profile.', 'Press Change password. Do this first, because the owner gave you a temporary password.', 'Press Two-step sign-in to protect the account further.'], []),
    S('Staff_Support_Help', '/Support/Help', 'Staff', 'Help for staff, in your language.', ['Press Help in the menu.', 'The Staff member tab opens first. Type a word in the search box to filter.'], [])
  ],
  check: [['Where do I ask for leave?', 'My day, Leave section: type, dates, reason, Apply.'], ['When can I see my payslip?', 'After the owner approves the month\'s payroll.'], ['What should I do first after the owner gives me a password?', 'Change it from My profile.']]
},
{
  id: 'owner', title: 'Part 4. Salon owner', intro: 'The owner can open every screen of the salon. Staff see only the screens the owner allows. Screens are grouped the way the menu is.',
  groups: [
  { name: 'Start and daily work', screens: [
    S('Owner_Setup', '/Owner/Setup', 'Owner', 'Set up your salon: a checklist of the first steps.', ['Open Set up your salon.', 'Each step shows whether it is done. Press Open on the next one.', 'When all are done press Go to dashboard.'], ['The checklist counts profile, branch, services, team, products and branding.']),
    S('Owner_Dashboard', '/Owner/Dashboard', 'Owner', 'The dashboard: today\'s money and the last seven days at a glance. Nothing here is typed in; it is all calculated from your bills.',
      ['Choose From, To and Branch at the top and press Show to change the period.', 'Read Sales, last 7 days, Collections by payment mode, Top services, Top staff and Branch comparison.', 'See Birthdays this week and send a greeting from Marketing.', 'Press Plans and renewal to check your subscription.'], []),
    S('Appointments', '/Appointments', 'Owner, reception', 'The day view of appointments, with the walk-in waiting list.',
      ['Use ‹ and › to change the day, or open the month view.', 'Press New appointment to book for a customer, or Walk-in for someone who is at the counter now.', 'On a booking use the status buttons: Confirmed, CheckedIn, InProgress, Completed, Cancelled or NoShow.', 'Press Move to change the time or the stylist. Press Bill to go to Billing with the services already filled in.'],
      ['Someone waiting for a free slot is listed under Waiting now.']),
    S('Appointments_new', '/Appointments', 'Owner, reception', 'The new appointment form.', ['Choose the Branch, Customer and Staff.', 'Pick the date and time.', 'Tick the services; their minutes and price are shown.', 'Add a note if needed and press Book.'], ['Times outside opening hours, the stylist\'s shift or a leave day are refused with a clear message.']),
    S('Appointments_view_month', '/Appointments?view=month', 'Owner, reception', 'The month view shows how busy each day is.', ['Open Appointments and choose the month view.', 'Press a day to open it.'], []),
    S('Billing', '/Billing', 'Owner, billing staff', 'The billing counter.',
      ['Optionally choose the customer first (type name or mobile).', 'Tap services and products to add them. Or scan a barcode: click the barcode box and scan, or press Scan for the phone camera.', 'For each service choose the Staff member who did it. Change Qty or Discount per line if needed.', 'Apply a Bill discount, a coupon code, loyalty points, or tick Apply the customer\'s membership.', 'Choose how the customer pays (cash, card, UPI and so on) and the amount. Several payment lines are allowed.', 'Press Save bill. To park a bill for later type a name and use Hold bill.'],
      ['A bill with less than the full amount stays open with a balance.', 'Tick "Customer is from another state" to charge IGST instead of CGST and SGST.']),
    S('Billing_item_added', '/Billing', 'Owner, billing staff', 'The same screen with a service on the bill.', ['See the line appear under Bill with Qty, Discount and Staff.', 'The total updates as you change anything.'], []),
    S('Billing_History', '/Billing/History', 'Owner, billing staff', 'All invoices.', ['Use the filters: number, name or mobile, status, from and to dates, or Unpaid only. Press Filter.', 'Open an invoice to print it, send it, collect the balance, or refund.'], ['A refund puts sold stock back, reverses loyalty points and commission, and keeps the original bill with a credit note.'])
  ]},
  { name: 'Customers', screens: [
    S('Customers', '/Customers', 'Owner, reception', 'The customer list and the add form.', ['Use the search box and Apply filters (owes money, agreed to offers, group, tags). Press Clear to reset.', 'Add one customer on the right: name, mobile, email, birthday, gender, group, tags, address and allergy notes; press Save.', 'Press Import and choose an Excel file to add many. Press Export to Excel to download the list.', 'Press Find duplicates to merge people entered twice.'], ['The mobile number is unique in a salon. A removed customer frees the number.']),
    S('Customers_History_1', '/Customers/History/{id}', 'Owner, reception', 'One customer\'s whole history.', ['Open a customer by pressing the name.', 'Read memberships, points, visits, purchases, payments and feedback.', 'Press Set online access to give the customer a password for online booking.', 'Add feedback or a photo with the buttons shown.'], ['Only the owner can delete a customer.']),
    S('Customers_Duplicates', '/Customers/Duplicates', 'Owner', 'Likely duplicate customers, found by mobile and name.', ['Open Find duplicates.', 'Compare the pairs and merge or keep both.'], [])
  ]},
  { name: 'Services and products', screens: [
    S('Owner_Services', '/Owner/Services', 'Owner', 'The service catalogue.', ['Fill the form on the right: Name, Category, Description, For, Minutes, Price, GST %, Discount %, Bonus points, Picture and Available.', 'Press Save.', 'Use the Combo area to build a service made of others.', 'Press Categories and gallery to manage categories and the booking-page pictures.'], ['Deleting a service keeps its name on old bills.']),
    S('Owner_Catalogue', '/Owner/Catalogue', 'Owner', 'Categories and the booking page gallery.', ['Type a New category and press Add (for services, products or expenses).', 'Press Upload to add pictures to the online booking page.'], []),
    S('Owner_Products', '/Owner/Products', 'Owner', 'Products and stock.', ['Fill Name, SKU, Barcode, prices, GST %, Low stock level, Unit, Units in one pack, Category, Maximum stock and Opening stock; press Save.', 'Use Add or remove stock to correct a quantity, Transfer between branches to move stock, and Damaged, expired or used to write stock off.', 'Press Purchases, Suppliers, Stock ledger, Stock count and use or Print labels for the related screens.'], ['Stock falls automatically when a product is billed.']),
    S('Owner_Stock', '/Owner/Stock', 'Owner', 'Stock ledger: every movement with who, when and why.', ['Open Stock ledger from Inventory.', 'Read WHEN, PRODUCT, BRANCH, TYPE, QUANTITY and REFERENCE.'], ['Nothing is ever overwritten; corrections are new lines.']),
    S('Owner_Stock_Count', '/Owner/Stock/Count', 'Owner', 'Count the shelf and record use or wastage.', ['Choose the branch and press Show.', 'Type the counted quantity for each product and press Save count. The difference is saved as a correction.', 'Under Record use or wastage choose product, kind, service, staff and quantity; press Record.'], []),
    S('Owner_Suppliers', '/Owner/Suppliers', 'Owner', 'Suppliers and what you owe each.', ['Fill Name, Phone, Email, GSTIN, Address and press Save.', 'See YOU OWE for each supplier and pay it from Purchases.'], []),
    S('Owner_Purchases', '/Owner/Purchases', 'Owner', 'Purchase orders and receiving stock.', ['Choose Branch and Supplier, type the supplier\'s bill number.', 'Add product lines with quantity, cost, GST % and batch.', 'Press Save order. Receive it to add stock; record payments against the balance.'], []),
    S('Owner_Catalogue_Labels', '/Owner/Catalogue/Labels', 'Owner', 'Print barcode labels for products.', ['Open Print labels from Inventory.', 'Choose products and press Print.'], [])
  ]},
  { name: 'Staff and payroll', screens: [
    S('Owner_Staff', '/Owner/Staff', 'Owner', 'Staff members and their sign-ins.', ['Fill the Add staff member form: name, email, temporary password, role and the screens they may open (appointments, billing, customers and so on); press Add staff member.', 'Under Shift and salary set start, end, weekly off, salary type and commission %.', 'Use Reset a staff password when someone is locked out.', 'Buttons at the top lead to Attendance and shifts, Commission and roles, Leave and holidays and Payroll.'], ['Each person signs in on the Staff tab with their own email.']),
    S('Owner_Team', '/Owner/Team', 'Owner', 'Commission rules, revenue levels and your own roles.', ['Add a commission rule for a person, service or product: percent or fixed amount.', 'The closest matching rule is used on each bill.', 'Create your own roles with a custom set of screens and press Save role.'], []),
    S('Owner_Team_Profile_1', '/Owner/Team/Profile/{id}', 'Owner', 'A staff member\'s full profile.', ['Open a person from Staff or Team.', 'Edit staff code, contact, joining and leaving dates, usual shift, skills and photo; press Save profile.', 'Upload documents. See salary history and activity.'], []),
    S('Owner_Attendance', '/Owner/Attendance', 'Owner', 'Today\'s attendance.', ['Press Show for another date.', 'Under Enter or correct attendance choose staff, in, out, break and reason; press Save.', 'Press Month view, Shifts or Leave for the related screens.'], []),
    S('Owner_Attendance_Month', '/Owner/Attendance/Month', 'Owner', 'The month as a grid.', ['Use ‹ Nov and Jan › to move between months.', 'Press Day view to return.'], []),
    S('Owner_Attendance_Shifts', '/Owner/Attendance/Shifts', 'Owner', 'Shift master and assignments.', ['Add a shift with start, end, break and grace minutes.', 'Assign it to staff for a date range under Upcoming assignments.'], []),
    S('Owner_Leave', '/Owner/Leave', 'Owner', 'Leave requests, holidays and yearly allowances.', ['Approve or reject each request.', 'Add Holidays so no one is marked absent.', 'Set yearly casual, sick and paid days and the overtime rate; press Save.'], []),
    S('Owner_Payroll', '/Owner/Payroll', 'Owner', 'Monthly payroll.', ['Choose the month and press Show.', 'Press Generate payslips for the month. Review each draft and add a bonus or deduction.', 'Approve, then mark as paid. Record salary advances at the bottom.'], ['Drafts can be changed until you approve.'])
  ]},
  { name: 'Growth and money', screens: [
    S('Owner_Offers', '/Owner/Offers', 'Owner', 'Memberships, packages, coupons and loyalty.', ['Add a membership or package plan with price, GST, validity and discount or sessions.', 'Add a coupon: code, % off or ₹ off, minimum bill, dates.', 'Sell a plan to a customer from the billing screen. See who holds what under Customer memberships.', 'Set the value of one loyalty point and press Save.'], []),
    S('Owner_Marketing', '/Owner/Marketing', 'Owner', 'Campaigns, templates and automatic messages.', ['Write the message or choose a Template, pick the audience and channel, optionally a Send at time.', 'Press Queue messages. Only customers who agreed to offers are included.', 'Switch on automatic birthday greetings and payment reminders.', 'Read Message history for what was sent or failed.'], ['While messaging is in test mode nothing real is sent, and the history says so.']),
    S('Owner_Accounts', '/Owner/Accounts', 'Owner', 'Expenses and the cash register.', ['Press Open register and type the opening cash each morning.', 'Add an expense: date, category, mode, amount, optional receipt picture, and Repeats every month if it recurs; press Save expense.', 'At closing, count the cash and close the register; the difference is saved.'], []),
    S('Owner_Reports', '/Owner/Reports', 'Owner', 'Thirty-nine reports (listed in the Reference part).', ['Choose the Report, From, To and Branch and press Show.', 'Use Excel, PDF or Print above the table.'], []),
    S('Owner_Subscription', '/Owner/Subscription', 'Owner', 'Your plan with SalonMitra.', ['See the current plan, its end date and limits.', 'Press Choose or Renew on a plan, type a coupon if you have one, and pay.', 'Turn auto-renewal on or off. It raises a renewal invoice three days before the end; it never charges a card on its own.'], ['After the end date records stay readable but nothing can be added until you renew.'])
  ]},
  { name: 'Salon settings', screens: [
    S('Owner_Branches', '/Owner/Branches', 'Owner', 'Branches.', ['Fill Name, Address, Phone, Email, Manager, Opens at and Closes at; press Save.', 'Switch Open for business off to close a branch.'], ['Your plan decides how many branches you may have.']),
    S('Owner_Theme', '/Owner/Theme', 'Owner', 'Colours, logo and fonts.', ['Press a preset, or choose your own colours, font and font size.', 'Upload the Logo and Favicon.', 'Watch the Preview. Press Save theme, or Reset to default.'], ['The theme applies to your screens, bills and booking page.']),
    S('Owner_Settings', '/Owner/Settings', 'Owner', 'Salon settings in sections.', ['Salon profile: name, phone, email, address, GSTIN, prices include GST, invoice footer.', 'Online booking: switch on, days ahead, cancellation notice hours, advance payment, policies.', 'Region and language: time zone, date and time formats, currency and the default language.', 'Loyalty, leave and overtime rules, and Notifications.', 'Press Save settings. Use Allow for 24 hours to give the platform team support access.', 'Open booking page shows the link to give customers.'], ['Download all salon data exports everything you own.']),
    S('Owner_Settings_Audit', '/Owner/Settings/Audit', 'Owner', 'Activity log of who did what.', ['Press Activity log in Settings.', 'Read WHEN, WHO, ACTION and DETAILS.'], [])
  ]},
  { name: 'Your account', screens: [
    S('Notifications', '/Notifications', 'Everyone signed in', 'Your notifications.', ['Press the bell, or open Notifications.', 'Press Mark all as read, or Choose what I get to pick the kinds you want.'], []),
    S('Account_Preferences', '/Account/Preferences', 'Everyone signed in', 'What I get notified about.', ['Tick the kinds you want in your bell.', 'Press Save. Unticked kinds are hidden for you only.'], []),
    S('Account_Sessions', '/Account/Sessions', 'Everyone signed in', 'Sign-ins and devices.', ['Read Recent sign-ins: when, result, address and device.', 'Press Sign out other devices if you lost a phone or used a shared computer.'], []),
    S('Account_Password', '/Account/Password', 'Everyone signed in', 'Change password.', ['Type the current password, the new one twice and press Change password.'], ['The password needs at least 10 characters with upper and lower case, a digit and a symbol (not in the relaxed development setting).']),
    S('Security_TwoFactor', '/Security/TwoFactor', 'Everyone signed in', 'Two-step sign-in.', ['Press Turn on.', 'Scan the code with an authenticator app, or type the key.', 'Type the 6-digit code and save the recovery codes somewhere safe.'], []),
    S('Support', '/Support', 'Owner', 'Ask the platform team for help.', ['Fill Subject, priority and What happened; attach a picture if helpful; press Send.', 'Follow the ticket under TICKET, PRIORITY, STATUS.', 'Quick help answers the most common questions at once.'], []),
    S('Support_Help', '/Support/Help', 'Owner', 'The help centre.', ['Press Help in the menu.', 'Pick the tab (Salon owner, Staff member, Customer, Platform admin).', 'Type in the search box; matching questions open.'], ['Everything is also in Marathi and Hindi.'])
  ]}
  ],
  check: [['How do I bill a customer who pays half now?', 'Billing: enter the amount received; the bill stays open with a balance to collect later.'], ['What does a refund undo?', 'Stock goes back, points and commission are reversed, and the money returns the way you choose.'], ['How do I stop staff opening Reports?', 'Staff, untick reports for that person (or create a role).'], ['Where do I see who changed a price?', 'Settings, Activity log.']]
},
{
  id: 'admin', title: 'Part 5. Platform admin', intro: 'For the team that runs SalonMitra itself. A platform admin never sees a salon\'s customers or bills unless the owner switches on support access.',
  screens: [
    S('Admin_SuperAdmin_Dashboard', '/SuperAdmin/Dashboard', 'Platform admin', 'Revenue, growth and renewals.', ['Sign in on the Platform admin tab.', 'Read Revenue, Salon growth, Renewals in 30 days, Recent activity and Newest salons.'], []),
    S('Admin_SuperAdmin_Salons', '/SuperAdmin/Salons', 'Platform admin', 'All salons.', ['Read each salon\'s status, plan and subscription end.', 'Press Suspend to stop a salon (it can still read its data) and Reactivate to restore.', 'Record a renewal or plan change under the salon row and press Apply.', 'Press Register salon to add a new one.'], []),
    S('Admin_SuperAdmin_Salons_Create', '/SuperAdmin/Salons/Create', 'Platform admin', 'Register a new salon.', ['Fill Salon name, Web address, Owner name, Owner email, Temporary password and First branch.', 'Choose a Plan, or tick Start with the free trial.', 'Press Register salon, then give the owner the temporary password and ask them to change it.'], []),
    S('Admin_SuperAdmin_Plans', '/SuperAdmin/Plans', 'Platform admin', 'Subscription plans.', ['Press New plan or Edit on a plan.'], []),
    S('Admin_SuperAdmin_Plans_Edit', '/SuperAdmin/Plans/Edit', 'Platform admin', 'Create or change a plan.', ['Set Name, Code, Billing cycle, Price, Tax %, Trial days and Grace days.', 'Set the limits (branches, staff, customers, appointments a month, storage); leave blank for unlimited.', 'Tick the Features included and press Save plan.'], ['Changing a plan does not change salons that already hold it until their next renewal.']),
    S('Admin_SuperAdmin_Revenue', '/SuperAdmin/Revenue', 'Platform admin', 'Subscription invoices, payments and plan coupons.', ['Read Invoices and payments.', 'Add a coupon with a code, percent or amount off, dates and a maximum number of uses; press Add coupon.'], []),
    S('Admin_SuperAdmin_Revenue_Reconcile', '/SuperAdmin/Revenue/Reconcile', 'Platform admin', 'Payment reconciliation.', ['Open it when a salon paid but its plan did not start.', 'Under Needs a look compare the gateway order with the invoice.', 'Mark a payment received only after seeing the money in the gateway or the bank.'], []),
    S('Admin_SuperAdmin_PlatformReports', '/SuperAdmin/PlatformReports', 'Platform admin', 'Platform reports such as subscription revenue.', ['Choose Report, From and To and press Show.', 'Use Excel, PDF or Print.'], []),
    S('Admin_SuperAdmin_Config', '/SuperAdmin/Config', 'Platform admin', 'Gateway and messaging settings: app address, Razorpay, email, WhatsApp, SMS and backup.', ['Fill the keys for each channel. Secrets are stored encrypted and never shown again.', 'Choose Mode: test (clearly labelled, nothing real is sent or charged) or live.', 'Press Save settings.'], ['Set the backup folder and time here.']),
    S('Admin_SuperAdmin_Platform', '/SuperAdmin/Platform', 'Platform admin', 'Platform settings.', ['Publish an announcement every salon will see.', 'Reset a salon owner\'s password.', 'Set the default theme and add platform team members.'], []),
    S('Admin_SuperAdmin_System', '/SuperAdmin/System', 'Platform admin', 'System health.', ['Check Database backups and press Back up now.', 'Read the Audit trail and Sign-in history; use Search.', 'Press Scheduled jobs to open the job dashboard.'], []),
    S('Admin_Support', '/Support', 'Platform admin', 'Support tickets from salons.', ['Open a ticket, write the reply, assign it to a team member and close it when solved.'], []),
    S('Admin_SuperAdmin_SupportAccess_id_1', '/SuperAdmin/SupportAccess', 'Platform admin', 'One salon\'s details and support access.', ['Read salon details and subscription history.', 'Support access shows whether the owner has allowed a look; every view is logged.'], []),
    S('Admin_Support_Help', '/Support/Help', 'Platform admin', 'The platform admin help tab.', ['Open Help and choose the Platform admin tab.'], [])
  ],
  check: [['A salon paid but is not active. Where do I look?', 'Revenue, Reconcile.'], ['Can I see a salon\'s customers?', 'Only while the owner has switched on support access, and every view is logged.']]
}
];

module.exports.reports = [
  ['Sales', 'Daily sales; Monthly sales; Yearly sales; Service sales; Product sales; Customer sales; Staff sales and commission; Branch sales'],
  ['Money', 'Payment modes; GST summary; Discounts; Refunds; Outstanding payments; Expenses; Cash register; Profit and loss'],
  ['Customers', 'Appointments; New customers; Returning customers; Memberships; Membership redemptions; Loyalty points; Loyalty history; Referrals; Customer ratings'],
  ['Staff', 'Attendance; Staff performance; Salary; Leave'],
  ['Stock', 'Inventory valuation; Low stock; Expired and expiring stock; Stock movement; Material consumption; Consumption by staff; Service material cost; Supplier ledger; Purchases; Suppliers']
];

module.exports.firstDay = [
  ['Sign in as the owner', 'Account/Login, Salon owner tab', 'You reach the dashboard.'],
  ['Change the language to Marathi, then back', 'Top bar language links', 'All labels change; the choice stays on this device.'],
  ['Complete the salon profile', 'Settings, Salon profile, Save settings', 'Name, phone, address and GSTIN appear on bills.'],
  ['Add a branch and opening hours', 'Branches', 'The branch is listed with its hours.'],
  ['Add three services', 'Services', 'They appear on Billing and on the booking page.'],
  ['Add a product with opening stock', 'Inventory', 'The product shows its stock and a barcode.'],
  ['Add a staff member with a role', 'Staff', 'They can sign in on the Staff tab.'],
  ['Add a customer', 'Customers', 'The customer appears in the list.'],
  ['Book an appointment', 'Appointments, New appointment', 'It shows on the day view.'],
  ['Check the customer in, start, complete', 'Appointment status buttons', 'The status changes each time.'],
  ['Bill the appointment', 'Appointments, Bill', 'Billing opens with the services filled in.'],
  ['Pay in cash and save', 'Billing, Save bill', 'The invoice appears in Invoices.'],
  ['Refund one line', 'Invoices, open the invoice, refund', 'Stock returns and a credit note is made.'],
  ['Look at the dashboard and one report', 'Dashboard, Reports', 'Today\'s sale is included.']
];

module.exports.glossary = [
  ['Branch', 'One physical salon location. A salon can have several.'], ['Walk-in', 'A customer who arrives without a booking.'], ['Hold bill', 'Parking an unfinished bill to finish later.'],
  ['Balance', 'The part of a bill not yet paid.'], ['Credit note', 'The record made when a bill is refunded.'], ['IGST', 'Tax charged instead of CGST and SGST when the customer is from another state.'],
  ['Commission', 'The share of a sale a staff member earns, by the closest matching rule.'], ['Payslip', 'A monthly salary record, drafted then approved.'], ['Stock ledger', 'The list of every stock movement.'],
  ['Membership / package', 'A plan a customer buys for discounts or a set number of sessions.'], ['Loyalty points', 'Points earned on bills and redeemed later for a rupee value.'], ['Test mode', 'A clearly labelled mode where payments and messages are simulated.'],
  ['Support access', 'Permission the owner gives the platform team to look into a problem, for 24 hours, logged.'], ['Two-step sign-in', 'A second code from an app, needed besides the password.']
];
