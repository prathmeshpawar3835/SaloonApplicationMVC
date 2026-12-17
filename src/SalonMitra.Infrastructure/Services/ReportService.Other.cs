using Microsoft.EntityFrameworkCore;
using SalonMitra.Domain.Enums;

namespace SalonMitra.Infrastructure.Services;

public partial class ReportService
{
    private async Task<Report> OtherAsync(string key, string title, DateOnly from, DateOnly to, DateTime start, DateTime end, int? branch, Dictionary<int, string> branches)
    {
        DateOnly Day(DateTime utc) => DateOnly.FromDateTime(clock.ToLocal(utc));
        Report Make(string[] columns, IEnumerable<object?[]> rows, string? note = null) => new(title, columns, rows.ToList(), note);
        var products = await db.Products.AsNoTracking().ToDictionaryAsync(p => p.Id);
        var moves = db.StockMovements.AsNoTracking().Where(m => m.CreatedDate >= start && m.CreatedDate < end && (branch == null || m.BranchId == branch));

        switch (key)
        {
            case "expenses":
            {
                var rows = await db.Expenses.AsNoTracking().Where(e => e.Status == ExpenseStatus.Approved && e.Date >= from && e.Date <= to && (branch == null || e.BranchId == branch)).OrderBy(e => e.Date).ToListAsync();
                return Make(["Date", "Branch", "Category", "Mode", "Note", "Amount"], rows.Select(e => new object?[] { e.Date, branches[e.BranchId], e.Category, e.Mode.ToString(), e.Note, e.Amount }));
            }
            case "leave":
            {
                var rows = await db.Leaves.AsNoTracking().Include(l => l.Employee).Where(l => l.From <= to && l.To >= from && (branch == null || l.BranchId == branch)).OrderBy(l => l.From).ToListAsync();
                return Make(["Staff", "Type", "From", "To", "Days", "Status", "Reason"], rows.Select(l => new object?[] { l.Employee?.FullName, l.Type.ToString(), l.From, l.To, l.Days, l.Status.ToString(), l.Reason }));
            }
            case "reviews":
            {
                var rows = await db.Reviews.AsNoTracking().Include(r => r.Customer).Include(r => r.Employee).Where(r => r.CreatedDate >= start && r.CreatedDate < end && (branch == null || r.BranchId == branch)).OrderByDescending(r => r.Id).ToListAsync();
                return Make(["Date", "Staff", "Customer", "Rating", "Comment"], rows.Select(r => new object?[] { DateOnly.FromDateTime(clock.ToLocal(r.CreatedDate)), r.Employee?.FullName, r.Customer?.FullName, r.Rating, r.Comment }));
            }
            case "cash":
            {
                var rows = await db.CashDays.AsNoTracking().Where(c => c.Date >= from && c.Date <= to && (branch == null || c.BranchId == branch)).OrderBy(c => c.Date).ToListAsync();
                return Make(["Date", "Branch", "Opening", "Expected", "Counted", "Difference"], rows.Select(c => new object?[] { c.Date, branches[c.BranchId], c.Opening, c.Expected, c.Counted, c.Counted - c.Expected }));
            }
            case "profit":
            {
                var sales = db.Invoices.Where(i => i.Status == InvoiceStatus.Finalized && i.CreatedDate >= start && i.CreatedDate < end && (branch == null || i.BranchId == branch));
                var revenue = await sales.SumAsync(i => i.Taxable - i.CreditedTaxable);
                var sold = await db.InvoiceLines.Where(l => l.Kind == ItemKind.Product && sales.Any(i => i.Id == l.InvoiceId)).Select(l => new { l.ItemId, Quantity = l.Quantity - l.CreditedQuantity }).ToListAsync();
                var used = await moves.Where(m => m.Type == StockMovementType.Consumption || m.Type == StockMovementType.Damaged || m.Type == StockMovementType.Expired || m.Type == StockMovementType.Wastage)
                    .Select(m => new { m.ProductId, m.Quantity }).ToListAsync();
                var goods = Math.Round(sold.Sum(s => s.Quantity * products[s.ItemId].PurchasePrice), 2);
                var material = Math.Round(used.Sum(m => -m.Quantity * products[m.ProductId].PurchasePrice), 2);
                var expenses = await db.Expenses.Where(e => e.Status == ExpenseStatus.Approved && e.Date >= from && e.Date <= to && (branch == null || e.BranchId == branch)).SumAsync(e => e.Amount);
                var salaries = await db.Payslips.Where(p => p.PaidOn >= from && p.PaidOn <= to && (branch == null || p.BranchId == branch)).SumAsync(p => p.Net);
                return Make(["Line", "Amount"],
                [
                    ["Sales before GST", revenue], ["Cost of products sold", -goods], ["Materials used, damaged and expired", -material],
                    ["Gross profit", revenue - goods - material], ["Expenses", -expenses], ["Salaries paid", -salaries],
                    ["Net profit", revenue - goods - material - expenses - salaries]
                ], "Stock is costed at today's weighted average purchase price. Salaries count on the day paid; advances count when recovered through a payslip.");
            }
            case "appointments":
            {
                var rows = await db.Appointments.AsNoTracking().Include(a => a.Customer).Include(a => a.Employee).Include(a => a.Items).ThenInclude(i => i.Service)
                    .Where(a => a.StartUtc >= start && a.StartUtc < end && (branch == null || a.BranchId == branch)).OrderBy(a => a.StartUtc).ToListAsync();
                return Make(["Date", "Time", "Customer", "Staff", "Services", "Status"], rows.Select(a => new object?[] { Day(a.StartUtc), clock.ToLocal(a.StartUtc).ToString(Prefs.Time), a.Customer?.FullName, a.Employee?.FullName, string.Join(", ", a.Items.Select(i => i.Service?.Name)), a.Status.ToString() }));
            }
            case "new-customers":
            {
                var rows = await db.Customers.AsNoTracking().Where(c => c.CreatedDate >= start && c.CreatedDate < end).OrderBy(c => c.Id).ToListAsync();
                return Make(["Added on", "Name", "Mobile", "Points"], rows.Select(c => new object?[] { Day(c.CreatedDate), c.FullName, c.Mobile, c.LoyaltyPoints }));
            }
            case "retention":
            {
                var visits = await db.Invoices.AsNoTracking().Where(i => i.Status == InvoiceStatus.Finalized && i.CustomerId != null && i.CreatedDate < end && (branch == null || i.BranchId == branch))
                    .Select(i => new { i.CustomerId, i.CreatedDate, i.Customer!.FullName, i.Customer.Mobile }).ToListAsync();
                var rows = visits.GroupBy(v => v.CustomerId).Where(g => g.Count() > 1 && g.Any(v => v.CreatedDate >= start))
                    .Select(g => new object?[] { g.First().FullName, g.First().Mobile, g.Count(), Day(g.Min(v => v.CreatedDate)), Day(g.Max(v => v.CreatedDate)) });
                return Make(["Customer", "Mobile", "Visits", "First visit", "Last visit"], rows, "Customers who visited in the period and had been billed more than once.");
            }
            case "memberships":
            {
                var rows = await db.Memberships.AsNoTracking().Include(m => m.Customer).Include(m => m.Plan).Where(m => m.StartsOn >= from && m.StartsOn <= to
                    && (db.CurrentBranchId == null || db.Invoices.Any(i => i.Id == m.InvoiceId && i.BranchId == branch))).ToListAsync();
                return Make(["Sold", "Customer", "Plan", "Ends", "Sessions left", "Status", "Price"], rows.Select(m => new object?[] { m.StartsOn, m.Customer?.FullName, m.Plan?.Name, m.EndsOn, m.SessionsLeft?.ToString() ?? "-", m.Status.ToString(), m.Plan?.Price }));
            }
            case "loyalty":
            {
                var rows = await db.Customers.AsNoTracking().Where(c => c.LoyaltyPoints > 0).OrderByDescending(c => c.LoyaltyPoints).ToListAsync();
                return Make(["Customer", "Mobile", "Points"], rows.Select(c => new object?[] { c.FullName, c.Mobile, c.LoyaltyPoints }), "Current balances.");
            }
            case "attendance":
            {
                var rows = await db.Attendances.AsNoTracking().Where(a => a.Date >= from && a.Date <= to && (branch == null || a.BranchId == branch)).OrderBy(a => a.Date).ToListAsync();
                var names = await db.Employees.AsNoTracking().ToDictionaryAsync(e => e.Id, e => e.FullName);
                return Make(["Date", "Staff", "In", "Out", "Hours"], rows.Select(a => new object?[] { a.Date, names.GetValueOrDefault(a.EmployeeId), clock.ToLocal(a.CheckInUtc).ToString(Prefs.Time), a.CheckOutUtc is DateTime o ? clock.ToLocal(o).ToString(Prefs.Time) : "-", a.CheckOutUtc is DateTime x ? Math.Round((decimal)(x - a.CheckInUtc).TotalHours, 2) : 0m }));
            }
            case "salary":
            {
                var rows = await db.Payslips.AsNoTracking().Include(p => p.Employee).Where(p => (branch == null || p.BranchId == branch) && p.Year * 100 + p.Month >= from.Year * 100 + from.Month && p.Year * 100 + p.Month <= to.Year * 100 + to.Month).ToListAsync();
                return Make(["Month", "Staff", "Basic", "Commission", "Net", "Status"], rows.OrderBy(p => p.Year).ThenBy(p => p.Month).Select(p => new object?[] { $"{p.Year}-{p.Month:00}", p.Employee?.FullName, p.Basic, p.Commission, p.Net, p.Status.ToString() }));
            }
            case "inventory" or "low-stock":
            {
                var stock = await db.Stocks.AsNoTracking().Where(s => branch == null || s.BranchId == branch).ToListAsync();
                if (key == "low-stock") stock = stock.Where(s => s.Quantity <= products[s.ProductId].MinimumStock).ToList();
                return Make(["Product", "SKU", "Branch", "Quantity", "Average cost", "Value"], stock.Select(s => { var p = products[s.ProductId]; return new object?[] { p.Name, p.Sku, branches[s.BranchId], s.Quantity, p.PurchasePrice, Math.Round(s.Quantity * p.PurchasePrice, 2) }; }));
            }
            case "expiry":
            {
                var limit = clock.Today.AddDays(60);
                var rows = await db.PurchaseLines.AsNoTracking().Where(l => l.ExpiryDate != null && l.ExpiryDate <= limit && l.ReturnedQuantity < l.Quantity
                    && db.Purchases.Any(p => p.Id == l.PurchaseId && p.Status == PurchaseStatus.Received && (branch == null || p.BranchId == branch))).OrderBy(l => l.ExpiryDate).ToListAsync();
                return Make(["Expiry", "Product", "Batch", "Quantity received", "State"], rows.Select(l => new object?[] { l.ExpiryDate!.Value, products[l.ProductId].Name, l.BatchNumber, l.Quantity - l.ReturnedQuantity, l.ExpiryDate < clock.Today ? "Expired" : "Within 60 days" }),
                    "By received batch. Sales are not tracked per batch, so check the shelf.");
            }
            case "movements" or "consumption":
            {
                if (key == "consumption") moves = moves.Where(m => m.Type == StockMovementType.Consumption || m.Type == StockMovementType.Wastage);
                var rows = await moves.OrderBy(m => m.Id).ToListAsync();
                var staff = await db.Employees.AsNoTracking().ToDictionaryAsync(e => e.Id, e => e.FullName);
                var services = await db.Services.AsNoTracking().ToDictionaryAsync(e => e.Id, e => e.Name);
                return Make(["Date", "Product", "Branch", "Type", "Packs", "Cost", "Service", "Staff", "Reference"], rows.Select(m => new object?[] { Day(m.CreatedDate), products[m.ProductId].Name, branches[m.BranchId], m.Type.ToString(), m.Quantity, Math.Round(Math.Abs(m.Quantity) * products[m.ProductId].PurchasePrice, 2),
                    m.ServiceId is int v ? services.GetValueOrDefault(v) : null, m.EmployeeId is int e ? staff.GetValueOrDefault(e) : null, m.Reference }));
            }
            case "staff-consumption":
            {
                var rows = await moves.Where(m => m.EmployeeId != null && (m.Type == StockMovementType.Consumption || m.Type == StockMovementType.Wastage)).ToListAsync();
                var staff = await db.Employees.AsNoTracking().ToDictionaryAsync(e => e.Id, e => e.FullName);
                return Make(["Staff", "Product", "Packs used", "Packs wasted", "Cost"], rows.GroupBy(m => (m.EmployeeId!.Value, m.ProductId)).Select(g => new object?[] {
                    staff.GetValueOrDefault(g.Key.Item1), products[g.Key.ProductId].Name, -g.Where(m => m.Type == StockMovementType.Consumption).Sum(m => m.Quantity),
                    -g.Where(m => m.Type == StockMovementType.Wastage).Sum(m => m.Quantity), Math.Round(-g.Sum(m => m.Quantity) * products[g.Key.ProductId].PurchasePrice, 2) }));
            }
            case "material-cost":
            {
                var sales = db.Invoices.Where(i => i.Status == InvoiceStatus.Finalized && i.CreatedDate >= start && i.CreatedDate < end && (branch == null || i.BranchId == branch));
                var done = await db.InvoiceLines.Where(l => l.Kind == ItemKind.Service && sales.Any(i => i.Id == l.InvoiceId))
                    .GroupBy(l => l.ItemId).Select(g => new { g.Key, Quantity = g.Sum(x => x.Quantity - x.CreditedQuantity), Revenue = g.Sum(x => x.Taxable - x.CreditedTaxable) }).ToListAsync();
                var standard = (await db.ServiceMaterials.AsNoTracking().ToListAsync()).GroupBy(m => m.ServiceId)
                    .ToDictionary(g => g.Key, g => g.Sum(m => m.Amount / products[m.ProductId].ContentPerUnit * products[m.ProductId].PurchasePrice));
                var names = await db.Services.AsNoTracking().ToDictionaryAsync(e => e.Id, e => e.Name);
                return Make(["Service", "Times done", "Material cost each", "Material cost", "Revenue", "Margin"], done.Select(d =>
                {
                    var each = Math.Round(standard.GetValueOrDefault(d.Key), 2);
                    return new object?[] { names.GetValueOrDefault(d.Key, "-"), d.Quantity, each, Math.Round(each * d.Quantity, 2), d.Revenue, Math.Round(d.Revenue - each * d.Quantity, 2) };
                }), "Standard quantities from each service's material list, at today's average cost.");
            }
            case "redemptions":
            {
                var rows = await db.InvoiceLines.AsNoTracking().Where(l => l.MembershipId != null && db.Invoices.Any(i => i.Id == l.InvoiceId && i.Status == InvoiceStatus.Finalized && i.CreatedDate >= start && i.CreatedDate < end && (branch == null || i.BranchId == branch)))
                    .Join(db.Invoices, l => l.InvoiceId, i => i.Id, (l, i) => new { i.CreatedDate, i.Number, Customer = i.Customer!.FullName, l.Description, l.SessionsUsed, l.Discount }).ToListAsync();
                return Make(["Date", "Invoice", "Customer", "Service", "Sessions used", "Value given"], rows.Select(r => new object?[] { Day(r.CreatedDate), r.Number, r.Customer, r.Description, r.SessionsUsed, r.Discount }));
            }
            case "loyalty-history":
            {
                var rows = await db.LoyaltyTransactions.AsNoTracking().Include(t => t.Customer).Where(t => t.CreatedDate >= start && t.CreatedDate < end
                    && (branch == null || db.Invoices.Any(i => i.Id == t.InvoiceId && i.BranchId == branch))).OrderBy(t => t.Id).ToListAsync();
                return Make(["Date", "Customer", "Mobile", "Points", "Why"], rows.Select(t => new object?[] { Day(t.CreatedDate), t.Customer?.FullName, t.Customer?.Mobile, t.Points, t.Reason }));
            }
            case "referrals":
            {
                var rows = await db.Customers.AsNoTracking().Where(c => c.ReferredById != null && c.CreatedDate >= start && c.CreatedDate < end).ToListAsync();
                var by = rows.Select(c => c.ReferredById!.Value).Distinct().ToList();
                var names = await db.Customers.AsNoTracking().Where(c => by.Contains(c.Id)).ToDictionaryAsync(c => c.Id, c => c.FullName);
                return Make(["Joined", "Customer", "Mobile", "Referred by"], rows.Select(c => new object?[] { Day(c.CreatedDate), c.FullName, c.Mobile, names.GetValueOrDefault(c.ReferredById!.Value) }));
            }
            case "supplier-ledger":
            {
                var suppliers = await db.Suppliers.AsNoTracking().ToDictionaryAsync(x => x.Id, x => x.Name);
                var bought = await db.Purchases.AsNoTracking().Where(p => p.Status == PurchaseStatus.Received && p.Date >= from && p.Date <= to && (branch == null || p.BranchId == branch)).ToListAsync();
                var paid = await db.SupplierPayments.AsNoTracking().Where(p => p.CreatedDate >= start && p.CreatedDate < end && db.Purchases.Any(x => x.Id == p.PurchaseId && (branch == null || x.BranchId == branch))).ToListAsync();
                var rows = bought.Select(p => (p.SupplierId, p.Date, Entry: $"Bill {p.BillNumber ?? p.Id.ToString()}", Owed: p.Total - p.Returned, Paid: 0m))
                    .Concat(paid.Select(p => (p.SupplierId, Date: Day(p.CreatedDate), Entry: $"Paid by {p.Mode} {p.Reference}", Owed: 0m, Paid: p.Amount)));
                return Make(["Supplier", "Date", "Entry", "Purchased", "Paid"], rows.OrderBy(r => suppliers[r.SupplierId]).ThenBy(r => r.Date).Select(r => new object?[] { suppliers[r.SupplierId], r.Date, r.Entry, r.Owed, r.Paid }), "Bills are shown net of returns.");
            }
            case "purchases" or "suppliers":
            {
                var rows = await db.Purchases.AsNoTracking().Include(p => p.Supplier).Where(p => p.Status == PurchaseStatus.Received && p.Date >= from && p.Date <= to && (branch == null || p.BranchId == branch)).OrderBy(p => p.Date).ToListAsync();
                return key == "purchases"
                    ? Make(["Date", "Supplier", "Bill no", "Tax", "Total", "Paid", "Balance"], rows.Select(p => new object?[] { p.Date, p.Supplier?.Name, p.BillNumber, p.Tax, p.Total, p.Paid, p.Balance }))
                    : Make(["Supplier", "Purchases", "Total", "Returned", "Paid", "Balance"], rows.GroupBy(p => p.Supplier!.Name).Select(g => new object?[] { g.Key, g.Count(), g.Sum(x => x.Total), g.Sum(x => x.Returned), g.Sum(x => x.Paid), g.Sum(x => x.Balance) }));
            }
            default:
                throw new BusinessException("Unknown report.");
        }
    }

