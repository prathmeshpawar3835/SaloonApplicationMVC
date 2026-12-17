using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SalonMitra.Application.BusinessLogic;
using SalonMitra.Domain.Entities;
using SalonMitra.Domain.Enums;
using SalonMitra.Domain.Interfaces;
using SalonMitra.Infrastructure.Data;
using SalonMitra.Infrastructure.Identity;
using SalonMitra.Infrastructure.Services;
using SalonMitra.Web.Infrastructure;

namespace SalonMitra.Web.Controllers;

// Front desk screens, shared by owners and staff who hold the matching permission.

public record AppointmentBoard(DateOnly Date, IReadOnlyList<Appointment> Rows, IReadOnlyList<Branch> Branches,
    IReadOnlyList<Customer> Customers, IReadOnlyList<Employee> Staff, IReadOnlyList<SalonService> Services);

[Authorize(Policy = Policies.Appointments), RequireFeature(Features.Appointments)]
public class AppointmentsController(AppDbContext db, AppointmentService appointments, SalonClock clock, ITenantContext tenant, SubscriptionService subscriptions) : Controller
{
    public async Task<IActionResult> Index(DateOnly? date, string? view, int? staffId, CancellationToken ct)
    {
        var day = date ?? clock.Today;
        var first = view switch { "week" => day.AddDays(-(((int)day.DayOfWeek + 6) % 7)), "month" => new DateOnly(day.Year, day.Month, 1), _ => day };
        var days = view switch { "week" => 7, "month" => DateTime.DaysInMonth(day.Year, day.Month), _ => 1 };
        ViewBag.View = view is "week" or "month" ? view : "day";
        ViewBag.StaffId = staffId;
        ViewBag.FirstDay = first;
        var from = clock.ToUtc(first.ToDateTime(TimeOnly.MinValue));
        var to = clock.ToUtc(first.AddDays(days).ToDateTime(TimeOnly.MinValue));
        var staff = await db.Employees.AsNoTracking().Include(e => e.Branch).Where(e => e.IsActive).OrderBy(e => e.FullName).ToListAsync(ct);
        if (staffId is int selected && !staff.Any(e => e.Id == selected)) return NotFound();
        var rows = await db.Appointments.AsNoTracking().Include(a => a.Customer).Include(a => a.Employee).Include(a => a.Branch)
            .Include(a => a.Items).ThenInclude(i => i.Service)
            .Where(a => a.StartUtc >= from && a.StartUtc < to && (staffId == null || a.EmployeeId == staffId))
            .OrderBy(a => a.StartUtc).ToListAsync(ct);
        var mine = tenant.BranchId;
        var dayStart = clock.ToUtc(clock.Today.ToDateTime(TimeOnly.MinValue));
        var dayEnd = clock.ToUtc(clock.Today.AddDays(1).ToDateTime(TimeOnly.MinValue));
        ViewBag.Queue = await db.Appointments.AsNoTracking().Include(a => a.Customer).Include(a => a.Employee).Include(a => a.Items).ThenInclude(i => i.Service)
            .Where(a => a.StartUtc >= dayStart && a.StartUtc < dayEnd && (a.Status == AppointmentStatus.Waiting || a.Status == AppointmentStatus.CheckedIn))
            .OrderBy(a => a.StartUtc).ToListAsync();
        return View(new AppointmentBoard(day, rows,
            await db.Branches.AsNoTracking().Where(b => b.IsActive && (mine == null || b.Id == mine)).ToListAsync(),
            await db.Customers.AsNoTracking().OrderBy(c => c.FullName).Take(1000).ToListAsync(),
            staff,
            await db.Services.AsNoTracking().Where(s => s.IsActive).OrderBy(s => s.Name).ToListAsync()));
    }

    [HttpPost]
    public async Task<IActionResult> Book(int branchId, int customerId, int employeeId, DateTime start, List<int> serviceIds, string? notes)
    {
        var a = await appointments.BookAsync(new BookingRequest(branchId, customerId, employeeId, start, serviceIds, notes));
        TempData["Success"] = "Appointment booked.";
        return RedirectToAction(nameof(Index), new { date = clock.ToLocal(a.StartUtc).ToString("yyyy-MM-dd") });
    }

