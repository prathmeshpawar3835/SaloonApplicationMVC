using Microsoft.EntityFrameworkCore;
using SalonMitra.Domain.Enums;
using SalonMitra.Infrastructure.Data;

namespace SalonMitra.Infrastructure.Services;

/// <summary>Rows hold typed values (decimal, int, DateOnly, string) so exports keep them as numbers and dates.</summary>
public record Report(string Title, string[] Columns, List<object?[]> Rows, string? Note = null)
{
    /// <summary>Sums of the decimal columns, for the footer.</summary>
    public object?[] Totals() => Columns.Select((_, i) => Rows.Count > 0 && Rows.All(r => r[i] is decimal) ? (object?)Rows.Sum(r => (decimal)r[i]!) : null).ToArray();
}

public partial class ReportService(AppDbContext db, SalonClock clock)
{
    public static bool RequiresSalonWideScope(string key) =>
        key is "new-customers" or "loyalty" or "referrals" or "giftcards";

    public static readonly (string Key, string Title, string Group)[] All =
    [
        ("sales-day", "Daily sales", "Sales"), ("sales-month", "Monthly sales", "Sales"), ("sales-year", "Yearly sales", "Sales"),
        ("services", "Service sales", "Sales"), ("products", "Product sales", "Sales"), ("customers", "Customer sales", "Sales"),
        ("staff", "Staff sales and commission", "Sales"), ("branches", "Branch sales", "Sales"),
        ("payments", "Payment modes", "Money"), ("gst", "GST summary", "Money"), ("discounts", "Discounts", "Money"), ("refunds", "Refunds", "Money"),
        ("outstanding", "Outstanding payments", "Money"), ("aging", "Customer dues by age", "Money"), ("giftcards", "Gift cards and wallets", "Money"), ("branchcompare", "Branch comparison", "Sales"), ("expenses", "Expenses", "Money"), ("cash", "Cash register", "Money"), ("profit", "Profit and loss", "Money"),
        ("appointments", "Appointments", "Customers"), ("new-customers", "New customers", "Customers"), ("retention", "Returning customers", "Customers"),
        ("memberships", "Memberships", "Customers"), ("redemptions", "Membership redemptions", "Customers"), ("loyalty", "Loyalty points", "Customers"),
        ("loyalty-history", "Loyalty history", "Customers"), ("referrals", "Referrals", "Customers"),
        ("attendance", "Attendance", "Staff"), ("performance", "Staff performance", "Staff"), ("salary", "Salary", "Staff"), ("leave", "Leave", "Staff"), ("reviews", "Customer ratings", "Staff"),
        ("inventory", "Inventory valuation", "Stock"), ("low-stock", "Low stock", "Stock"), ("expiry", "Expired and expiring stock", "Stock"),
        ("movements", "Stock movement", "Stock"), ("consumption", "Material consumption", "Stock"),
        ("staff-consumption", "Consumption by staff", "Stock"), ("material-cost", "Service material cost", "Stock"), ("supplier-ledger", "Supplier ledger", "Money"),
        ("purchases", "Purchases", "Stock"), ("suppliers", "Suppliers", "Stock"),
    ];

