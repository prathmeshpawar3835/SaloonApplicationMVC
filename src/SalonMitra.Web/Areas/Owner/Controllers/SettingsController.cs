using System.IO.Compression;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Caching.Memory;
using SalonMitra.Domain.Enums;
using SalonMitra.Web.Infrastructure;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SalonMitra.Domain.Entities;
using SalonMitra.Infrastructure.Data;
using SalonMitra.Infrastructure.Identity;
using SalonMitra.Infrastructure.Services;

namespace SalonMitra.Web.Areas.Owner.Controllers;

public class SettingsInput
{
    public string Name { get; set; } = "";
    public string? GstNumber { get; set; }
    public bool PricesIncludeTax { get; set; }
    public string? Address { get; set; }
    public string? Phone { get; set; }
    public string? Email { get; set; }
    public string? About { get; set; }
    public string? InvoiceFooter { get; set; }
    public string? CancellationPolicy { get; set; }
    public string? PrivacyPolicy { get; set; }
    public bool OnlineBookingEnabled { get; set; }
    public int BookingDaysAhead { get; set; }
    public int CancelNoticeHours { get; set; }
    public decimal BookingAdvance { get; set; }
    public decimal NoShowFee { get; set; }
    public bool ListInDirectory { get; set; }
    public string? City { get; set; }
    public bool ChargeLateCancel { get; set; }
    public string TimeZoneId { get; set; } = "";
    public string Currency { get; set; } = "";
    public string Language { get; set; } = "";
    public string DateFormat { get; set; } = "";
    public string TimeFormat { get; set; } = "";
    public int FinancialYearStartMonth { get; set; }
    public string InvoicePrefix { get; set; } = "";
    public bool InvoiceYearInNumber { get; set; }
    public string InvoiceTemplate { get; set; } = "";
    public List<PaymentMode> PaymentMethods { get; set; } = [];
    public bool NotifyLowStock { get; set; }
    public bool NotifyLeave { get; set; }
    public bool NotifyBooking { get; set; }
    public bool SendAppointmentReminders { get; set; }
    public decimal PointValue { get; set; }
    public int MinimumRedeemPoints { get; set; }
    public int CasualLeaveDays { get; set; }
    public int SickLeaveDays { get; set; }
    public int PaidLeaveDays { get; set; }
    public decimal OvertimeHourlyRate { get; set; }
}

public class SettingsController(AppDbContext db, UserManager<AppUser> users, SalonClock clock, IMemoryCache cache) : OwnerController
{
    public async Task<IActionResult> Index() => View(await db.Tenants.AsNoTracking().SingleAsync(t => t.Id == TenantId));

    [HttpPost]
    public async Task<IActionResult> Save(SettingsInput i)
    {
        if (string.IsNullOrWhiteSpace(i.Name) || i.Name.Length > 100 || i.BookingDaysAhead is < 1 or > 365 || i.CancelNoticeHours is < 0 or > 168 || i.BookingAdvance < 0 || i.NoShowFee < 0 || i.NoShowFee > 100000)
            throw new BusinessException("Check the salon name and booking rules.");
        if (!Prefs.TimeZones.Contains(i.TimeZoneId) || !Prefs.Currencies.Any(c => c.Code == i.Currency) || !Prefs.Languages.Any(l => l.Code == i.Language)
            || !Prefs.DateFormats.Contains(i.DateFormat) || !Prefs.TimeFormats.Contains(i.TimeFormat) || i.FinancialYearStartMonth is < 1 or > 12
            || !Regex.IsMatch(i.InvoicePrefix ?? "", "^[A-Za-z0-9]{1,8}$") || i.InvoiceTemplate is not ("a4" or "thermal") || i.PaymentMethods.Count == 0
            || i.PointValue < 0 || i.MinimumRedeemPoints < 0 || i.CasualLeaveDays < 0 || i.SickLeaveDays < 0 || i.PaidLeaveDays < 0 || i.OvertimeHourlyRate < 0)
            throw new BusinessException("Check the regional, invoice, payment and rule settings.");
        var t = await db.Tenants.SingleAsync(x => x.Id == TenantId);
        (t.TimeZoneId, t.Currency, t.Language, t.DateFormat, t.TimeFormat, t.FinancialYearStartMonth) = (i.TimeZoneId, i.Currency, i.Language, i.DateFormat, i.TimeFormat, i.FinancialYearStartMonth);
        (t.InvoicePrefix, t.InvoiceYearInNumber, t.InvoiceTemplate, t.PaymentMethods) = (i.InvoicePrefix!.ToUpperInvariant(), i.InvoiceYearInNumber, i.InvoiceTemplate, string.Join(',', i.PaymentMethods.Distinct()));
        (t.NotifyLowStock, t.NotifyLeave, t.NotifyBooking, t.SendAppointmentReminders) = (i.NotifyLowStock, i.NotifyLeave, i.NotifyBooking, i.SendAppointmentReminders);
        (t.PointValue, t.MinimumRedeemPoints, t.CasualLeaveDays, t.SickLeaveDays, t.PaidLeaveDays, t.OvertimeHourlyRate) = (i.PointValue, i.MinimumRedeemPoints, i.CasualLeaveDays, i.SickLeaveDays, i.PaidLeaveDays, i.OvertimeHourlyRate);
        (t.Name, t.GstNumber, t.PricesIncludeTax, t.Address, t.Phone, t.Email) = (i.Name.Trim(), i.GstNumber?.Trim().ToUpperInvariant(), i.PricesIncludeTax, i.Address, i.Phone, i.Email);
        (t.About, t.InvoiceFooter, t.CancellationPolicy, t.PrivacyPolicy) = (i.About, i.InvoiceFooter, i.CancellationPolicy, i.PrivacyPolicy);
        (t.OnlineBookingEnabled, t.BookingDaysAhead, t.CancelNoticeHours, t.BookingAdvance) = (i.OnlineBookingEnabled, i.BookingDaysAhead, i.CancelNoticeHours, i.BookingAdvance);
        (t.NoShowFee, t.ChargeLateCancel) = (Math.Round(i.NoShowFee, 2), i.ChargeLateCancel);
        (t.ListInDirectory, t.City) = (i.ListInDirectory, string.IsNullOrWhiteSpace(i.City) ? null : i.City.Trim()[..Math.Min(60, i.City.Trim().Length)]);
        db.Audit("Settings changes", "Salon profile");
        await db.SaveChangesAsync();
        cache.Remove(PreferencesMiddleware.CacheKey(TenantId));
        return Done("Settings saved.");
    }