    /// <summary>A customer at the counter: an existing one, or a new one from name and mobile.</summary>
    [HttpPost]
    public async Task<IActionResult> WalkIn(int branchId, int? customerId, string? name, string? mobile, int? employeeId, List<int> serviceIds, string? notes)
    {
        var id = customerId;
        if (id is null)
        {
            mobile = (mobile ?? "").Trim();
            if (string.IsNullOrWhiteSpace(name) || !System.Text.RegularExpressions.Regex.IsMatch(mobile, @"^\+?[0-9]{10,14}$"))
                throw new BusinessException("Choose a customer, or enter a name and a mobile number of 10 to 14 digits.");
            id = (await db.Customers.FirstOrDefaultAsync(c => c.Mobile == mobile))?.Id;
            if (id is null)
            {
                await subscriptions.EnsureWithinLimitAsync(tenant.TenantId!.Value, s => s.MaxCustomers, await db.Customers.CountAsync(), "customers");
                var customer = new Customer { FullName = name.Trim(), Mobile = mobile };
                db.Customers.Add(customer);
                await db.SaveChangesAsync();
                id = customer.Id;
            }
        }
        await appointments.WalkInAsync(branchId, id.Value, employeeId, serviceIds, notes);
        TempData["Success"] = "Added to the waiting queue.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> Reschedule(int id, DateTime start, string? view, int? staffId)
    {
        var a = await appointments.RescheduleAsync(id, start);
        TempData["Success"] = "Appointment moved.";
        return RedirectToAction(nameof(Index), new { date = clock.ToLocal(a.StartUtc).ToString("yyyy-MM-dd"), view, staffId });
    }

    [HttpPost]
    public async Task<IActionResult> Status(int id, AppointmentStatus status, DateOnly date)
    {
        await appointments.SetStatusAsync(id, status);
        return RedirectToAction(nameof(Index), new { date = date.ToString("yyyy-MM-dd") });
    }
}

public record CustomerHistory(Customer Customer, IReadOnlyList<Appointment> Appointments, IReadOnlyList<Invoice> Invoices, IReadOnlyList<CustomerMembership> Memberships);

public class CustomerInput
{
    public int Id { get; set; }
    [Required, StringLength(100), Display(Name = "Name")] public string FullName { get; set; } = "";
    [Required, RegularExpression(@"^\+?[0-9]{10,14}$", ErrorMessage = "Enter a mobile number of 10 to 14 digits.")] public string Mobile { get; set; } = "";
    [EmailAddress] public string? Email { get; set; }
    [Display(Name = "Date of birth")] public DateOnly? DateOfBirth { get; set; }
    [StringLength(1000), Display(Name = "Preferences and allergy notes")] public string? Notes { get; set; }
    [Display(Name = "Agrees to marketing messages")] public bool MarketingOptIn { get; set; }
    [StringLength(20)] public string? Gender { get; set; }
    public DateOnly? Anniversary { get; set; }
    [StringLength(300)] public string? Address { get; set; }
    [StringLength(500)] public string? AllergyNotes { get; set; }
    [StringLength(1000)] public string? PrivateNotes { get; set; }
    [StringLength(200)] public string? Tags { get; set; }
    [StringLength(60)] public string? GroupName { get; set; }
    [StringLength(20)] public string? ReferrerMobile { get; set; }
    public bool NoSms { get; set; }
    public bool NoWhatsApp { get; set; }
    public bool NoEmail { get; set; }
}

[Authorize(Policy = Policies.Customers), RequireFeature(Features.Customers)]
public class CustomersController(AppDbContext db, SubscriptionService subscriptions, PortalService portal, CustomerService customers, FileService files, LedgerService ledger, ITenantContext tenant) : Controller
{
    private bool Owner => User.IsInRole(SalonMitra.Infrastructure.Identity.Roles.Owner);

