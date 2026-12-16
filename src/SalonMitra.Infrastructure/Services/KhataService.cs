using Microsoft.EntityFrameworkCore;
using SalonMitra.Application.BusinessLogic;
using SalonMitra.Domain.Entities;
using SalonMitra.Domain.Enums;
using SalonMitra.Infrastructure.Data;

namespace SalonMitra.Infrastructure.Services;

public record KhataCandidate(int Id, string Label, int Score);
public record KhataPostResult(int Posted, IReadOnlyList<string> Problems);

/// <summary>What the person typed or corrected on the review screen for one line.</summary>
public class KhataRowEdit
{
    public int Id { get; set; }
    public bool Post { get; set; }
    public string? Name { get; set; }
    public string? Mobile { get; set; }
    public DateOnly? Date { get; set; }
    public decimal Amount { get; set; }
    public bool IsPayment { get; set; }
    public int? CustomerId { get; set; }
}

/// <summary>
/// Brings dues from an old paper khata into the customer ledger. A page is read (photo) or loaded (spreadsheet) into
/// draft lines; a person corrects them and posts the ones that are right. Nothing reaches a customer's account before that.
/// </summary>
public class KhataService(AppDbContext db, FileService files, IKhataReader reader, SalonClock clock, SubscriptionService subscriptions)
{
    private int TenantId => db.CurrentTenantId ?? throw new UnauthorizedAccessException();

    public static string Last10(string? mobile)
    {
        var digits = new string((mobile ?? "").Where(char.IsDigit).ToArray());
        return digits.Length > 10 ? digits[^10..] : digits;
    }

    public async Task<KhataPage> FromPhotoAsync(string label, string fileName, Stream content, int? storageLimitMb)
    {
        var file = await files.SaveAsync(TenantId, FileKinds.Khata, null, fileName, content, storageLimitMb);
        var result = await reader.ReadAsync(await File.ReadAllBytesAsync(files.FullPath(file)));
        var rows = result.Available ? KhataParser.Parse(result.Text, clock.Today, Math.Max(10, result.Confidence)) : [];
        var note = result.Message ?? (rows.Count == 0 ? "The page was read but no lines with an amount were found. Check the picture is straight and clear, or type the lines in." : null);
        return await CreateAsync(label, "Photo", file.Id, result.Engine, result.Text, note, rows);
    }

    public Task<KhataPage> FromRowsAsync(string label, string source, IReadOnlyList<ParsedRow> rows, string? note) => CreateAsync(label, source, null, source, null, note, rows);

    public Task<KhataPage> EmptyPageAsync(string label) => CreateAsync(label, "Manual", null, null, null, "Type each line from the book.", []);

    private async Task<KhataPage> CreateAsync(string label, string source, int? fileId, string? engine, string? raw, string? note, IReadOnlyList<ParsedRow> rows)
    {
        var customers = await db.Customers.AsNoTracking().ToListAsync();
        var page = new KhataPage { Label = Cut(label, 120) is { Length: > 0 } l ? l : $"Page {clock.Today:dd MMM yyyy}", FileId = fileId, Source = source, Engine = engine, RawText = raw, Note = note };
        foreach (var row in rows.Take(300))
        {
            var best = Suggest(customers, row.Name, row.Mobile).FirstOrDefault();
            page.Rows.Add(new KhataRow
            {
                LineNo = row.LineNo, RawText = Cut(row.Raw, 300), Name = Cut(row.Name, 120) ?? "", Mobile = row.Mobile, EntryDate = row.Date, Amount = row.Amount,
                IsPayment = row.IsPayment, Confidence = row.Confidence, CustomerId = best is { Score: >= 90 } ? best.Id : null
            });
        }
        db.KhataPages.Add(page);
        db.Audit("Khata page added", $"{page.Label}: {page.Rows.Count} lines from {source}");
        await db.SaveChangesAsync();
        return page;
    }