    [HttpPost]
    public async Task<IActionResult> SupportAccess(int hours)
    {
        var t = await db.Tenants.SingleAsync(x => x.Id == TenantId);
        t.SupportAccessUntilUtc = hours is > 0 and <= 72 ? DateTime.UtcNow.AddHours(hours) : null;
        db.Audit("Support access", t.SupportAccessUntilUtc is null ? "Switched off" : $"Allowed for {hours} hours");
        await db.SaveChangesAsync();
        TempData["Success"] = "Support access updated.";
        return RedirectToAction(nameof(Index));
    }

    /// <summary>Gives a staff member a new temporary password without needing email.</summary>
    [HttpPost]
    public async Task<IActionResult> ResetStaffPassword(int employeeId, string password)
    {
        var employee = await db.Employees.SingleOrDefaultAsync(e => e.Id == employeeId);
        var user = employee?.UserId is null ? null : await db.Users.SingleOrDefaultAsync(u => u.Id == employee.UserId && u.TenantId == TenantId);
        if (user is null) return NotFound();
        OnboardingService.Ensure(await users.ResetPasswordAsync(user, await users.GeneratePasswordResetTokenAsync(user), password ?? ""));
        await users.SetLockoutEndDateAsync(user, null);
        db.Audit("Password reset", user.Email);
        await db.SaveChangesAsync();
        TempData["Success"] = "Password changed. Ask them to change it after signing in.";
        return RedirectToAction("Index", "Staff");
    }

    public async Task<IActionResult> Audit(int page = 1)
    {
        // Audit rows are not covered by the automatic filter, so the salon is named here.
        var query = db.AuditLogs.AsNoTracking().Where(a => a.TenantId == TenantId);
        page = Math.Max(1, page);
        (ViewBag.Page, ViewBag.Total) = (page, await query.CountAsync());
        return View(await query.OrderByDescending(a => a.Id).Skip((page - 1) * 50).Take(50).ToListAsync());
    }

    /// <summary>Everything the salon owns, as JSON in a zip. Allowed even after the subscription expires.</summary>
    public async Task<IActionResult> Export()
    {
        var sets = new Dictionary<string, object>
        {
            ["branches"] = await db.Branches.AsNoTracking().ToListAsync(),
            ["staff"] = await db.Employees.AsNoTracking().ToListAsync(),
            ["customers"] = await db.Customers.AsNoTracking().ToListAsync(),
            ["services"] = await db.Services.AsNoTracking().ToListAsync(),
            ["products"] = await db.Products.AsNoTracking().ToListAsync(),
            ["stock"] = await db.Stocks.AsNoTracking().ToListAsync(),
            ["stock-movements"] = await db.StockMovements.AsNoTracking().ToListAsync(),
            ["appointments"] = await db.Appointments.AsNoTracking().ToListAsync(),
            ["appointment-items"] = await db.AppointmentItems.AsNoTracking().ToListAsync(),
            ["invoices"] = await db.Invoices.AsNoTracking().ToListAsync(),
            ["invoice-lines"] = await db.InvoiceLines.AsNoTracking().ToListAsync(),
            ["payments"] = await db.Payments.AsNoTracking().ToListAsync(),
            ["suppliers"] = await db.Suppliers.AsNoTracking().ToListAsync(),
            ["purchases"] = await db.Purchases.AsNoTracking().ToListAsync(),
            ["expenses"] = await db.Expenses.AsNoTracking().ToListAsync(),
            ["memberships"] = await db.Memberships.AsNoTracking().ToListAsync(),
            ["payslips"] = await db.Payslips.AsNoTracking().ToListAsync(),
            ["attendance"] = await db.Attendances.AsNoTracking().ToListAsync(),
        };
        db.Audit("Data export", "Full salon export");
        await db.SaveChangesAsync();
        var stream = new MemoryStream();
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
            foreach (var (name, rows) in sets)
            {
                await using var entry = zip.CreateEntry(name + ".json").Open();
                await JsonSerializer.SerializeAsync(entry, rows, rows.GetType(), new JsonSerializerOptions { WriteIndented = true });
            }
        stream.Position = 0;
        return File(stream, "application/zip", $"salon-data-{clock.Today:yyyyMMdd}.zip");
    }
}