    [HttpPost, Authorize(Roles = SalonMitra.Infrastructure.Identity.Roles.Owner)]
    public async Task<IActionResult> Delete(int id)
    {
        var customer = await db.Customers.SingleOrDefaultAsync(c => c.Id == id);
        if (customer is null) return NotFound();
        if (await LedgerService.DuesAsync(db, id) > 0) throw new BusinessException("This customer still owes money. Collect it first.");
        // The number is freed so the person can be added again; the name stays on old bills.
        (customer.IsDeleted, customer.Mobile, customer.Email, customer.PasswordHash, customer.ReferralCode, customer.PortalVerified) = (true, $"del{customer.Id}", null, null, null, false);
        db.Audit("Customer deleted", customer.FullName);
        await db.SaveChangesAsync();
        TempData["Success"] = "Customer removed. Past bills keep their name.";
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> History(int id)
    {
        var customer = await db.Customers.SingleOrDefaultAsync(c => c.Id == id);
        if (customer is null) return NotFound();
        if (customer.ReferralCode is null) { await db.EnsureReferralCodeAsync(customer); await db.SaveChangesAsync(); }
        ViewBag.Referrer = customer.ReferredById is int r ? await db.Customers.Where(c => c.Id == r).Select(c => c.FullName).SingleOrDefaultAsync() : null;
        ViewBag.Points = await db.LoyaltyTransactions.AsNoTracking().Where(t => t.CustomerId == id).OrderByDescending(t => t.Id).Take(30).ToListAsync();
        ViewBag.Feedback = await db.Feedback.AsNoTracking().Where(f => f.CustomerId == id).OrderByDescending(f => f.Id).Take(20).ToListAsync();
        ViewBag.Reviews = await db.Reviews.AsNoTracking().Where(f => f.CustomerId == id).OrderByDescending(f => f.Id).Take(20).ToListAsync();
        var bills = db.Invoices.Where(i => i.CustomerId == id && i.Status == InvoiceStatus.Finalized);
        ViewBag.Spent = await bills.SumAsync(i => i.Total - i.Credited);
        ViewBag.Due = await LedgerService.DuesAsync(db, id);
        ViewBag.Payments = await db.Payments.AsNoTracking().Where(p => db.Invoices.Any(i => i.Id == p.InvoiceId && i.CustomerId == id)).OrderByDescending(p => p.Id).Take(30).ToListAsync();
        ViewBag.Used = await db.InvoiceLines.AsNoTracking().Where(l => l.MembershipId != null && bills.Any(i => i.Id == l.InvoiceId)).OrderByDescending(l => l.Id).Take(30).ToListAsync();
        return View(new CustomerHistory(customer,
            await db.Appointments.AsNoTracking().Include(a => a.Employee).Include(a => a.Items).ThenInclude(i => i.Service).Where(a => a.CustomerId == id).OrderByDescending(a => a.StartUtc).Take(50).ToListAsync(),
            await db.Invoices.AsNoTracking().Where(i => i.CustomerId == id).OrderByDescending(i => i.Id).Take(50).ToListAsync(),
            await db.Memberships.AsNoTracking().Include(m => m.Plan).Where(m => m.CustomerId == id).OrderByDescending(m => m.Id).ToListAsync()));
    }

    /// <summary>The customer account book: every bill, payment, credit note and old-khata entry with a running balance.</summary>
    public async Task<IActionResult> Ledger(int id)
    {
        var statement = await ledger.StatementAsync(id);
        ViewBag.Wallet = await StoredValueService.WalletBalanceAsync(db, id);
        ViewBag.WalletHistory = await db.WalletEntries.AsNoTracking().Where(w => w.CustomerId == id).OrderByDescending(w => w.Id).Take(15).ToListAsync();
        var mine = tenant.BranchId;
        ViewBag.Branches = await db.Branches.AsNoTracking().Where(b => b.IsActive && (mine == null || b.Id == mine)).ToListAsync();
        return View(statement);
    }

    [HttpPost]
    public async Task<IActionResult> Receive(int id, PaymentMode mode, decimal amount, string? reference)
    {
        var told = await ledger.ReceiveAsync(id, mode, amount, reference);
        TempData["Success"] = $"Received {amount:0.00}: {string.Join("; ", told)}.";
        return RedirectToAction(nameof(Ledger), new { id });
    }

    [HttpPost, Authorize(Roles = SalonMitra.Infrastructure.Identity.Roles.Owner)]
    public async Task<IActionResult> SetLimit(int id, decimal? limit)
    {
        if (limit is < 0) throw new BusinessException("The limit cannot be negative.");
        var customer = await db.Customers.SingleOrDefaultAsync(c => c.Id == id);
        if (customer is null) return NotFound();
        customer.CreditLimit = limit is null or 0 ? null : BillingCalculator.Round(limit.Value);
        db.Audit("Credit limit", $"{customer.FullName}: {(customer.CreditLimit is decimal v ? v.ToString("0.00") : "none")}");
        await db.SaveChangesAsync();
        TempData["Success"] = customer.CreditLimit is null ? "Credit limit removed." : "Credit limit saved.";
        return RedirectToAction(nameof(Ledger), new { id });
    }

    private IActionResult Profile(int id, string message)
    {
        TempData["Success"] = message;
        return RedirectToAction(nameof(History), new { id });
    }

    [HttpPost]
    public async Task<IActionResult> OnlineAccess(int id, string password)
    {
        await portal.SetBySalonAsync(id, password);
        return Profile(id, "Online password set. Tell the customer to sign in with their mobile number.");
    }

    [HttpPost]
    public async Task<IActionResult> Feedback(int id, int? rating, string? text)
    {
        if (!await db.Customers.AnyAsync(c => c.Id == id)) return NotFound();
        if (string.IsNullOrWhiteSpace(text) || text.Length > 1000 || rating is < 1 or > 5) throw new BusinessException("Write what the customer said.");
        db.Feedback.Add(new CustomerFeedback { CustomerId = id, Rating = rating, Text = text.Trim() });
        await db.SaveChangesAsync();
        return Profile(id, "Feedback saved.");
    }

    [HttpPost]
    public async Task<IActionResult> Photo(int id, IFormFile? photo)
    {
        var customer = await db.Customers.SingleOrDefaultAsync(c => c.Id == id);
        if (customer is null) return NotFound();
        if (photo is null) throw new BusinessException("Choose a picture.");
        var tenantId = db.CurrentTenantId!.Value;
        var limit = (await subscriptions.GetStatusAsync(tenantId)).Current?.MaxStorageMb;
        customer.PhotoFileId = (await files.SaveAsync(tenantId, FileKinds.Customer, id, photo.FileName, photo.OpenReadStream(), limit)).Id;
        await db.SaveChangesAsync();
        return Profile(id, "Photo saved.");
    }

    public async Task<IActionResult> Index(string? q, int? id, int page = 1, string? gender = null, bool due = false, bool optedIn = false, string? sort = null)
    {
        var query = db.Customers.AsNoTracking();
        if (!string.IsNullOrEmpty(gender)) query = query.Where(c => c.Gender == gender);
        if (optedIn) query = query.Where(c => c.MarketingOptIn);
        if (due) query = query.Where(c => db.Invoices.Any(i => i.CustomerId == c.Id && i.Status == InvoiceStatus.Finalized && i.Total - i.Credited - i.Paid > 0)
            || db.LedgerEntries.Where(e => e.CustomerId == c.Id).Sum(e => e.Debit - e.Credit) > 0);
        (ViewBag.Gender, ViewBag.Due, ViewBag.OptedIn, ViewBag.Sort) = (gender, due, optedIn, sort);
        if (!string.IsNullOrWhiteSpace(q)) query = query.Where(c => c.FullName.Contains(q) || c.Mobile.Contains(q) || c.Tags!.Contains(q) || c.GroupName!.Contains(q));
        page = Math.Max(page, 1);
        ViewBag.Total = await query.CountAsync();
        (ViewBag.Query, ViewBag.Page) = (q, page);
        var c = id is null ? null : await db.Customers.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id);
        ViewBag.Input = c is null ? new CustomerInput() : new CustomerInput
        {
            Id = c.Id, FullName = c.FullName, Mobile = c.Mobile, Email = c.Email, DateOfBirth = c.DateOfBirth, Notes = c.Notes, MarketingOptIn = c.MarketingOptIn,
            Gender = c.Gender, Anniversary = c.Anniversary, Address = c.Address, AllergyNotes = c.AllergyNotes, PrivateNotes = Owner ? c.PrivateNotes : null,
            Tags = c.Tags, GroupName = c.GroupName, NoSms = c.NoSms, NoWhatsApp = c.NoWhatsApp, NoEmail = c.NoEmail
        };
        query = sort switch { "points" => query.OrderByDescending(x => x.LoyaltyPoints), "new" => query.OrderByDescending(x => x.Id), _ => query.OrderBy(x => x.FullName) };
        return View(await query.Skip((page - 1) * 20).Take(20).ToListAsync());
    }