    /// <summary>Customers that look like the name or number written on the page, best first.</summary>
    public static List<KhataCandidate> Suggest(IEnumerable<Customer> customers, string? name, string? mobile)
    {
        var number = Last10(mobile);
        return customers.Select(c =>
            {
                var score = number.Length == 10 && Last10(c.Mobile) == number ? 100 : string.IsNullOrWhiteSpace(name) ? 0 : KhataParser.Similarity(name, c.FullName);
                return new KhataCandidate(c.Id, $"{c.FullName} · {c.Mobile}", score);
            })
            .Where(x => x.Score >= 60).OrderByDescending(x => x.Score).ThenBy(x => x.Label).Take(4).ToList();
    }

    public async Task AddBlankRowsAsync(int pageId, int count)
    {
        var page = await db.KhataPages.Include(p => p.Rows).SingleOrDefaultAsync(p => p.Id == pageId) ?? throw new BusinessException("Page not found.");
        if (page.Status != KhataStatus.Draft) throw new BusinessException("This page is finished.");
        var next = page.Rows.Count == 0 ? 1 : page.Rows.Max(r => r.LineNo) + 1;
        for (var i = 0; i < count; i++) page.Rows.Add(new KhataRow { LineNo = next + i, Confidence = 100 });
        await db.SaveChangesAsync();
    }

    /// <summary>Saves the corrections, then posts the ticked lines. If any ticked line is wrong nothing is posted, and the list says which.</summary>
    public async Task<KhataPostResult> SaveAsync(int pageId, IReadOnlyList<KhataRowEdit> edits, bool post, bool finish)
    {
        var tenantId = TenantId;
        await using var tx = await db.Database.BeginTransactionAsync();
        await db.LockAsync($"khata:{tenantId}");
        db.ChangeTracker.Clear();
        var page = await db.KhataPages.Include(p => p.Rows).SingleOrDefaultAsync(p => p.Id == pageId) ?? throw new BusinessException("Page not found.");
        if (page.Status != KhataStatus.Draft) throw new BusinessException("This page is finished and cannot be changed. Use Undo to reverse it.");

        var byId = page.Rows.Where(r => r.Status == KhataRowStatus.Pending).ToDictionary(r => r.Id);
        foreach (var edit in edits)
        {
            if (!byId.TryGetValue(edit.Id, out var row)) continue;
            row.Name = Cut(edit.Name, 120) ?? "";
            row.Mobile = string.IsNullOrWhiteSpace(edit.Mobile) ? null : Cut(edit.Mobile.Trim(), 20);
            row.EntryDate = edit.Date;
            row.Amount = BillingCalculator.Round(Math.Max(0, edit.Amount));
            row.IsPayment = edit.IsPayment;
            row.CustomerId = edit.CustomerId is > 0 ? edit.CustomerId : null;
            // A line left completely empty is just removed.
            if (row.Name.Length == 0 && row.Amount == 0 && row.Mobile is null && !edit.Post) { db.KhataRows.Remove(row); byId.Remove(row.Id); }
        }
        await db.SaveChangesAsync();

        var problems = new List<string>();
        var posted = 0;
        if (post)
        {
            var ticked = edits.Where(e => e.Post && byId.ContainsKey(e.Id)).ToList();
            if (ticked.Count == 0) problems.Add("Tick the lines you want to post.");
            var today = clock.Today;
            var existing = await db.Customers.ToListAsync();
            var made = new Dictionary<string, Customer>();
            var count = existing.Count;
            var plan = new List<(KhataRow Row, Customer? Customer, Customer? New)>();
            foreach (var edit in ticked)
            {
                var row = byId[edit.Id];
                var where = $"Line {row.LineNo}";
                if (row.Amount <= 0) { problems.Add($"{where}: enter the amount."); continue; }
                if (row.EntryDate is DateOnly d && d > today.AddDays(1)) { problems.Add($"{where}: the date is in the future."); continue; }
                Customer? customer = row.CustomerId is int cid ? existing.FirstOrDefault(c => c.Id == cid) : null;
                if (row.CustomerId is not null && customer is null) { problems.Add($"{where}: the chosen customer no longer exists."); continue; }
                Customer? fresh = null;
                if (customer is null)
                {
                    var number = Last10(row.Mobile);
                    if (row.Name.Length < 2) { problems.Add($"{where}: choose a customer or type a name."); continue; }
                    if (number.Length != 10) { problems.Add($"{where}: a new customer needs a 10-digit mobile number."); continue; }
                    customer = existing.FirstOrDefault(c => Last10(c.Mobile) == number);
                    if (customer is null && !made.TryGetValue(number, out fresh))
                    {
                        fresh = new Customer { FullName = row.Name, Mobile = number };
                        made[number] = fresh;
                        count++;
                    }
                    else if (customer is null) { /* same new customer on an earlier line of this page */ }
                }
                plan.Add((row, customer, fresh));
            }
            if (problems.Count == 0)
            {
                if (made.Count > 0)
                {
                    await subscriptions.EnsureWithinLimitAsync(tenantId, s => s.MaxCustomers, count - 1, "customers");
                    db.Customers.AddRange(made.Values);
                    await db.SaveChangesAsync();
                }
                foreach (var (row, customer, fresh) in plan)
                {
                    var target = customer ?? fresh!;
                    var entry = new CustomerLedgerEntry
                    {
                        CustomerId = target.Id, EntryDate = row.EntryDate ?? today, KhataRowId = row.Id,
                        Kind = row.IsPayment ? LedgerKind.OpeningPayment : LedgerKind.OpeningDue,
                        Debit = row.IsPayment ? 0 : row.Amount, Credit = row.IsPayment ? row.Amount : 0,
                        Mode = row.IsPayment ? PaymentMode.Cash : null, Note = $"Khata: {page.Label}, line {row.LineNo}"
                    };
                    db.LedgerEntries.Add(entry);
                    await db.SaveChangesAsync();
                    (row.CustomerId, row.Status, row.LedgerEntryId) = (target.Id, KhataRowStatus.Posted, entry.Id);
                    posted++;
                }
                db.Audit("Khata posted", $"{page.Label}: {posted} lines");
            }
        }
        if (problems.Count == 0 && (finish || (post && page.Rows.All(r => r.Status != KhataRowStatus.Pending))))
        {
            foreach (var row in page.Rows.Where(r => r.Status == KhataRowStatus.Pending)) row.Status = KhataRowStatus.Skipped;
            (page.Status, page.PostedUtc) = (KhataStatus.Posted, DateTime.UtcNow);
        }
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return new KhataPostResult(posted, problems);
    }