    /// <summary>What each customer owes, split by how old the money is. The "to" date is the day it is worked out for.</summary>
    private async Task<Report> AgingAsync(string title, DateOnly asOf, int? branch)
    {
        var customers = await db.Customers.AsNoTracking().ToDictionaryAsync(c => c.Id);
        var open = await db.Invoices.AsNoTracking()
            .Where(i => i.CustomerId != null && i.Status == InvoiceStatus.Finalized && i.Total - i.Credited - i.Paid > 0 && (branch == null || i.BranchId == branch))
            .Select(i => new { Customer = i.CustomerId!.Value, i.CreatedDate, Balance = i.Total - i.Credited - i.Paid }).ToListAsync();
        var entries = branch == null ? await db.LedgerEntries.AsNoTracking().ToListAsync() : [];
        var items = new Dictionary<int, List<(DateOnly Date, decimal Amount)>>();
        void Add(int customer, DateOnly date, decimal amount)
        {
            if (!items.TryGetValue(customer, out var list)) items[customer] = list = [];
            list.Add((date, amount));
        }
        foreach (var i in open) Add(i.Customer, DateOnly.FromDateTime(clock.ToLocal(i.CreatedDate)), i.Balance);
        foreach (var group in entries.GroupBy(e => e.CustomerId))
        {
            // Money received against the old khata is taken off the oldest entries first.
            var credit = group.Sum(e => e.Credit);
            foreach (var e in group.Where(e => e.Debit > 0).OrderBy(e => e.EntryDate).ThenBy(e => e.Id))
            {
                var taken = Math.Min(credit, e.Debit);
                credit -= taken;
                if (e.Debit - taken > 0) Add(group.Key, e.EntryDate, e.Debit - taken);
            }
        }
        var rows = items.Where(x => customers.ContainsKey(x.Key)).Select(x =>
        {
            decimal Within(int from, int to) => x.Value.Where(v => Math.Max(0, asOf.DayNumber - v.Date.DayNumber) is var age && age >= from && age <= to).Sum(v => v.Amount);
            var c = customers[x.Key];
            return new object?[] { c.FullName, c.Mobile, Within(0, 30), Within(31, 60), Within(61, 90), Within(91, int.MaxValue), x.Value.Sum(v => v.Amount) };
        }).OrderByDescending(r => (decimal)r[6]!).ToList();
        return new Report(title, ["Customer", "Mobile", "Up to 30 days", "31 to 60 days", "61 to 90 days", "Over 90 days", "Total owed"], rows,
            "Unpaid bills and old khata balances as on the To date, by how long ago they were billed. Money received against the old khata is taken off the oldest entries first. Old khata balances are left out when one branch is chosen.");
    }