    [HttpPost]
    public async Task<IActionResult> Save(CustomerInput i)
    {
        if (!ModelState.IsValid) throw new BusinessException(string.Join(" ", ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage)));
        var customer = i.Id == 0 ? new Customer() : await db.Customers.SingleOrDefaultAsync(c => c.Id == i.Id);
        if (customer is null) return NotFound();
        if (await db.Customers.AnyAsync(c => c.Mobile == i.Mobile && c.Id != i.Id)) throw new BusinessException("A customer with this mobile number already exists.");
        if (i.Id == 0)
        {
            var tenantId = db.CurrentTenantId!.Value;
            await subscriptions.EnsureWithinLimitAsync(tenantId, s => s.MaxCustomers, await db.Customers.CountAsync(), "customers");
            if (!string.IsNullOrWhiteSpace(i.ReferrerMobile))
                customer.ReferredById = await db.FindReferrerAsync(i.ReferrerMobile)
                    ?? throw new BusinessException("No customer has the referrer's mobile number.");
            db.Customers.Add(customer);
        }
        (customer.FullName, customer.Mobile, customer.Email) = (i.FullName.Trim(), i.Mobile, i.Email);
        (customer.DateOfBirth, customer.Notes, customer.MarketingOptIn) = (i.DateOfBirth, i.Notes, i.MarketingOptIn);
        (customer.Gender, customer.Anniversary, customer.Address, customer.AllergyNotes) = (i.Gender, i.Anniversary, i.Address, i.AllergyNotes);
        (customer.Tags, customer.GroupName, customer.NoSms, customer.NoWhatsApp, customer.NoEmail) = (i.Tags, i.GroupName, i.NoSms, i.NoWhatsApp, i.NoEmail);
        // Only the owner sees private notes, so only the owner's form may change them.
        if (Owner) customer.PrivateNotes = i.PrivateNotes;
        await db.SaveChangesAsync();
        TempData["Success"] = "Customer saved.";
        return RedirectToAction(nameof(Index));
    }