    /// <summary>Reverses everything a finished page posted by adding opposite entries; the history stays.</summary>
    public async Task UndoAsync(int pageId)
    {
        var tenantId = TenantId;
        await using var tx = await db.Database.BeginTransactionAsync();
        await db.LockAsync($"khata:{tenantId}");
        db.ChangeTracker.Clear();
        var page = await db.KhataPages.Include(p => p.Rows).SingleOrDefaultAsync(p => p.Id == pageId) ?? throw new BusinessException("Page not found.");
        if (page.Status != KhataStatus.Posted) throw new BusinessException("Only a posted page can be undone.");
        var ids = page.Rows.Where(r => r.LedgerEntryId != null).Select(r => r.LedgerEntryId!.Value).ToList();
        var entries = await db.LedgerEntries.Where(e => ids.Contains(e.Id)).ToListAsync();
        var done = await db.LedgerEntries.Where(e => e.ReversesEntryId != null && ids.Contains(e.ReversesEntryId.Value)).Select(e => e.ReversesEntryId!.Value).ToListAsync();
        foreach (var entry in entries.Where(e => !done.Contains(e.Id)))
            db.LedgerEntries.Add(new CustomerLedgerEntry
            {
                CustomerId = entry.CustomerId, EntryDate = clock.Today, Kind = LedgerKind.Reversal, Debit = entry.Credit, Credit = entry.Debit,
                ReversesEntryId = entry.Id, KhataRowId = entry.KhataRowId, Note = $"Undo of khata page {page.Label}"
            });
        page.Status = KhataStatus.Undone;
        db.Audit("Khata undone", page.Label);
        await db.SaveChangesAsync();
        await tx.CommitAsync();
    }

    private static string? Cut(string? text, int length) => string.IsNullOrWhiteSpace(text) ? null : text.Trim().Length <= length ? text.Trim() : text.Trim()[..length];
}