    /// <summary>Gift cards sold in the period, how much of each is still unspent, and what customer wallets hold. Neither is revenue until spent.</summary>
    private async Task<Report> GiftCardsAsync(string title, DateOnly from, DateOnly to)
    {
        var start = clock.ToUtc(from.ToDateTime(TimeOnly.MinValue));
        var end = clock.ToUtc(to.ToDateTime(TimeOnly.MinValue)).AddDays(1);
        var cards = await db.GiftCards.AsNoTracking().Where(c => c.CreatedDate >= start && c.CreatedDate < end).OrderBy(c => c.Id).ToListAsync();
        var rows = cards.Select(c => new object?[] { StoredValueService.Pretty(c.Code), clock.ToLocal(c.CreatedDate).ToString("dd MMM yyyy"), c.RecipientName ?? "", c.SoldMode.ToString(), c.InitialValue, c.InitialValue - c.Balance, c.Balance, StoredValueService.StatusOf(c, clock.Today) }).ToList();
        var wallets = await db.WalletEntries.AsNoTracking().SumAsync(w => (decimal?)w.Amount) ?? 0;
        var topups = await db.WalletEntries.AsNoTracking().Where(w => w.Kind == Domain.Entities.WalletKind.TopUp && w.CreatedDate >= start && w.CreatedDate < end).SumAsync(w => (decimal?)w.Amount) ?? 0;
        return new Report(title, ["Code", "Sold on", "For", "Paid by", "Value", "Spent", "Balance", "Status"], rows,
            $"Wallet top-ups in this period: {topups:0.00}. All customer wallets hold {wallets:0.00} today. Money in cards and wallets is owed to customers, so it is counted as revenue only when spent on a bill.");
    }