    private static readonly string[] Columns = ["Name", "Mobile", "Email", "Date of birth", "Anniversary", "Gender", "Tags", "Notes", "Marketing (yes/no)"];

    /// <summary>Also the import template: the same columns in the same order.</summary>
    [Authorize(Roles = SalonMitra.Infrastructure.Identity.Roles.Owner)]
    public async Task<IActionResult> Export()
    {
        var rows = await db.Customers.AsNoTracking().OrderBy(c => c.FullName).ToListAsync();
        using var book = new ClosedXML.Excel.XLWorkbook();
        var sheet = book.AddWorksheet("Customers");
        for (var c = 0; c < Columns.Length; c++) sheet.Cell(1, c + 1).Value = Columns[c];
        for (var r = 0; r < rows.Count; r++)
        {
            var x = rows[r];
            string?[] values = [x.FullName, x.Mobile, x.Email, x.DateOfBirth?.ToString("yyyy-MM-dd"), x.Anniversary?.ToString("yyyy-MM-dd"), x.Gender, x.Tags, x.Notes, x.MarketingOptIn ? "yes" : "no"];
            // Stored as text, so nothing typed into a name runs as a formula.
            for (var c = 0; c < values.Length; c++) sheet.Cell(r + 2, c + 1).SetValue(values[c] ?? "");
        }
        sheet.Row(1).Style.Font.Bold = true;
        sheet.Columns().AdjustToContents(1, 100);
        using var stream = new MemoryStream();
        book.SaveAs(stream);
        db.Audit("Customers exported", $"{rows.Count}");
        await db.SaveChangesAsync();
        return File(stream.ToArray(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "customers.xlsx");
    }

    [HttpPost, Authorize(Roles = SalonMitra.Infrastructure.Identity.Roles.Owner), RequestSizeLimit(3 * 1024 * 1024)]
    public async Task<IActionResult> Import(IFormFile? file)
    {
        if (file is null || file.Length > 2 * 1024 * 1024) throw new BusinessException("Choose an Excel file of up to 2 MB.");
        var rows = new List<ImportRow>();
        try
        {
            using var book = new ClosedXML.Excel.XLWorkbook(file.OpenReadStream());
            foreach (var row in book.Worksheet(1).RowsUsed().Skip(1).Take(5001))
            {
                string Text(int c) => row.Cell(c).GetFormattedString().Trim();
                DateOnly? Day(int c) => row.Cell(c).TryGetValue(out DateTime d) && d.Year > 1900 ? DateOnly.FromDateTime(d) : null;
                rows.Add(new(Text(1), Text(2), Text(3), Day(4), Day(5), Text(6), Text(7), Text(8), Text(9).StartsWith('y') || Text(9).StartsWith('Y')));
            }
        }
        catch (Exception ex) when (ex is not BusinessException) { throw new BusinessException("That file could not be read. Save it as .xlsx and try again."); }
        var result = await customers.ImportAsync(rows);
        TempData["Success"] = $"{result.Added} customers added, {result.Skipped} already on file. {string.Join(" ", result.Problems)}";
        return RedirectToAction(nameof(Index));
    }

    [Authorize(Roles = SalonMitra.Infrastructure.Identity.Roles.Owner)]
    public async Task<IActionResult> Duplicates() => View(await customers.DuplicatesAsync());

    [HttpPost, Authorize(Roles = SalonMitra.Infrastructure.Identity.Roles.Owner)]
    public async Task<IActionResult> Merge(int keepId, int removeId)
    {
        await customers.MergeAsync(keepId, removeId);
        TempData["Success"] = "Records merged.";
        return RedirectToAction(nameof(Duplicates));
    }
}

public class BillForm
{
    public Guid RequestId { get; set; }
    public int BranchId { get; set; }
    public int? CustomerId { get; set; }
    public int? AppointmentId { get; set; }
    public decimal InvoiceDiscount { get; set; }
    public List<BillItem> Items { get; set; } = [];
    public List<BillPayment> Payments { get; set; } = [];
    public string? CouponCode { get; set; }
    public int RedeemPoints { get; set; }
    public bool UseMembership { get; set; }
    public decimal DiscountPercent { get; set; }
    public bool InterState { get; set; }
    public int? HeldId { get; set; }

