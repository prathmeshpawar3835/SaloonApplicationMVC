

<pasted_content id="09e6">
SALONMITRA – COMPLETE PRODUCTION-READY SAAS DEVELOPMENT

Act as a senior software architect, full-stack ASP.NET Core developer, database architect, UI/UX designer, QA automation engineer, security engineer and DevOps engineer.

Build a complete, production-ready, commercial-grade salon management SaaS web application named SalonMitra.

Tagline: Style. Manage. Grow.

I am a full-stack .NET developer planning to sell this software to multiple salons, beauty parlours, unisex salons, spas and beauty studios on a subscription basis.

Do not create only a prototype, demo, starter project, generic CRUD application or static dashboard. Implement actual end-to-end business functionality for every module mentioned below.

If an existing SalonMitra project is available, inspect its complete source code, identify incomplete functionality, fix existing issues and extend it without unnecessarily removing working features.

1. Technology Stack

* ASP.NET Core MVC – .NET 10 LTS
* C#
* SQL Server
* Entity Framework Core
* LINQ
* ASP.NET Core Identity
* Razor Views
* Bootstrap 5
* JavaScript and AJAX
* Chart.js
* SignalR
* Hangfire for background jobs
* Serilog for structured logging
* FluentValidation
* Razorpay payment integration
* WhatsApp Business API integration
* Barcode and QR code generation and scanning
* PDF and Excel export
* xUnit
* Playwright for UI testing
* Docker support
* IIS deployment support

Use compatible, maintained NuGet packages. Document all external dependencies and licensing requirements.

2. Project Architecture

Create a proper solution using Clean Architecture and a modular monolith approach.

SalonMitra/
├── SalonMitra.sln
├── src/
│   ├── SalonMitra.Web/
│   │   ├── Areas/
│   │   │   ├── SuperAdmin/
│   │   │   ├── Owner/
│   │   │   ├── Employee/
│   │   │   └── Customer/
│   │   ├── Controllers/
│   │   ├── Views/
│   │   ├── ViewModels/
│   │   ├── Middleware/
│   │   ├── Filters/
│   │   ├── TagHelpers/
│   │   └── wwwroot/
│   ├── SalonMitra.Domain/
│   │   ├── Entities/
│   │   ├── Enums/
│   │   └── Interfaces/
│   ├── SalonMitra.Application/
│   │   ├── Services/
│   │   ├── DTOs/
│   │   ├── Validators/
│   │   └── BusinessLogic/
│   └── SalonMitra.Infrastructure/
│       ├── Data/
│       ├── Migrations/
│       ├── Identity/
│       ├── Repositories/
│       └── Integrations/
├── tests/
│   ├── SalonMitra.UnitTests/
│   ├── SalonMitra.IntegrationTests/
│   ├── SalonMitra.SecurityTests/
│   └── SalonMitra.UITests/
├── Database/
├── Documentation/
├── Deployment/
├── Design/
├── Dockerfile
├── docker-compose.yml
└── README.md

Use dependency injection, SOLID principles, asynchronous programming, reusable services, proper separation of concerns and maintainable coding standards.

3. Premium UI/UX Design

Follow the approved SalonMitra design references attached to this project.

Default design system:

* Premium Black and Gold theme
* Primary color: #D4AF77
* Sidebar color: #151820
* Background color: #F8F6F2
* Success color: #16836B
* White cards
* Poppins and Inter typography
* Premium scissors-based SalonMitra logo
* Modern icons
* Responsive sidebar
* Mobile bottom navigation
* Collapsible menus
* Dashboard cards
* Interactive charts
* Professional tables
* Search, sorting and pagination
* Advanced filters
* Modal forms
* Toast notifications
* Skeleton loading
* Empty states
* Error states
* Confirmation dialogs
* Accessible forms
* Professional invoice templates

Make every screen fully responsive for desktop, laptop, tablet, Android and iPhone.

Avoid horizontal scrolling on mobile except where necessary for large data tables.