    /// <summary>Every branch side by side for the period: sales, bills, average bill, bookings, no-shows and rating.</summary>
    private async Task<Report> BranchCompareAsync(string title, DateTime start, DateTime end, int? allowedBranch)
    {
        var branches = await db.Branches.AsNoTracking().Where(b => b.IsActive && (allowedBranch == null || b.Id == allowedBranch))
            .OrderBy(b => b.Name).ToListAsync();
        var sales = (await db.Invoices.AsNoTracking().Where(i => i.Status == InvoiceStatus.Finalized && i.CreatedDate >= start && i.CreatedDate < end)
            .GroupBy(i => i.BranchId).Select(g => new { g.Key, Bills = g.Count(), Total = g.Sum(x => x.Total - x.Credited) }).ToListAsync()).ToDictionary(x => x.Key);
        var visits = (await db.Appointments.AsNoTracking().Where(a => a.StartUtc >= start && a.StartUtc < end)
            .GroupBy(a => a.BranchId).Select(g => new { g.Key, All = g.Count(), Done = g.Count(a => a.Status == AppointmentStatus.Completed), NoShow = g.Count(a => a.Status == AppointmentStatus.NoShow) }).ToListAsync()).ToDictionary(x => x.Key);
        var ratings = (await db.Reviews.AsNoTracking().Where(r => r.CreatedDate >= start && r.CreatedDate < end)
            .GroupBy(r => r.BranchId).Select(g => new { g.Key, Avg = g.Average(r => (double)r.Rating) }).ToListAsync()).ToDictionary(x => x.Key, x => x.Avg);
        var rows = branches.Select(b =>
        {
            var s = sales.GetValueOrDefault(b.Id); var v = visits.GetValueOrDefault(b.Id);
            var bills = s?.Bills ?? 0; var total = s?.Total ?? 0;
            return new object?[] { b.Name, total, bills, bills == 0 ? 0m : Math.Round(total / bills, 2), v?.All ?? 0, v?.Done ?? 0, v?.NoShow ?? 0, ratings.TryGetValue(b.Id, out var r) ? Math.Round(r, 1) : 0.0 };
        }).ToList();
        return new Report(title, ["Branch", "Sales", "Bills", "Average bill", "Bookings", "Completed", "No-shows", "Average rating"], rows,
            "Sales are net of credit notes. A rating of 0 means no ratings in the period. Customers and memberships are shared by every branch, so a customer can be billed at any of them.");
    }
}