    public BillRequest ToRequest() => new(RequestId, BranchId, CustomerId, AppointmentId, Items, InvoiceDiscount, Payments, CouponCode, RedeemPoints, UseMembership, DiscountPercent, InterState);
}

public record PosScreen(Guid RequestId, int BranchId, IReadOnlyList<Branch> Branches, IReadOnlyList<Customer> Customers,
    IReadOnlyList<Employee> Staff, IReadOnlyList<SalonService> Services, IReadOnlyList<Product> Products,
    Appointment? Appointment, IReadOnlyList<MembershipPlan> Memberships);

[Authorize(Policy = Policies.Billing), RequireFeature(Features.Billing)]
public partial class BillingController(AppDbContext db, BillingService billing, ITenantContext tenant, SalonMitra.Infrastructure.Services.SalonClock clock) : Controller
{
    public async Task<IActionResult> Index(int? branchId, int? appointmentId, int? heldId, int? customerId, int? planId)
    {
        (ViewBag.CustomerId, ViewBag.PlanId) = (customerId, planId);
        var mine = tenant.BranchId;
        var held = heldId is null ? null : await db.HeldBills.AsNoTracking().SingleOrDefaultAsync(h => h.Id == heldId && (mine == null || h.BranchId == mine));
        var saved = held is null ? null : System.Text.Json.JsonSerializer.Deserialize<BillForm>(held.Payload);
        if (held is not null) (branchId, appointmentId) = (held.BranchId, saved!.AppointmentId);
        var branches = await db.Branches.AsNoTracking().Where(b => b.IsActive && (mine == null || b.Id == mine)).ToListAsync();
        var appointment = appointmentId is null ? null : await db.Appointments.AsNoTracking().Include(a => a.Items).SingleOrDefaultAsync(a => a.Id == appointmentId);
        var selected = appointment?.BranchId ?? (branches.Any(b => b.Id == branchId) ? branchId!.Value : branches.FirstOrDefault()?.Id ?? 0);
        ViewBag.Held = await db.HeldBills.AsNoTracking().Where(h => h.BranchId == selected).OrderByDescending(h => h.Id).Take(30).ToListAsync();
        ViewBag.Resume = saved;
        ViewBag.HeldId = held?.Id;
        var local = await db.ServiceBranches.AsNoTracking().Where(x => x.BranchId == selected).ToDictionaryAsync(x => x.ServiceId);
        var services = (await db.Services.AsNoTracking().Where(s => s.IsActive).OrderBy(s => s.Name).ToListAsync())
            .Where(s => local.GetValueOrDefault(s.Id)?.Available ?? true).ToList();
        foreach (var s in services) s.Price = local.GetValueOrDefault(s.Id)?.Price ?? s.Price;
        return View(new PosScreen(Guid.NewGuid(), selected, branches,
            await db.Customers.AsNoTracking().OrderBy(c => c.FullName).Take(1000).ToListAsync(),
            await db.Employees.AsNoTracking().Where(e => e.IsActive && e.BranchId == selected).ToListAsync(),
            services,
            await db.Products.AsNoTracking().Where(p => p.IsActive).OrderBy(p => p.Name).ToListAsync(),
            appointment,
            await db.MembershipPlans.AsNoTracking().Where(p => p.IsActive).OrderBy(p => p.Name).ToListAsync()));
    }

