using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SalonMitra.Application.BusinessLogic;
using SalonMitra.Infrastructure.Services;

namespace SalonMitra.Web.Areas.Owner.Controllers;

/// <summary>Files for the accountant: bills and credit notes in a layout Xero, QuickBooks or any spreadsheet can import.</summary>
[Authorize(Policy = "perm:reports"), SalonMitra.Web.Infrastructure.RequireFeature(Features.Reports)]
public class AccountingController(AccountingExportService export, SalonClock clock) : SalonController
{
    public IActionResult Index()
    {
        var today = clock.Today;
        ViewBag.From = new DateOnly(today.Year, today.Month, 1).AddMonths(-1);
        ViewBag.To = new DateOnly(today.Year, today.Month, 1).AddDays(-1);
        return View();
    }

    [HttpPost]
    public async Task<IActionResult> Download(AccountingFormat format, DateOnly from, DateOnly to)
        => File(await export.BuildAsync(format, from, to), "text/csv", AccountingExportService.FileName(format, from, to));
}

/// <summary>Suggestions from the salon's own numbers. Fixed rules, shown with the figures behind them.</summary>
[Authorize(Policy = "perm:reports"), SalonMitra.Web.Infrastructure.RequireFeature(Features.Reports)]
public class InsightsController(InsightService insights) : SalonController
{
    public async Task<IActionResult> Index() => View(await insights.BuildAsync());
}
