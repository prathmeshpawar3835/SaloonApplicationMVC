using ClosedXML.Excel;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SalonMitra.Application.BusinessLogic;
using SalonMitra.Domain.Entities;
using SalonMitra.Infrastructure.Data;
using SalonMitra.Infrastructure.Services;
using SalonMitra.Web.Infrastructure;

namespace SalonMitra.Web.Areas.Owner.Controllers;

public record KhataRowView(KhataRow Row, IReadOnlyList<KhataCandidate> Candidates);
public record KhataReview(KhataPage Page, IReadOnlyList<KhataRowView> Rows, decimal TotalDue, decimal TotalPaid);
public record KhataIndex(IReadOnlyList<KhataPage> Pages, string[]? Languages, string? DataPath);

/// <summary>Brings dues from the old paper khata into the customer ledger: photo, spreadsheet or typed, always checked before posting.</summary>
[RequireFeature(Features.Customers)]
public class KhataController(AppDbContext db, KhataService khata, SubscriptionService subscriptions, IKhataReader reader) : OwnerController
{
    public async Task<IActionResult> Index()
    {
        var pages = await db.KhataPages.AsNoTracking().Include(p => p.Rows).OrderByDescending(p => p.Id).Take(40).ToListAsync();
        var engine = reader as TesseractKhataReader;
        return View(new KhataIndex(pages, engine?.InstalledLanguages(), engine?.DataPath));
    }

    [HttpPost, RequestSizeLimit(14 * 1024 * 1024)]
    public async Task<IActionResult> Upload(IFormFile? photo, string? label)
    {
        if (photo is null || photo.Length == 0) throw new BusinessException("Choose a photo or scan of the khata page.");
        var limit = (await subscriptions.GetStatusAsync(TenantId)).Current?.MaxStorageMb;
        var page = await khata.FromPhotoAsync(label ?? "", photo.FileName, photo.OpenReadStream(), limit);
        if (page.Note is { Length: > 0 } note) TempData["Error"] = note;
        return RedirectToAction(nameof(Review), new { id = page.Id });
    }

    [HttpPost]
    public async Task<IActionResult> Sheet(IFormFile? file, string? label)
    {
        if (file is null || file.Length == 0 || file.Length > 2 * 1024 * 1024) throw new BusinessException("Choose an Excel (.xlsx) file of up to 2 MB.");
        var parsed = new List<ParsedRow>();
        try
        {
            using var book = new XLWorkbook(file.OpenReadStream());
            var sheet = book.Worksheet(1);
            var header = sheet.FirstRowUsed() ?? throw new BusinessException("The sheet is empty.");
            int Find(params string[] names) => header.CellsUsed().Where(c => names.Any(n => c.GetString().Trim().ToLowerInvariant().Contains(n))).Select(c => c.Address.ColumnNumber).FirstOrDefault();
            int name = Find("name", "customer", "नाव", "ग्राहक"), mobile = Find("mobile", "phone", "मोबाईल", "मोबाइल"), amount = Find("amount", "due", "balance", "रक्कम", "बाकी"),
                date = Find("date", "तारीख", "दिनांक"), kind = Find("type", "kind", "प्रकार");
            if (name == 0 || amount == 0) (name, mobile, amount, date, kind) = (1, 2, 3, 4, 5);
            var line = 0;
            foreach (var row in sheet.RowsUsed().Skip(1).Take(1000))
            {
                line++;
                string Text(int c) => c == 0 ? "" : row.Cell(c).GetFormattedString().Trim();
                if (!decimal.TryParse(KhataParser.Digits(Text(amount)).Replace(",", "").Replace("₹", ""), System.Globalization.NumberStyles.Number, System.Globalization.CultureInfo.InvariantCulture, out var money) || money <= 0) continue;
                DateOnly? day = date != 0 && row.Cell(date).TryGetValue(out DateTime d) && d.Year > 1990 ? DateOnly.FromDateTime(d) : null;
                var type = Text(kind).ToLowerInvariant();
                var isPayment = type.Contains("pay") || type.Contains("recei") || type.Contains("credit") || type.Contains("जमा") || type == "cr";
                parsed.Add(new ParsedRow(line, string.Join(" | ", row.CellsUsed().Select(c => c.GetFormattedString())), Text(name), KhataService.Last10(Text(mobile)) is { Length: 10 } m ? m : null, day, money, isPayment, 100));
            }
        }
        catch (Exception ex) when (ex is not BusinessException) { throw new BusinessException("That file could not be read. Save it as .xlsx with the columns Name, Mobile, Amount, Date, Type."); }
        if (parsed.Count == 0) throw new BusinessException("No rows with an amount were found. The first row must hold the column names.");
        var page = await khata.FromRowsAsync(label ?? "", "Excel", parsed, null);
        return RedirectToAction(nameof(Review), new { id = page.Id });
    }