    [HttpPost]
    public async Task<IActionResult> Preview(BillForm form)
    {
        try
        {
            var r = await billing.PreviewAsync(form.ToRequest());
            var advance = form.AppointmentId is int a ? await db.Appointments.Where(x => x.Id == a).Select(x => x.AdvancePaid).SingleOrDefaultAsync() : 0;
            return Json(new { r.SubTotal, r.Discount, r.Taxable, r.Cgst, r.Sgst, r.Total, igst = form.InterState ? r.Cgst + r.Sgst : 0, form.InterState, advance = Math.Min(advance, r.Total) });
        }
        catch (BusinessException ex) { return BadRequest(new { error = ex.Message }); }
    }

    [HttpPost]
    public async Task<IActionResult> Create(BillForm form)
    {
        var invoice = await billing.CreateAsync(form.ToRequest());
        if (form.HeldId is int heldId) await db.HeldBills.Where(h => h.Id == heldId).ExecuteDeleteAsync();
        TempData["Success"] = $"{invoice.Number} saved.";
        return RedirectToAction(nameof(Invoice), new { id = invoice.Id });
    }

    public async Task<IActionResult> History(string? q, InvoiceStatus? status, DateOnly? from, DateOnly? to, bool due = false, int page = 1)
    {
        var query = db.Invoices.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(q)) query = query.Where(i => i.Number.Contains(q) || (i.Customer != null && (i.Customer.FullName.Contains(q) || i.Customer.Mobile.Contains(q))));
        if (status is InvoiceStatus s) query = query.Where(i => i.Status == s);
        if (from is DateOnly f) { var start = clock.ToUtc(f.ToDateTime(TimeOnly.MinValue)); query = query.Where(i => i.CreatedDate >= start); }
        if (to is DateOnly t) { var end = clock.ToUtc(t.AddDays(1).ToDateTime(TimeOnly.MinValue)); query = query.Where(i => i.CreatedDate < end); }
        if (due) query = query.Where(i => i.Status == InvoiceStatus.Finalized && i.Total - i.Credited - i.Paid > 0);
        page = Math.Max(1, page);
        (ViewBag.Q, ViewBag.Status, ViewBag.From, ViewBag.To, ViewBag.Due, ViewBag.Page, ViewBag.Total) = (q, status, from, to, due, page, await query.CountAsync());
        return View(await query.Include(i => i.Customer).Include(i => i.Branch).OrderByDescending(i => i.Id).Skip((page - 1) * 25).Take(25).ToListAsync());
    }

    public async Task<IActionResult> Invoice(int id)
    {
        var invoice = await db.Invoices.AsNoTracking().Include(i => i.Lines).Include(i => i.Payments).Include(i => i.Customer).Include(i => i.Branch)
            .SingleOrDefaultAsync(i => i.Id == id);
        if (invoice is null) return NotFound();
        ViewBag.Salon = await db.Tenants.AsNoTracking().SingleAsync(t => t.Id == invoice.TenantId);
        ViewBag.Notes = await db.CreditNotes.AsNoTracking().Include(n => n.Lines).Where(n => n.InvoiceId == id).OrderBy(n => n.Id).ToListAsync();
        return View(invoice);
    }

    [HttpPost]
    public async Task<IActionResult> Collect(int id, PaymentMode mode, decimal amount, string? reference)
    {
        await billing.CollectAsync(id, mode, amount, reference);
        TempData["Success"] = "Payment recorded.";
        return RedirectToAction(nameof(Invoice), new { id });
    }

    [HttpPost, Authorize(Roles = Roles.Owner)]
    public async Task<IActionResult> Refund(int id, PaymentMode mode)
    {
        await billing.RefundAsync(id, mode);
        TempData["Success"] = "Invoice refunded.";
        return RedirectToAction(nameof(Invoice), new { id });
    }
}