Create a reusable UI component system. Do not use the default ASP.NET MVC template appearance.

4. Dynamic Theme Management

The complete application theme must be configurable from the database without changing source code.

Super Admin can configure the platform default theme.

Salon Owners can customize their own tenant theme if their subscription allows it.

Provide:

* Brand name
* Logo upload
* Favicon upload
* Primary color
* Secondary color
* Accent color
* Sidebar color
* Header color
* Background color
* Text color
* Button colors
* Font family
* Font size
* Border radius
* Light mode
* Dark mode
* System mode
* Login page branding
* Customer booking page branding
* Invoice branding
* Live theme preview
* Save theme
* Reset default theme
* Multiple theme presets

Provide default presets:

1. Premium Black and Gold
2. Emerald Green
3. Royal Blue
4. Luxury Purple
5. Rose Pink
6. Minimal White
7. Dark Professional

Use validated CSS variables and reusable layouts. Ensure tenant-specific themes do not affect other salons.

5. Multi-Tenant SaaS Architecture

The application must support multiple independent salon businesses.

Each salon is a separate tenant.

Each tenant can have multiple branches.

Implement:

* Tenant registration
* Unique tenant identifier
* Tenant code and slug
* Tenant-specific configuration
* Tenant-specific branding
* Tenant-specific subscription
* Branch-wise access
* Tenant activation and deactivation
* Tenant suspension
* Tenant data isolation
* Tenant-specific reporting
* Tenant data export
* Tenant onboarding wizard

Every tenant-owned database entity must contain TenantId where applicable.

Branch-specific entities must contain BranchId.

Enforce tenant isolation at server and database query levels. Never trust a TenantId received directly from the client.

Prevent cross-tenant data access through URLs, APIs, forms, reports, exports, background jobs and direct object references.

6. Authentication and Authorization

Create independent login experiences for:

1. Super Admin
2. Salon Owner
3. Employee / Staff
4. Customer

Support additional configurable roles:

* Branch Manager
* Receptionist
* Cashier
* Hair Stylist
* Beautician
* Accountant
* Inventory Manager
* Custom roles

Implement:

* Secure login
* Logout
* Registration
* Forgot password
* Reset password
* Change password
* Email verification
* Mobile OTP integration
* Account lockout
* Session management
* Two-factor authentication
* User activation and deactivation
* Login history
* Role-based authorization
* Permission-based authorization
* Subscription-based authorization
* Branch-level authorization

Salon Owners must be able to create employees and assign custom permissions.

Employees must only access permitted information.

All sensitive actions must be authorized on the server.

7. Super Admin Portal

Create a complete Super Admin area.

Dashboard:

* Total registered salons
* Active salons
* Inactive salons
* Suspended salons
* Trial salons
* Expired subscriptions
* Monthly recurring revenue
* Annual recurring revenue
* Subscription revenue
* Outstanding payments
* Upcoming renewals
* New registrations
* Subscription growth
* Churn rate
* Revenue charts
* Recent activities
* Support tickets

Management modules:

* Salon master
* Add and edit salon
* Salon details
* Owner account creation
* Salon activation and suspension
* Branch management
* Subscription plans
* Subscription assignments
* Subscription renewals
* Subscription upgrades
* Subscription downgrades
* Trial management
* Subscription payment history
* Subscription invoices
* Coupon management
* Feature management
* Module management
* Support ticket management
* Platform announcements
* Global notifications
* Revenue reports
* Audit logs
* Platform settings
* Theme management
* Payment gateway configuration
* Email and WhatsApp configuration
* Backup management

Super Admin must not have unrestricted access to private salon customer or employee data. Implement controlled, audited support access where required.

8. Fully Dynamic Subscription Engine

Do not hardcode Basic, Professional or Enterprise subscription plans.

Super Admin must be able to create unlimited custom subscription plans.

Configurable fields:

* Plan name
* Plan code
* Description
* Price
* Currency
* Tax percentage
* Billing cycle
* Custom validity in days
* Monthly subscription
* Quarterly subscription
* Half-yearly subscription
* Yearly subscription
* Lifetime subscription
* Free trial duration
* Grace period
* Maximum branches
* Maximum staff
* Maximum customers
* Maximum appointments
* Maximum storage
* Module-wise access
* Feature-wise access
* Usage limits
* Unlimited limit option
* Plan display order
* Recommended plan
* Active or inactive status

Implement:

* New subscription
* Manual subscription assignment
* Online subscription purchase
* Subscription activation
* Renewal
* Upgrade
* Downgrade
* Prorated billing with documented rules
* Expiry validation
* Grace period validation
* Auto-renewal where supported
* Cancellation
* Payment failure handling
* Subscription history
* Subscription invoice generation
* Coupon discounts
* Expiry reminders
* Feature access enforcement
* Staff limit enforcement
* Branch limit enforcement
* Usage limit enforcement

Do not only hide unavailable menus. Enforce subscription restrictions on the server.

Expired salons should retain their data and have appropriate renewal and authorized data-export access.

Provide configurable sample plans, but allow Super Admin to modify everything.

9. Salon Owner Dashboard

Create a premium business dashboard.

Display:

* Today’s revenue
* Monthly revenue
* Yearly revenue
* Today’s appointments
* Upcoming appointments
* Completed services
* Pending services
* Walk-in customers
* New customers
* Returning customers
* Active staff
* Staff attendance
* Total expenses
* Gross profit
* Net profit
* Outstanding payments
* Cash collection
* UPI collection
* Card collection
* Low stock alerts
* Upcoming customer birthdays
* Membership expiry alerts
* Subscription expiry alerts
* Top services
* Top-performing employees
* Revenue trends
* Branch comparison

Provide date filters and branch filters.

All dashboard figures must come from actual database transactions.

10. Appointment Management

Implement:

* Appointment calendar
* Daily, weekly and monthly views
* New appointment
* Multiple services per appointment
* Customer selection
* Staff selection
* Staff availability
* Service duration
* Appointment time slots
* Walk-in appointments
* Online appointments
* Waiting queue
* Appointment confirmation
* Rescheduling
* Cancellation
* No-show tracking
* Start service
* Complete service
* Appointment history
* Appointment notes
* Advance payment
* Appointment reminders
* Appointment-to-invoice conversion

Statuses:

* Pending
* Confirmed
* Checked In
* Waiting
* In Progress
* Completed
* Cancelled
* No Show

Prevent overlapping staff bookings, including concurrent booking requests.

Consider staff shifts, leave, holidays, service duration and branch working hours.

11. Customer Relationship Management

Implement:

* Customer master
* Customer registration
* Name
* Mobile number
* Email
* Gender
* Date of birth
* Anniversary
* Address
* Customer preferences
* Allergy and relevant service safety notes
* Customer photo
* Customer tags
* Customer groups
* Service history
* Appointment history
* Purchase history
* Payment history
* Outstanding balance
* Membership history
* Loyalty points
* Customer feedback
* Customer reviews
* Customer notes
* Customer import from Excel
* Customer export
* Duplicate customer detection
* Birthday and anniversary reminders
* Customer consent and communication preferences

Protect private customer information and restrict sensitive notes to authorized users.

12. Service Management

Implement:

* Service category master
* Service master
* Service name
* Description
* Service image
* Service duration
* Service price
* GST configuration
* Gender category
* Staff eligibility
* Branch-wise pricing
* Service commission
* Service material consumption
* Service discounts
* Service packages
* Combo services
* Service activation and deactivation

Support haircut, facial, hair spa, beard styling, massage, bridal makeup, manicure, pedicure, hair coloring and configurable custom services.

13. POS Billing and Invoice Management

Create a premium, fast and touch-friendly POS interface.

Implement:

* Customer selection
* Walk-in billing
* Service selection
* Product selection
* Barcode scanning
* QR code scanning
* Multiple invoice items
* Quantity
* Unit price
* Staff assignment per service
* Item-level discount
* Invoice-level discount
* Percentage discount
* Fixed discount
* Tax-inclusive pricing
* Tax-exclusive pricing
* CGST
* SGST
* IGST
* Configurable GST rates
* Membership redemption
* Loyalty redemption
* Coupon application
* Advance adjustment
* Partial payment
* Split payment
* Cash
* UPI
* Card
* Bank transfer
* Credit payment
* Payment reference
* Outstanding balance
* Hold bill
* Resume bill
* Finalize bill
* Invoice cancellation
* Full refund
* Partial refund
* Credit notes
* Sales returns
* Invoice history
* Reprint invoice
* PDF invoice
* Thermal printer layout
* A4 invoice layout
* WhatsApp invoice sharing
* Email invoice sharing

Use proper database transactions, concurrency protection, decimal precision and financial rounding.

Automatically update stock, customer history, loyalty, commission and financial records after successful billing.

Prevent duplicate billing and duplicate payment processing.

14. Product and Inventory Management

Implement:

* Product category
* Product master
* Product SKU
* Unique barcode
* QR code
* Product image
* Purchase price
* Selling price
* GST
* Unit of measurement
* Opening stock
* Current stock
* Minimum stock
* Maximum stock
* Batch number
* Expiry date
* Branch-wise stock
* Stock ledger
* Stock adjustment
* Stock transfer
* Stock audit
* Damaged stock
* Expired stock
* Stock return
* Low stock alerts
* Expiry alerts
* Inventory valuation
* Product-wise sales reports

Support retail products and internal salon consumption products.

Implement mobile camera barcode and QR scanning using supported browser APIs or maintained libraries.

Support external USB and Bluetooth barcode scanners operating as keyboard input.

Generate printable barcode and QR labels.

Prevent unauthorized negative stock.

Maintain complete stock movement history.

15. Purchase and Supplier Management

Implement:

* Supplier master
* Supplier contact information
* GST details
* Supplier ledger
* Purchase order
* Goods receipt
* Purchase invoice
* Purchase items
* Purchase tax
* Purchase discount
* Purchase return
* Supplier payments
* Outstanding supplier balance
* Purchase history
* Purchase reports
* Supplier-wise reports

Automatically update inventory after confirmed goods receipt.

Avoid duplicate stock posting when purchase invoices are processed.

16. Material Consumption Management

Track products consumed during salon services.

Example: A facial service may consume cream, cleanser and face pack.

Implement:

* Service-wise material mapping
* Standard consumption quantity
* Actual consumption quantity
* Automatic stock deduction
* Manual consumption adjustment
* Wastage tracking
* Material consumption history
* Staff-wise consumption
* Service cost calculation
* Material cost reports

Support appropriate units such as ml, gram, litre, bottle and piece.

17. Employee Management

Implement:

* Employee registration
* Employee login creation
* Employee code
* Employee profile
* Employee photo
* Contact information
* Joining date
* Designation
* Branch assignment
* Salary configuration
* Commission configuration
* Skills
* Service eligibility
* Documents
* Emergency contact
* Employee activation
* Employee resignation
* Employee history
* Custom permissions

18. Employee Portal

Create a dedicated mobile-first Employee Dashboard.

Employees can access:

* Today’s appointments
* Upcoming appointments
* Assigned customers
* Assigned services
* Start service
* Complete service
* Attendance check-in
* Attendance check-out
* My attendance
* My shift
* My salary
* My payslips
* My commission
* My incentives
* My performance
* Apply leave
* Leave status
* Notifications
* My profile
* Change password

Staff must not access other employees’ salaries, owner revenue or restricted business information.

19. Attendance and Shift Management

Implement:

* Daily attendance
* Check-in
* Check-out
* Manual attendance correction
* Attendance approval
* Working hours
* Late arrival
* Early departure
* Overtime
* Break duration
* Weekly off
* Holiday calendar
* Shift master
* Shift assignment
* Shift rotation
* Monthly attendance
* Attendance reports