    [HttpPost]
    public async Task<IActionResult> Manual(string? label)
    {
        var page = await khata.EmptyPageAsync(label ?? "");
        await khata.AddBlankRowsAsync(page.Id, 10);
        return RedirectToAction(nameof(Review), new { id = page.Id });
    }

    public async Task<IActionResult> Review(int id)
    {
        var page = await db.KhataPages.AsNoTracking().Include(p => p.Rows).SingleOrDefaultAsync(p => p.Id == id);
        if (page is null) return NotFound();
        var customers = await db.Customers.AsNoTracking().ToListAsync();
        var views = page.Rows.OrderBy(r => r.LineNo).Select(r =>
        {
            var options = KhataService.Suggest(customers, r.Name, r.Mobile).ToList();
            if (r.CustomerId is int chosen && options.All(o => o.Id != chosen) && customers.FirstOrDefault(c => c.Id == chosen) is { } known)
                options.Insert(0, new KhataCandidate(known.Id, $"{known.FullName} · {known.Mobile}", 0));
            return new KhataRowView(r, options);
        }).ToList();
        return View(new KhataReview(page, views, page.Rows.Where(r => !r.IsPayment && r.Status != KhataRowStatus.Skipped).Sum(r => r.Amount), page.Rows.Where(r => r.IsPayment && r.Status != KhataRowStatus.Skipped).Sum(r => r.Amount)));
    }

    [HttpPost]
    public async Task<IActionResult> Save(int id, List<KhataRowEdit>? rows, string act = "save")
    {
        rows ??= [];
        var result = await khata.SaveAsync(id, rows, act == "post", act == "finish");
        if (act == "more") await khata.AddBlankRowsAsync(id, 5);
        if (result.Problems.Count > 0)
        {
            TempData["Error"] = "Nothing was posted. " + string.Join(" ", result.Problems.Take(6)) + (result.Problems.Count > 6 ? $" And {result.Problems.Count - 6} more." : "");
            return RedirectToAction(nameof(Review), new { id });
        }
        TempData["Success"] = act switch { "post" => $"{result.Posted} lines posted to the customers' accounts.", "finish" => "Page finished. Lines not posted were skipped.", "more" => "Five empty lines added.", _ => "Changes saved." };
        return RedirectToAction(nameof(Review), new { id });
    }

    [HttpPost]
    public async Task<IActionResult> Undo(int id)
    {
        await khata.UndoAsync(id);
        return Done("Page undone. Opposite entries were added to each customer's ledger; the history stays.", nameof(Review));
    }

    /// <summary>A sample spreadsheet with the columns the import expects.</summary>
    public IActionResult Template()
    {
        using var book = new XLWorkbook();
        var sheet = book.AddWorksheet("Khata");
        string[] header = ["Name", "Mobile", "Amount", "Date", "Type"];
        for (var i = 0; i < header.Length; i++) { sheet.Cell(1, i + 1).Value = header[i]; sheet.Cell(1, i + 1).Style.Font.Bold = true; }
        sheet.Cell(2, 1).Value = "Asha Patil"; sheet.Cell(2, 2).Value = "9876543210"; sheet.Cell(2, 3).Value = 1500; sheet.Cell(2, 4).Value = DateTime.Today.AddDays(-20); sheet.Cell(2, 5).Value = "Due";
        sheet.Cell(3, 1).Value = "Asha Patil"; sheet.Cell(3, 2).Value = "9876543210"; sheet.Cell(3, 3).Value = 500; sheet.Cell(3, 4).Value = DateTime.Today.AddDays(-5); sheet.Cell(3, 5).Value = "Payment";
        sheet.Columns().AdjustToContents();
        using var stream = new MemoryStream();
        book.SaveAs(stream);
        return File(stream.ToArray(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "khata-template.xlsx");
    }
}
