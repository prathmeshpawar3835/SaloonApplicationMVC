using System.Globalization;
using System.Text;
using Microsoft.EntityFrameworkCore;
using SalonMitra.Domain.Entities;
using SalonMitra.Domain.Enums;
using SalonMitra.Infrastructure.Data;

namespace SalonMitra.Infrastructure.Services;

public enum AccountingFormat { Xero, QuickBooks, Generic }

/// <summary>
/// Files to import into accounting software. This is an export, not a live connection: nothing here talks to Xero,
/// QuickBooks or Tally, and no account details are kept. One row per bill line, so tax splits survive the import.
/// </summary>
public class AccountingExportService(AppDbContext db, SalonClock clock)
{
    public static string FileName(AccountingFormat format, DateOnly from, DateOnly to) => $"salonmitra-{format.ToString().ToLowerInvariant()}-{from:yyyyMMdd}-{to:yyyyMMdd}.csv";

    public async Task<byte[]> BuildAsync(AccountingFormat format, DateOnly from, DateOnly to)
    {
        if (to < from || to.DayNumber - from.DayNumber > 400) throw new BusinessException("Choose a range of up to 13 months.");
        var start = clock.ToUtc(from.ToDateTime(TimeOnly.MinValue));
        var end = clock.ToUtc(to.AddDays(1).ToDateTime(TimeOnly.MinValue));
        var salon = await db.Tenants.AsNoTracking().SingleAsync(t => t.Id == db.CurrentTenantId);
        var invoices = await db.Invoices.AsNoTracking().Include(i => i.Lines).Include(i => i.Customer)
            .Where(i => i.Status != InvoiceStatus.Cancelled && i.CreatedDate >= start && i.CreatedDate < end).OrderBy(i => i.Sequence).ToListAsync();
        var notes = await db.CreditNotes.AsNoTracking().Where(n => n.CreatedDate >= start && n.CreatedDate < end).OrderBy(n => n.Id).ToListAsync();
        var invoiceById = (await db.Invoices.AsNoTracking().Where(i => notes.Select(n => n.InvoiceId).Contains(i.Id)).Include(i => i.Customer).ToListAsync()).ToDictionary(i => i.Id);
        var sb = new StringBuilder();
        switch (format)
        {
            case AccountingFormat.Xero:
                Row(sb, "*ContactName", "*InvoiceNumber", "*InvoiceDate", "*DueDate", "Description", "*Quantity", "*UnitAmount", "*AccountCode", "*TaxType", "Reference");
                foreach (var i in invoices)
                    foreach (var l in i.Lines)
                        Row(sb, Party(i), i.Number, Date(i.CreatedDate), Date(i.CreatedDate), l.Description, Num(l.Quantity), Num(l.Quantity == 0 ? 0 : (l.Taxable) / l.Quantity), "200", Tax(l.GstPercent), salon.Name);
                foreach (var n in notes)
                {
                    var i = invoiceById.GetValueOrDefault(n.InvoiceId);
                    Row(sb, i is null ? "Walk-in customer" : Party(i), n.Number, Date(n.CreatedDate), Date(n.CreatedDate), "Credit note: " + n.Reason, "-1.00", Num(n.Taxable), "200", Tax(Rate(n)), salon.Name);
                }
                break;
            case AccountingFormat.QuickBooks:
                Row(sb, "InvoiceNo", "Customer", "InvoiceDate", "DueDate", "ItemDescription", "ItemQuantity", "ItemRate", "ItemAmount", "ItemTaxCode", "ItemTaxAmount");
                foreach (var i in invoices)
                    foreach (var l in i.Lines)
                        Row(sb, i.Number, Party(i), Date(i.CreatedDate), Date(i.CreatedDate), l.Description, Num(l.Quantity), Num(l.Quantity == 0 ? 0 : l.Taxable / l.Quantity), Num(l.Taxable), Tax(l.GstPercent), Num(l.Tax));
                foreach (var n in notes)
                {
                    var i = invoiceById.GetValueOrDefault(n.InvoiceId);
                    Row(sb, n.Number, i is null ? "Walk-in customer" : Party(i), Date(n.CreatedDate), Date(n.CreatedDate), "Credit note: " + n.Reason, "-1.00", Num(n.Taxable), Num(-n.Taxable), Tax(Rate(n)), Num(-n.Tax));
                }
                break;
            default:
                Row(sb, "Date", "Voucher", "Type", "Party", "GSTIN", "Taxable", "CGST", "SGST", "IGST", "Total", "Paid", "Balance");
                foreach (var i in invoices)
                    Row(sb, Date(i.CreatedDate), i.Number, "Sales", Party(i), "", Num(i.Taxable), Num(i.Cgst), Num(i.Sgst), Num(i.Igst), Num(i.Total), Num(i.Paid), Num(i.Total - i.Credited - i.Paid));
                foreach (var n in notes)
                {
                    var i = invoiceById.GetValueOrDefault(n.InvoiceId);
                    Row(sb, Date(n.CreatedDate), n.Number, "Credit note", i is null ? "Walk-in customer" : Party(i), "", Num(-n.Taxable), "", "", "", Num(-n.Total), "", "");
                }
                break;
        }
        db.Audit("Accounting export", $"{format} {from:yyyy-MM-dd} to {to:yyyy-MM-dd}");
        await db.SaveChangesAsync();
        return new UTF8Encoding(true).GetPreamble().Concat(Encoding.UTF8.GetBytes(sb.ToString())).ToArray();

        string Date(DateTime utc) => clock.ToLocal(utc).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        static string Party(Invoice i) => i.Customer?.FullName ?? "Walk-in customer";
        static decimal Rate(CreditNote n) => n.Taxable == 0 ? 0 : Math.Round(n.Tax / n.Taxable * 100, 2);
        static string Tax(decimal percent) => percent == 0 ? "GST 0%" : $"GST {percent:0.##}%";
    }

    private static string Num(decimal value) => value.ToString("0.00", CultureInfo.InvariantCulture);

    private static void Row(StringBuilder sb, params string[] cells) => sb.AppendLine(string.Join(",", cells.Select(Escape)));

    /// <summary>Quotes a cell, and stops a spreadsheet from running a formula that a customer or item name might start with.</summary>
    public static string Escape(string? cell)
    {
        var text = cell ?? "";
        if (text.Length > 0 && text[0] is '=' or '+' or '@' or '\t' or '\r' || (text.Length > 0 && text[0] == '-' && text.Length > 1 && !char.IsDigit(text[1]))) text = "'" + text;
        return text.IndexOfAny([',', '"', '\n', '\r']) >= 0 ? "\"" + text.Replace("\"", "\"\"") + "\"" : text;
    }
}
