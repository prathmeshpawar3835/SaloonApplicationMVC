using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using SalonMitra.Application.BusinessLogic;
using SalonMitra.Domain.Entities;
using SalonMitra.Domain.Enums;
using SalonMitra.Infrastructure.Data;
using SalonMitra.Infrastructure.Services;
using SalonMitra.Web.Infrastructure;

namespace SalonMitra.Web.Controllers;

public record BookScreen(IReadOnlyList<Branch> Branches, IReadOnlyList<SalonService> Services, IReadOnlyList<Employee> Staff,
    int BranchId, List<int> ServiceIds, int? EmployeeId, DateOnly Date, IReadOnlyList<Slot>? Slots);

public record MineScreen(IReadOnlyList<Appointment> Upcoming, IReadOnlyList<Appointment> Past, IReadOnlyList<Invoice> Invoices,
    IReadOnlyList<CustomerMembership> Memberships);

/// <summary>The salon's public booking pages at /book/{salon}. Customers sign in with their mobile number.</summary>
[Route("book/{slug}")]
public class BookController(AppDbContext db, AppointmentService appointments, PortalService portal, SubscriptionService subscriptions, SalonClock clock, WaitlistService waitlist) : Controller
{
    public const string Scheme = "Customer";
    private const int MaxUpcoming = 3;

    private Tenant _salon = null!;
    private Customer? _me;

    public override async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var slug = RouteData.Values["slug"] as string;
        var salon = await db.Tenants.AsNoTracking().SingleOrDefaultAsync(t => t.Slug == slug && t.Status == TenantStatus.Active);
        if (salon is null) { context.Result = NotFound(); return; }
        // From here on every query and write is limited to this salon.
        HttpContext.Items[HttpTenantContext.PortalTenant] = salon.Id;
        _salon = salon;
        ViewBag.Salon = salon;

        var status = await subscriptions.GetStatusAsync(salon.Id);
        if (!salon.OnlineBookingEnabled || !status.AllowsChanges || !status.Has(Features.Appointments) || !status.Has(Features.OnlineBooking))
        {
            context.Result = View("Closed");
            return;
        }