Prevent duplicate check-ins and invalid attendance sequences.

20. Leave Management

Implement:

* Leave types
* Paid leave
* Unpaid leave
* Sick leave
* Casual leave
* Leave balance
* Leave application
* Leave approval
* Leave rejection
* Leave cancellation
* Leave history
* Leave reports
* Holiday management

Approved leave must affect appointment availability and payroll according to configured rules.

21. Payroll and Salary Management

Implement:

* Fixed salary
* Daily salary
* Hourly salary
* Attendance-based salary
* Basic salary
* Allowances
* Overtime
* Incentives
* Commission
* Salary advance
* Advance recovery
* Deductions
* Leave deductions
* Bonus
* Net salary calculation
* Monthly payroll generation
* Payroll approval
* Salary payment
* Payment history
* PDF payslip
* Payroll reports

Provide configurable calculation rules.

Prevent duplicate payroll generation and preserve finalized payroll history.

22. Commission and Performance Management

Implement:

* Staff-wise commission
* Service-wise commission
* Product-wise commission
* Fixed commission
* Percentage commission
* Commission slabs
* Monthly targets
* Target-based incentives
* Commission calculation
* Commission approval
* Commission payment
* Commission history
* Commission reversal on eligible refunds
* Staff performance dashboard
* Revenue generated by staff
* Services completed
* Customer ratings
* Target achievement

23. Membership and Package Management

Implement:

* Membership plan master
* Membership price
* Validity
* Service limits
* Unlimited services option
* Membership benefits
* Customer membership purchase
* Membership renewal
* Membership expiry
* Membership freeze
* Membership cancellation
* Service package purchase
* Remaining sessions
* Package redemption
* Redemption history
* Membership reminders
* Membership revenue reports

Prevent expired or exhausted membership redemption.

24. Loyalty and Referral Management

Implement:

* Loyalty point rules
* Purchase-based points
* Service-based points
* Birthday rewards
* Referral rewards
* Point redemption
* Minimum redemption
* Point expiry
* Loyalty transaction history
* Customer reward balance
* Referral codes
* Referral tracking
* Reward reports

Prevent duplicate rewards and reverse eligible points on refunds.

25. Marketing and Communication

Implement:

* Marketing campaigns
* Customer segmentation
* Birthday offers
* Anniversary offers
* Festival offers
* Promotional discounts
* Coupon codes
* Referral campaigns
* WhatsApp templates
* SMS templates
* Email templates
* Appointment reminders
* Payment reminders
* Membership renewal reminders
* Subscription renewal reminders
* Campaign scheduling
* Communication history
* Delivery status
* Failed message retry
* Customer opt-in and opt-out

Use configurable provider integrations.

Do not pretend messages were sent when external credentials are unavailable.

26. Accounting and Expense Management

Implement:

* Expense categories
* Expense entry
* Recurring expenses
* Expense approval
* Expense attachments
* Daily cash register
* Opening cash balance
* Cash receipts
* Cash payments
* Cash withdrawal
* Cash deposit
* Closing cash balance
* Cash reconciliation
* Payment mode summary
* Customer outstanding ledger
* Supplier outstanding ledger
* Income reports
* Expense reports
* Gross profit reports
* Profit and loss reports
* Tax summary
* Refund reports

Clearly define the accounting and inventory costing rules.

Maintain audit trails for financial transactions.

27. Reports and Analytics

Create reports for:

* Daily sales
* Monthly sales
* Yearly sales
* Service sales
* Product sales
* Customer sales
* Staff sales
* Branch sales
* Payment modes
* GST summary
* Discounts
* Refunds
* Outstanding payments
* Expenses
* Cash register
* Profit and loss
* Appointments
* Customer retention
* New customers
* Returning customers
* Employee attendance
* Employee performance
* Salary
* Commission
* Inventory
* Low stock
* Expired stock
* Stock movement
* Purchases
* Suppliers
* Material consumption
* Membership
* Loyalty
* Subscription revenue
* Tenant growth
* Subscription expiry