    public async Task<Report> RunAsync(string key, DateOnly from, DateOnly to, int? branch)
    {
        var meta = All.FirstOrDefault(r => r.Key == key);
        if (meta.Key is null) throw new BusinessException("Unknown report.");
        if (db.CurrentBranchId is int assigned)
        {
            if (RequiresSalonWideScope(key) || branch is int requested && requested != assigned)
                throw new UnauthorizedAccessException("This report is outside your assigned branch.");
        }
        if (to < from || to == DateOnly.MaxValue || to.DayNumber - from.DayNumber > 3660)
            throw new BusinessException("Choose a sensible date range.");
        var start = clock.ToUtc(from.ToDateTime(TimeOnly.MinValue));
        var end = clock.ToUtc(to.AddDays(1).ToDateTime(TimeOnly.MinValue));
        DateOnly Day(DateTime utc) => DateOnly.FromDateTime(clock.ToLocal(utc));
        var branches = await db.Branches.AsNoTracking().ToDictionaryAsync(b => b.Id, b => b.Name);
        Report Make(string[] columns, IEnumerable<object?[]> rows, string? note = null) => new(meta.Title, columns, rows.ToList(), note);

        var sales = db.Invoices.AsNoTracking().Where(i => i.Status == InvoiceStatus.Finalized && i.CreatedDate >= start && i.CreatedDate < end && (branch == null || i.BranchId == branch));
        var lines = db.InvoiceLines.AsNoTracking().Where(l => sales.Any(i => i.Id == l.InvoiceId));

        switch (key)
        {
            case "sales-day" or "sales-month" or "sales-year":
            {
                var rows = await sales.Select(i => new { i.CreatedDate, Taxable = i.Taxable - i.CreditedTaxable, Gst = i.Total - i.Taxable - (i.Credited - i.CreditedTaxable), Total = i.Total - i.Credited, i.Paid }).ToListAsync();
                var format = key == "sales-day" ? "yyyy-MM-dd" : key == "sales-month" ? "yyyy-MM" : "yyyy";
                return Make(["Period", "Bills", "Taxable", "GST", "Total", "Unpaid"], rows.GroupBy(r => Day(r.CreatedDate).ToString(format)).OrderBy(g => g.Key)
                    .Select(g => new object?[] { g.Key, g.Count(), g.Sum(x => x.Taxable), g.Sum(x => x.Gst), g.Sum(x => x.Total), g.Sum(x => x.Total - x.Paid) }));
            }
            case "services" or "products":
            {
                var kind = key == "services" ? ItemKind.Service : ItemKind.Product;
                var rows = await lines.Where(l => l.Kind == kind).GroupBy(l => l.Description)
                    .Select(g => new { g.Key, Qty = g.Sum(x => x.Quantity - x.CreditedQuantity), Taxable = g.Sum(x => x.Taxable - x.CreditedTaxable), Tax = g.Sum(x => x.Tax - x.CreditedTax), Total = g.Sum(x => x.Total - x.CreditedTaxable - x.CreditedTax) }).ToListAsync();
                return Make(["Item", "Quantity", "Taxable", "GST", "Total"], rows.OrderByDescending(r => r.Total).Select(r => new object?[] { r.Key, r.Qty, r.Taxable, r.Tax, r.Total }));
            }
            case "customers":
            {
                var rows = await sales.Select(i => new { Name = i.Customer != null ? i.Customer.FullName : "Walk-in", Mobile = i.Customer != null ? i.Customer.Mobile : "", Total = i.Total - i.Credited }).ToListAsync();
                return Make(["Customer", "Mobile", "Bills", "Total"], rows.GroupBy(r => (r.Name, r.Mobile)).Select(g => new object?[] { g.Key.Name, g.Key.Mobile, g.Count(), g.Sum(x => x.Total) }).OrderByDescending(r => (decimal)r[3]!));
            }
            case "staff" or "performance":
            {
                var names = await db.Employees.AsNoTracking().ToDictionaryAsync(e => e.Id, e => e.FullName);
                var rows = await lines.Where(l => l.EmployeeId != null).GroupBy(l => l.EmployeeId!.Value)
                    .Select(g => new { g.Key, Services = g.Where(x => x.Kind == ItemKind.Service).Sum(x => x.Quantity - x.CreditedQuantity), Revenue = g.Sum(x => x.Taxable - x.CreditedTaxable), Commission = g.Sum(x => x.Commission) }).ToListAsync();
                if (key == "staff")
                    return Make(["Staff", "Services", "Revenue before GST", "Commission"], rows.Select(r => new object?[] { names.GetValueOrDefault(r.Key, "-"), r.Services, r.Revenue, r.Commission }));
                var targets = await db.Employees.AsNoTracking().ToDictionaryAsync(e => e.Id, e => e.MonthlyTarget);
                var months = (to.Year - from.Year) * 12 + to.Month - from.Month + 1;
                return Make(["Staff", "Services", "Revenue", "Target for period", "Achieved %"], rows.Select(r =>
                {
                    var target = targets.GetValueOrDefault(r.Key) * months;
                    return new object?[] { names.GetValueOrDefault(r.Key, "-"), r.Services, r.Revenue, target, target > 0 ? Math.Round(r.Revenue * 100 / target, 1) : (object)"-" };
                }));
            }
            case "branches":
            {
                var rows = await sales.GroupBy(i => i.BranchId).Select(g => new { g.Key, Bills = g.Count(), Total = g.Sum(x => x.Total - x.Credited) }).ToListAsync();
                return Make(["Branch", "Bills", "Total"], rows.Select(r => new object?[] { branches[r.Key], r.Bills, r.Total }));
            }
            case "payments":
            {
                var rows = await db.Payments.AsNoTracking().Where(p => p.CreatedDate >= start && p.CreatedDate < end && db.Invoices.Any(i => i.Id == p.InvoiceId && (branch == null || i.BranchId == branch)))
                    .GroupBy(p => p.Mode).Select(g => new { g.Key, In = g.Where(x => x.Amount > 0).Sum(x => x.Amount), Out = -g.Where(x => x.Amount < 0).Sum(x => x.Amount) }).ToListAsync();
                return Make(["Mode", "Received", "Refunded", "Net"], rows.Select(r => new object?[] { r.Key.ToString(), r.In, r.Out, r.In - r.Out }));
            }
            case "gst":
            {
                var rows = await lines.Join(db.Invoices, l => l.InvoiceId, i => i.Id, (l, i) => new { l.GstPercent, InterState = i.Igst > 0, Taxable = l.Taxable - l.CreditedTaxable, Tax = l.Tax - l.CreditedTax })
                    .GroupBy(x => new { x.GstPercent, x.InterState }).Select(g => new { g.Key.GstPercent, g.Key.InterState, Taxable = g.Sum(x => x.Taxable), Tax = g.Sum(x => x.Tax) }).ToListAsync();
                return Make(["GST rate %", "Taxable value", "CGST", "SGST", "IGST", "Total tax"], rows.GroupBy(r => r.GstPercent).OrderBy(g => g.Key).Select(g =>
                {
                    var within = g.Where(x => !x.InterState).Sum(x => x.Tax);
                    var half = Math.Round(within / 2, 2, MidpointRounding.AwayFromZero);
                    return new object?[] { g.Key.ToString("0.##"), g.Sum(x => x.Taxable), half, within - half, g.Where(x => x.InterState).Sum(x => x.Tax), g.Sum(x => x.Tax) };
                }), "Net of credit notes. CGST/SGST are split per rate and can differ from invoice totals by paise. Check with your accountant before filing.");
            }
            case "discounts":
            {
                var rows = await sales.Where(i => i.Discount > 0).OrderBy(i => i.Id).ToListAsync();
                return Make(["Date", "Invoice", "Coupon", "Points used", "Discount", "Total"], rows.Select(i => new object?[] { Day(i.CreatedDate), i.Number, i.CouponCode, i.PointsRedeemed, i.Discount, i.Total - i.Credited }));
            }
            case "refunds":
            {
                var rows = await db.Invoices.AsNoTracking().Where(i => i.Status != InvoiceStatus.Finalized && i.RefundedUtc >= start && i.RefundedUtc < end && (branch == null || i.BranchId == branch)).ToListAsync();
                var notes = await db.CreditNotes.AsNoTracking().Where(c => c.CreatedDate >= start && c.CreatedDate < end && (branch == null || c.BranchId == branch)).ToListAsync();
                return Make(["Date", "Document", "Type", "Value", "Money returned"], rows.Select(i => new object?[] { Day(i.RefundedUtc!.Value), i.Number, i.Status.ToString(), i.Total, i.Paid })
                    .Concat(notes.Select(c => new object?[] { Day(c.CreatedDate), c.Number, "Credit note", c.Total, c.MoneyReturned })));
            }
            case "outstanding":
            {
                var rows = await db.Invoices.AsNoTracking().Include(i => i.Customer).Where(i => i.Status == InvoiceStatus.Finalized && i.Paid < i.Total - i.Credited && (branch == null || i.BranchId == branch)).OrderBy(i => i.Id).ToListAsync();
                return Make(["Date", "Invoice", "Customer", "Mobile", "Balance"], rows.Select(i => new object?[] { Day(i.CreatedDate), i.Number, i.Customer?.FullName, i.Customer?.Mobile, i.Balance }), "All unpaid bills, whatever the dates chosen.");
            }
            case "branchcompare":
                return await BranchCompareAsync(meta.Title, start, end, db.CurrentBranchId);
            case "giftcards":
                return await GiftCardsAsync(meta.Title, from, to);
            case "aging":
                return await AgingAsync(meta.Title, to, branch);
            default:
                return await OtherAsync(key, meta.Title, from, to, start, end, branch, branches);
        }
    }
}