        var auth = await HttpContext.AuthenticateAsync(Scheme);
        if (auth.Succeeded && auth.Principal.FindFirstValue("salon") == salon.Id.ToString()
            && int.TryParse(auth.Principal.FindFirstValue("customer"), out var id))
        {
            var me = await db.Customers.AsNoTracking().SingleOrDefaultAsync(c => c.Id == id);
            // A password change signs out older sessions.
            if (me?.PasswordHash is not null && auth.Principal.FindFirstValue("stamp") == Stamp(me) && (auth.Principal.FindFirstValue("sv") ?? "0") == me.SessionVersion.ToString()) _me = me;
        }
        ViewBag.Me = _me;
        await next();
    }

    internal static string Stamp(Customer c) => c.PasswordHash![^16..];

    private Task SignAsync(Customer c) => HttpContext.SignInAsync(Scheme, new ClaimsPrincipal(new ClaimsIdentity(
        [new Claim("customer", c.Id.ToString()), new Claim("salon", _salon.Id.ToString()), new Claim("stamp", Stamp(c)), new Claim("sv", c.SessionVersion.ToString())], Scheme)));

    private IActionResult Back(string action, string? returnUrl = null)
    {
        if (returnUrl is not null && Url.IsLocalUrl(returnUrl)) return LocalRedirect(returnUrl);
        return RedirectToAction(action, new { slug = _salon.Slug });
    }

    [HttpGet("")]
    public async Task<IActionResult> Index(int? branchId, [FromQuery] List<int> serviceIds, int? employeeId, DateOnly? date)
    {
        var branches = await db.Branches.AsNoTracking().Where(b => b.IsActive).OrderBy(b => b.Id).ToListAsync();
        var branch = branches.FirstOrDefault(b => b.Id == branchId) ?? branches.FirstOrDefault();
        var day = date ?? clock.Today;
        var last = clock.Today.AddDays(_salon.BookingDaysAhead);
        IReadOnlyList<Slot>? slots = null;
        if (branch is not null && serviceIds.Count > 0 && date is not null)
            slots = day < clock.Today || day > last ? [] : await appointments.SlotsAsync(branch.Id, day, serviceIds, employeeId);
        ViewBag.Last = last;
        var local = await db.ServiceBranches.AsNoTracking().IgnoreQueryFilters().Where(x => x.TenantId == _salon.Id && x.BranchId == (branch == null ? 0 : branch.Id)).ToDictionaryAsync(x => x.ServiceId);
        var services = (await db.Services.AsNoTracking().Where(s => s.IsActive).OrderBy(s => s.Category).ThenBy(s => s.Name).ToListAsync())
            .Where(s => local.GetValueOrDefault(s.Id)?.Available ?? true).ToList();
        foreach (var s in services) s.Price = local.GetValueOrDefault(s.Id)?.Price ?? s.Price;
        var reviews = await db.Reviews.AsNoTracking().IgnoreQueryFilters().Where(r => r.TenantId == _salon.Id).OrderByDescending(r => r.Id).Take(6).Select(r => new { r.Rating, r.Comment, Name = r.Customer!.FullName }).ToListAsync();
        ViewBag.Reviews = reviews.Select(r => (r.Name.Split(' ')[0], r.Rating, r.Comment)).ToList();
        ViewBag.Average = await db.Reviews.IgnoreQueryFilters().Where(r => r.TenantId == _salon.Id).Select(r => (double?)r.Rating).AverageAsync();
        ViewBag.Gallery = await db.Files.AsNoTracking().Where(f => f.TenantId == _salon.Id && f.Kind == FileKinds.Gallery).OrderByDescending(f => f.Id).Select(f => f.Id).Take(12).ToListAsync();
        return View(new BookScreen(branches,
            services,
            await db.Employees.AsNoTracking().Where(e => e.IsActive && e.BranchId == (branch == null ? 0 : branch.Id)).OrderBy(e => e.FullName).ToListAsync(),
            branch?.Id ?? 0, serviceIds, employeeId, day, slots));
    }

    /// <summary>Jumps to the first day that has a free time for the chosen services. Booking still happens on the normal page, with its checks.</summary>
    [HttpGet("earliest")]
    public async Task<IActionResult> Earliest(int branchId, [FromQuery] List<int> serviceIds, int? employeeId)
    {
        if (serviceIds.Count == 0) { TempData["Error"] = "Tick the services you want first."; return RedirectToAction(nameof(Index), new { slug = _salon.Slug, branchId }); }
        var first = (await appointments.EarliestAsync(branchId, serviceIds, _salon.BookingDaysAhead, employeeId, 1)).Select(f => ((DateOnly Date, Slot Slot)?)f).FirstOrDefault();
        if (first is null) { TempData["Error"] = "No free time in the coming days. You can join the waiting list."; return RedirectToAction(nameof(Index), new { slug = _salon.Slug, branchId, serviceIds, employeeId, date = clock.Today }); }
        TempData["Success"] = $"The earliest free time is {first.Value.Date.ToString(Prefs.DayMonth)} at {first.Value.Slot.Time.ToString(Prefs.Time)}.";
        return RedirectToAction(nameof(Index), new { slug = _salon.Slug, branchId, serviceIds, employeeId, date = first.Value.Date });
    }

    /// <summary>"Book again": the same branch, services and stylist as an earlier visit, on the earliest free day.</summary>
    [HttpGet("again/{id:int}")]
    public async Task<IActionResult> Again(int id)
    {
        if (_me is null) return RedirectToAction(nameof(Login), new { slug = _salon.Slug });
        var old = await Visible().AsNoTracking().Include(a => a.Items).SingleOrDefaultAsync(a => a.Id == id) ?? throw new BusinessException("That visit was not found.");
        var services = old.Items.Select(i => i.ServiceId).Distinct().ToList();
        return RedirectToAction(nameof(Earliest), new { slug = _salon.Slug, branchId = old.BranchId, serviceIds = services, employeeId = old.EmployeeId });
    }

    [HttpGet("help")]
    public IActionResult Help(string? @for) => View("~/Views/Support/Help.cshtml", (object?)(@for ?? "Customer"));

    [HttpGet("terms")]
    public IActionResult Terms() => View("Policy", ("Terms and cancellation policy", _salon.CancellationPolicy
        ?? $"Bookings can be cancelled or moved up to {_salon.CancelNoticeHours} hours before the appointment. Please arrive a few minutes early; late arrivals may have to shorten the service."));

    [HttpGet("privacy")]
    public IActionResult Privacy() => View("Policy", ("Privacy policy", _salon.PrivacyPolicy
        ?? $"{_salon.Name} keeps your name, mobile number and visit history only to run your bookings and bills. We do not sell your details. Ask the salon to correct or delete them at any time."));

    [HttpPost("confirm"), EnableRateLimiting("login")]
    public async Task<IActionResult> Confirm(int branchId, List<int> serviceIds, int? employeeId, DateOnly date, TimeOnly time, string? notes, string? returnUrl)
    {
        if (_me is null) return RedirectToAction(nameof(Login), new { slug = _salon.Slug, returnUrl });
        if (date > clock.Today.AddDays(_salon.BookingDaysAhead)) throw new BusinessException("That date is too far ahead.");
        var now = clock.UtcNow;
        if (await db.Appointments.CountAsync(a => a.CustomerId == _me.Id && a.BookedOnline && a.StartUtc > now
                && (a.Status == AppointmentStatus.Confirmed || a.Status == AppointmentStatus.Pending)) >= MaxUpcoming)
            throw new BusinessException($"You can hold {MaxUpcoming} upcoming online bookings. Call the salon for more.");
        // The staff member is picked again now, in case the slot changed since the page was shown.
        var slot = (await appointments.SlotsAsync(branchId, date, serviceIds, employeeId)).FirstOrDefault(s => s.Time == time)
            ?? throw new BusinessException("That time has just been taken. Please choose another.");
        var a = await appointments.BookAsync(new BookingRequest(branchId, _me.Id, slot.EmployeeId, date.ToDateTime(time), serviceIds,
            notes is { Length: > 500 } ? notes[..500] : notes, Online: true));
        if (_salon.NotifyBooking) db.Notifications.Add(new Notification { Kind = "Booking", Title = $"Online booking: {_me.FullName}, {date.ToString(Prefs.DayMonth)} {time.ToString(Prefs.Time)}", Url = $"/Appointments?date={date:yyyy-MM-dd}" });
        await db.SaveChangesAsync();
        TempData["Success"] = $"Booked for {date.ToString(Prefs.DayMonth)} at {clock.ToLocal(a.StartUtc).ToString(Prefs.Time)}.";
        return Back(nameof(Mine));
    }

    /// <summary>A signed-in customer asks to be told when a slot opens in a time window on a day that is full.</summary>
    [HttpPost("waitlist"), EnableRateLimiting("login")]
    public async Task<IActionResult> JoinWaitlist(int branchId, List<int> serviceIds, int? employeeId, DateOnly date, TimeOnly from, TimeOnly to, string? returnUrl)
    {
        if (_me is null) return RedirectToAction(nameof(Login), new { slug = _salon.Slug, returnUrl });
        if (serviceIds.Count != 1) throw new BusinessException("Choose one service to wait for.");
        if (date > clock.Today.AddDays(_salon.BookingDaysAhead)) throw new BusinessException("That date is too far ahead.");
        if (await db.WaitlistEntries.CountAsync(w => w.CustomerId == _me.Id && w.Status == WaitlistStatus.Waiting && w.Date >= clock.Today) >= MaxUpcoming)
            throw new BusinessException($"You can wait for {MaxUpcoming} slots at a time. Call the salon for more.");
        await waitlist.AddAsync(branchId, _me.Id, serviceIds[0], employeeId, date, from, to, null, online: true);
        db.Notifications.Add(new Notification { Kind = "Booking", Title = $"{_me.FullName} joined the waitlist for {date.ToString(Prefs.DayMonth)}, {from.ToString(Prefs.Time)} to {to.ToString(Prefs.Time)}", Url = "/Waitlist" });
        await db.SaveChangesAsync();
        TempData["Success"] = "You are on the waiting list. The salon will contact you if a slot opens.";
        return Back(nameof(Mine));
    }

    [HttpGet("login")]
    public IActionResult Login(string? returnUrl)
    {
        (ViewBag.ReturnUrl, ViewBag.CanSendCode) = (returnUrl, portal.CodeChannel is not null);
        return View();
    }

    [HttpPost("login"), EnableRateLimiting("login")]
    public async Task<IActionResult> Login(string mobile, string password, string? returnUrl)
    {
        var customer = await portal.SignInAsync(mobile, password);
        if (customer is null)
        {
            TempData["Error"] = "The mobile number or password is not correct.";
            return RedirectToAction(nameof(Login), new { slug = _salon.Slug, returnUrl });
        }
        await SignAsync(customer);
        return Back(nameof(Mine), returnUrl);
    }

    [HttpPost("register"), EnableRateLimiting("login")]
    public async Task<IActionResult> Register(string name, string mobile, string password, bool marketing, string? returnUrl, string? referral)
    {
        var customer = await portal.RegisterAsync(name, mobile, password, referral);
        if (marketing)
        {
            (await db.Customers.SingleAsync(c => c.Id == customer.Id)).MarketingOptIn = true;
            await db.SaveChangesAsync();
        }
        await SignAsync(customer);
        return Back(nameof(Index), returnUrl);
    }

    [HttpPost("code"), EnableRateLimiting("login")]
    public async Task<IActionResult> Code(string mobile)
    {
        await portal.SendCodeAsync(mobile);
        TempData["Success"] = "If the salon knows this number, a code is on its way.";
        return RedirectToAction(nameof(Login), new { slug = _salon.Slug });
    }

    [HttpPost("password"), EnableRateLimiting("login")]
    public async Task<IActionResult> Password(string mobile, string code, string password)
    {
        await SignAsync(await portal.SetPasswordWithCodeAsync(mobile, code, password));
        return Back(nameof(Mine));
    }

    [HttpPost("codelogin"), EnableRateLimiting("login")]
    public async Task<IActionResult> CodeLogin(string mobile, string code, string? returnUrl)
    {
        await SignAsync(await portal.SignInWithCodeAsync(mobile, code));
        return Back(nameof(Mine), returnUrl);
    }

    [HttpPost("logout")]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync(Scheme);
        return Back(nameof(Index));
    }

    [HttpGet("mine")]
    public async Task<IActionResult> Mine()
    {
        if (_me is null) return RedirectToAction(nameof(Login), new { slug = _salon.Slug });
        var now = clock.UtcNow;
        var all = await Visible().AsNoTracking().Include(a => a.Employee).Include(a => a.Branch).Include(a => a.Items).ThenInclude(i => i.Service)
            .OrderByDescending(a => a.StartUtc).Take(50).ToListAsync();
        ViewBag.Rated = await db.Reviews.AsNoTracking().Where(r => r.CustomerId == _me.Id).Select(r => r.AppointmentId).ToListAsync();
        var upcoming = all.Where(a => a.StartUtc > now && a.Status is AppointmentStatus.Pending or AppointmentStatus.Confirmed).OrderBy(a => a.StartUtc).ToList();
        // What the salon recorded about this number is shown only once the person is verified.
        var invoices = _me.PortalVerified ? await db.Invoices.AsNoTracking().Where(i => i.CustomerId == _me.Id).OrderByDescending(i => i.Id).Take(30).ToListAsync() : [];
        var memberships = _me.PortalVerified ? await db.Memberships.AsNoTracking().Include(m => m.Plan).Where(m => m.CustomerId == _me.Id).ToListAsync() : [];
        return View(new MineScreen(upcoming, all.Except(upcoming).ToList(), invoices, memberships));
    }

    [HttpGet("invoice/{id:int}")]
    public async Task<IActionResult> Invoice(int id)
    {
        if (_me is null || !_me.PortalVerified) return NotFound();
        var invoice = await db.Invoices.AsNoTracking().Include(i => i.Lines).SingleOrDefaultAsync(i => i.Id == id && i.CustomerId == _me.Id);
        return invoice is null ? NotFound() : View(invoice);
    }

    /// <summary>Opens the gateway for the salon's booking advance on one of the customer's own appointments.</summary>
    [HttpPost("advance")]
    public async Task<IActionResult> Advance(int id, [FromServices] CommerceService commerce, [FromServices] SalonMitra.Infrastructure.Integrations.Razorpay gateway)
    {
        if (_me is null) return RedirectToAction(nameof(Login), new { slug = _salon.Slug });
        var appointment = await Visible().AsNoTracking().SingleOrDefaultAsync(a => a.Id == id && a.StartUtc > clock.UtcNow
            && (a.Status == AppointmentStatus.Pending || a.Status == AppointmentStatus.Confirmed)) ?? throw new BusinessException("Appointment not found.");
        if (!gateway.IsConfigured || _salon.BookingAdvance <= 0 || appointment.AdvancePaid > 0) throw new BusinessException("No advance is due.");
        var order = await commerce.StartAsync(_salon.Id, PaymentPurpose.BookingAdvance, appointment.Id, _salon.BookingAdvance, _me.Id);
        return Redirect($"/pay/{order.ProviderOrderId}?back={Uri.EscapeDataString($"/book/{_salon.Slug}/mine")}");
    }

    /// <summary>One rating for each completed visit, from the customer it belongs to.</summary>
    [HttpPost("rate")]
    public async Task<IActionResult> Rate(int id, int rating, string? comment)
    {
        if (_me is null) return RedirectToAction(nameof(Login), new { slug = _salon.Slug });
        var visit = await Visible().AsNoTracking().SingleOrDefaultAsync(a => a.Id == id && a.Status == AppointmentStatus.Completed)
            ?? throw new BusinessException("Only a completed visit can be rated.");
        if (rating is < 1 or > 5) throw new BusinessException("Choose 1 to 5 stars.");
        if (await db.Reviews.AnyAsync(r => r.AppointmentId == id)) throw new BusinessException("You have already rated this visit.");
        db.Reviews.Add(new Review { BranchId = visit.BranchId, CustomerId = _me.Id, AppointmentId = id, EmployeeId = visit.EmployeeId, Rating = rating,
            Comment = comment is { Length: > 500 } ? comment[..500] : comment?.Trim() });
        db.Notifications.Add(new Notification { Kind = "Booking", Title = $"New rating from {_me.FullName}: {rating} of 5", Url = "/Owner/Reports?key=reviews" });
        await db.SaveChangesAsync();
        TempData["Success"] = "Thank you for your rating.";
        return Back(nameof(Mine));
    }

    [HttpPost("cancel")]
    public async Task<IActionResult> Cancel(int id)
    {
        var a = await ChangeableAsync(id);
        await appointments.SetStatusAsync(a.Id, AppointmentStatus.Cancelled);
        db.Notifications.Add(new Notification { Kind = "Booking", Title = $"Cancelled online: {_me!.FullName}, {clock.ToLocal(a.StartUtc):dd MMM hh:mm tt}", Url = "/Appointments" });
        await db.SaveChangesAsync();
        TempData["Success"] = "Appointment cancelled.";
        return Back(nameof(Mine));
    }

    [HttpPost("reschedule")]
    public async Task<IActionResult> Reschedule(int id, DateTime start)
    {
        var a = await ChangeableAsync(id);
        if (DateOnly.FromDateTime(start) > clock.Today.AddDays(_salon.BookingDaysAhead)) throw new BusinessException("That date is too far ahead.");
        await appointments.RescheduleAsync(a.Id, start);
        db.Notifications.Add(new Notification { Kind = "Booking", Title = $"Moved online: {_me!.FullName} to {start:dd MMM hh:mm tt}", Url = $"/Appointments?date={start:yyyy-MM-dd}" });
        await db.SaveChangesAsync();
        TempData["Success"] = "Appointment moved.";
        return Back(nameof(Mine));
    }

    private IQueryable<Appointment> Visible() =>
        db.Appointments.Where(a => a.CustomerId == _me!.Id && (_me.PortalVerified || a.BookedOnline));

    private async Task<Appointment> ChangeableAsync(int id)
    {
        if (_me is null) throw new BusinessException("Sign in first.");
        var a = await Visible().AsNoTracking().SingleOrDefaultAsync(x => x.Id == id) ?? throw new BusinessException("Appointment not found.");
        if (a.StartUtc < clock.UtcNow.AddHours(_salon.CancelNoticeHours))
            throw new BusinessException($"Changes need {_salon.CancelNoticeHours} hours' notice. Please call the salon.");
        return a;
    }
}