All reports must support appropriate date ranges, branch filters, search, pagination, Excel export, PDF export and print.

28. Multi-Branch Management

Implement:

* Branch creation
* Branch profile
* Branch address
* Branch working hours
* Branch holidays
* Branch manager
* Staff allocation
* Branch-specific services
* Branch-specific prices
* Branch-specific inventory
* Branch-specific billing
* Stock transfer between branches
* Branch-wise expenses
* Branch-wise reports
* Consolidated owner reports

Enforce subscription branch limits and branch access permissions.

29. Customer Online Booking Portal

Create a premium public-facing, mobile-first salon booking website.

Each salon should have its own configurable booking URL and branding.

Implement:

* Salon landing page
* Salon information
* Gallery
* Branch selection
* Service catalog
* Service prices
* Stylist selection
* Available date and time
* Multiple service selection
* Customer registration
* Mobile OTP login
* Booking summary
* Advance payment
* Online payment
* Booking confirmation
* My bookings
* Reschedule booking
* Cancel booking
* Booking history
* Membership details
* Loyalty points
* Customer reviews
* Feedback submission
* Contact information
* Privacy policy
* Terms and cancellation policy

Prevent booking conflicts and enforce salon-specific booking rules.

30. Payment Gateway Integration

Integrate Razorpay for:

* SaaS subscription payments
* Customer booking advance
* Customer online payments
* Membership payments
* Refunds where supported

Implement:

* Payment order creation
* Payment signature verification
* Webhook signature verification
* Idempotent webhook processing
* Payment success
* Payment failure
* Payment cancellation
* Refund status
* Payment reconciliation
* Payment logs
* Test and live mode configuration

Never store raw card details.

Do not trust payment success reported only by the browser.

Use environment variables or a secure secret store for credentials.

31. Notifications

Implement:

* In-app notifications
* Real-time notifications using SignalR
* Email notifications
* WhatsApp notifications
* SMS notifications
* Appointment reminders
* Stock alerts
* Staff leave notifications
* Payroll notifications
* Membership expiry
* Subscription expiry
* Payment notifications
* Read and unread status
* Notification preferences
* Notification history

Use persistent background jobs with retry handling.

32. Settings and Configuration

Create configuration screens for:

* Salon profile
* Business logo
* GST details
* Currency
* Time zone
* Language
* Date format
* Time format
* Financial year
* Invoice numbering
* Invoice templates
* Tax settings
* Payment methods
* Working hours
* Booking rules
* Cancellation rules
* Commission rules
* Payroll rules
* Loyalty rules
* Membership rules
* Notification settings
* Theme settings
* Roles and permissions
* Data export
* Privacy settings

Support English, Marathi and Hindi localization using resource files.

Default currency: INR.

Default time zone: Asia/Kolkata.

33. Support Ticket Management

Implement:

* Create support ticket
* Ticket category
* Priority
* Description
* Attachments
* Ticket assignment
* Ticket replies
* Ticket history
* Open status
* In-progress status
* Resolved status
* Closed status
* Reopen ticket
* Support notifications
* FAQ
* Help center

34. Database Design

Create a normalized SQL Server database.

Include:

* Primary keys
* Foreign keys
* Unique constraints
* Check constraints
* Appropriate indexes
* TenantId
* BranchId
* CreatedBy
* CreatedDate
* ModifiedBy
* ModifiedDate
* RowVersion for concurrency where needed
* Soft deletion for appropriate master records

Use immutable or auditable transaction records for invoices, payments, inventory movements and payroll.

Use decimal types for monetary values.

Store timestamps consistently and display them in the configured local time zone.

Create EF Core migrations, database creation scripts, seed scripts and an ER diagram.

Do not use EnsureCreated as the production migration strategy.

35. Security Requirements

Implement:

* HTTPS
* Secure authentication cookies
* CSRF protection
* XSS prevention
* SQL injection prevention
* Input validation
* Output encoding
* Secure file uploads
* File type and size validation
* Rate limiting
* Brute-force protection
* Password policies
* Secure password hashing
* Tenant isolation
* Branch authorization
* Role authorization
* Permission authorization
* Subscription authorization
* IDOR prevention
* Secure API endpoints
* Security headers
* Audit logging
* Secret management
* Sensitive data protection
* Privacy controls
* Error handling

Never hardcode production credentials.

Never expose connection strings, API secrets or sensitive exception details.

Follow OWASP security guidance.

36. Audit Logs

Track important activities:

* Login
* Logout
* Failed login
* User creation
* Permission changes
* Subscription changes
* Invoice creation
* Invoice cancellation
* Refund
* Payment
* Stock adjustment
* Stock transfer
* Salary generation
* Payroll approval
* Theme changes
* Settings changes
* Data exports

Record user, tenant, branch, timestamp, action, affected entity and relevant old/new values.

Do not log passwords, payment secrets or unnecessary private data.

37. Backup and Recovery

Implement:

* Database backup procedures
* Scheduled backup configuration
* Backup history
* Backup failure notifications
* Secure backup storage configuration
* Database restore documentation
* Tenant data export
* Disaster recovery documentation
* Restore verification procedures

Restrict backup and restore operations to authorized administrators.

38. Performance and Reliability

Implement:

* Server-side pagination
* Efficient LINQ queries
* AsNoTracking for appropriate read queries
* Database indexes
* Async database operations
* Caching with tenant-safe cache keys
* Optimized static assets
* Image optimization
* Background job processing
* Global exception handling
* Structured logging
* Health checks
* Request correlation IDs
* Concurrency handling
* Transaction management

Avoid N+1 queries and unnecessary database calls.

39. Mobile and Desktop Compatibility

Make every screen responsive.

Support:

* Desktop
* Laptop
* Tablet
* Android
* iPhone Safari
* Chrome
* Edge

Implement a PWA with:

* App manifest
* Application icons
* Add to Home Screen support
* Installable experience where supported
* Safe static asset caching
* Network failure handling

Do not cache sensitive tenant data insecurely.

Do not claim offline transaction support unless synchronization and conflict resolution are fully implemented and tested.

40. Complete Testing Requirements

Do not skip testing.

Create and execute:

Unit Tests

* Billing calculations
* GST calculations
* Discounts
* Refund calculations
* Stock calculations
* Salary calculations
* Commission calculations
* Loyalty calculations
* Membership validation
* Subscription validation
* Proration
* Appointment availability

Integration Tests

* Database operations
* Authentication
* Salon registration
* Staff creation
* Appointment booking
* Billing
* Inventory deduction
* Purchase posting
* Payment processing
* Subscription activation
* Subscription expiry
* Branch restrictions
* Theme persistence
* Background jobs

Security Tests

* Cross-tenant data access
* Cross-branch data access
* Unauthorized module access
* Unauthorized staff access
* Expired subscription access
* Subscription limit bypass
* CSRF protection
* Invalid input
* Malicious file upload
* Duplicate payment webhooks
* IDOR vulnerabilities

UI Tests

Use Playwright to test:

* Super Admin login
* Owner login
* Employee login
* Customer login
* Salon registration
* Subscription creation
* Appointment creation
* POS billing
* Barcode lookup
* Inventory management
* Attendance
* Payroll
* Customer booking
* Theme customization
* Mobile navigation
* Desktop navigation
* Error states

Concurrency Tests

Test:

* Simultaneous appointment booking
* Simultaneous product billing
* Duplicate payment callbacks
* Concurrent stock updates
* Duplicate payroll processing

Run all tests and fix failures.

Generate a test report with actual passed, failed and skipped test counts.

Do not fabricate test results.

41. Production Deployment

Provide:

* Development configuration
* Staging configuration
* Production configuration
* Dockerfile
* Docker Compose
* SQL Server configuration
* IIS deployment guide
* Windows Server deployment guide
* HTTPS configuration guide
* Environment variable examples
* Database migration commands
* Health check endpoints
* Logging configuration
* Backup configuration
* CI/CD pipeline
* GitHub Actions build and test workflow
* Deployment checklist
* Rollback instructions

42. Demo and Seed Data

Provide realistic development-only seed data:

* Super Admin
* Two independent salon tenants
* Multiple branches
* Owners
* Employees
* Customers
* Services
* Products
* Appointments
* Membership plans
* Subscription plans
* Sample invoices
* Attendance records

Do not seed predictable production passwords.

Provide a secure initial Super Admin bootstrap process.

43. Documentation

Create:

* README.md
* Installation guide
* Project architecture document
* Database documentation
* ER diagram
* Module-wise functionality documentation
* User manual
* Super Admin manual
* Salon Owner manual
* Employee manual
* Deployment guide
* API documentation where applicable
* Testing report
* Security checklist
* External integration setup guide
* Troubleshooting guide
* Subscription configuration guide
* Theme customization guide

44. Mandatory End-to-End Business Workflows

Verify these complete workflows:

1. Super Admin creates a custom subscription plan.
2. Super Admin registers a new salon and owner.
3. Owner logs in and configures salon branding.
4. Owner creates branches, staff, services and products.
5. Owner configures staff permissions.
6. Employee logs in and checks in.
7. Customer books an appointment online.
8. Employee starts and completes the service.
9. Owner or cashier creates an invoice.
10. Customer completes payment.
11. Inventory is automatically updated.
12. Employee commission is calculated.
13. Customer loyalty points are updated.
14. Financial reports reflect the transaction.
15. Payroll is generated from attendance and commission.
16. Owner changes the theme and the changes persist.
17. Subscription expires and restricted operations are blocked.
18. Subscription is renewed and authorized access is restored.
19. Another salon cannot access any of the first salon’s data.
20. Refunds correctly reverse applicable financial, stock, loyalty and commission transactions.

45. Execution Instructions

Do not stop after creating the project structure.

Do not provide only explanations or code snippets.

Create all actual project files in the workspace.

First inspect the existing project and development environment.

Create a requirement traceability matrix covering every module in this prompt.

Maintain an implementation checklist and continue implementing until all feasible requirements are completed.

Install or configure required development dependencies where permitted.

Run:

dotnet restore
dotnet build --configuration Release
dotnet test --configuration Release

Run EF Core migrations against a test SQL Server database.

Run the application.

Execute integration tests and Playwright UI tests.

Inspect desktop and mobile screenshots.

Fix compilation errors, runtime errors, UI issues, security issues and failed tests.

Do not silently remove modules to make the build pass.

Do not leave placeholder buttons, fake reports, TODO business logic, NotImplementedException or hardcoded dashboard statistics.

Where third-party credentials or infrastructure are required, implement the complete integration, provide test-mode support where possible, and document exactly what remains to be verified.

Use reasonable defaults for minor decisions and document them. Ask questions only when essential information or authorization is missing.

Do not stop after each module to ask for confirmation.

46. Final Acceptance Criteria

The final delivery must contain:

* Complete ASP.NET Core MVC source code
* All required modules
* All four portals
* Premium approved UI
* Dynamic themes
* Dynamic subscriptions
* Secure multi-tenant architecture
* SQL Server database migrations
* Responsive mobile and desktop layouts
* Actual business logic
* Automated tests
* Actual test execution report
* Deployment configuration
* Complete documentation
* Production readiness checklist
* Requirement traceability matrix
* List of unresolved issues, if any
* Final ZIP containing the complete solution

Only describe the software as production-ready when the required build, database, functional, integration, security and UI tests have actually passed and all release-blocking issues have been resolved.

Do not claim unverified functionality is complete.

Start implementation now. Work on the complete application, not another starter project.
</pasted_content id="09e6">
