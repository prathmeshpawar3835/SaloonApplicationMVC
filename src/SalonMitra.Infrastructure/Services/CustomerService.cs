using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using SalonMitra.Domain.Entities;
using SalonMitra.Infrastructure.Data;

namespace SalonMitra.Infrastructure.Services;

public record ImportRow(string Name, string Mobile, string? Email, DateOnly? DateOfBirth, DateOnly? Anniversary, string? Gender, string? Tags, string? Notes, bool MarketingOptIn);
public record ImportResult(int Added, int Skipped, IReadOnlyList<string> Problems);
public record DuplicateGroup(string Why, IReadOnlyList<Customer> Customers);

public partial class CustomerService(AppDbContext db, SubscriptionService subscriptions)
{
    [GeneratedRegex(@"^\+?[0-9]{10,14}$")]
    private static partial Regex MobilePattern();

    private int TenantId => db.CurrentTenantId ?? throw new UnauthorizedAccessException();

    /// <summary>Adds new customers only; a mobile number already on file is left as it is.</summary>
    public async Task<ImportResult> ImportAsync(IReadOnlyList<ImportRow> rows)
    {
        if (rows.Count > 5000) throw new BusinessException("Import up to 5000 customers at a time.");
        var problems = new List<string>();
        var known = (await db.Customers.Select(c => c.Mobile).ToListAsync()).Select(Last10).ToHashSet();
        var fresh = new List<Customer>();
        var skipped = 0;
        for (var n = 0; n < rows.Count; n++)
        {
            var row = rows[n];
            var mobile = (row.Mobile ?? "").Replace(" ", "").Replace("-", "");
            if (string.IsNullOrWhiteSpace(row.Name) || !MobilePattern().IsMatch(mobile))
            {
                problems.Add($"Row {n + 2}: a name and a mobile number of 10 to 14 digits are needed.");
                continue;
            }
            if (!known.Add(Last10(mobile))) { skipped++; continue; }
            fresh.Add(new Customer
            {
                FullName = Cut(row.Name, 100)!, Mobile = mobile, Email = Cut(row.Email, 200), DateOfBirth = row.DateOfBirth, Anniversary = row.Anniversary,
                Gender = Cut(row.Gender, 20), Tags = Cut(row.Tags, 200), Notes = Cut(row.Notes, 1000), MarketingOptIn = row.MarketingOptIn
            });
        }
        if (fresh.Count > 0)
        {
            var total = await db.Customers.CountAsync() + fresh.Count;
            await subscriptions.EnsureWithinLimitAsync(TenantId, s => s.MaxCustomers, total - 1, "customers");
            db.Customers.AddRange(fresh);
            db.Audit("Customers imported", $"{fresh.Count} added, {skipped} already on file");
            await db.SaveChangesAsync();
        }
        return new(fresh.Count, skipped, problems.Take(20).ToList());
    }

    private static string? Cut(string? value, int length) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim() is var v && v.Length > length ? v[..length] : value.Trim();

    /// <summary>The customer behind a typed name and/or mobile. Nothing is required: with no mobile a stand-in number keeps the one-customer-per-number rule.</summary>
    public static async Task<Customer> QuickAsync(AppDbContext db, SubscriptionService subscriptions, int tenantId, string? name, string? mobile)
    {
        mobile = new string((mobile ?? "").Where(ch => char.IsDigit(ch) || ch == '+').ToArray());
        if (mobile.Length > 0 && !MobilePattern().IsMatch(mobile)) throw new BusinessException("The mobile number should have 10 to 14 digits. Fix it or leave it empty.");
        if (mobile.Length > 0)
        {
            var tail = Last10(mobile);
            var found = (await db.Customers.Where(c => c.Mobile.EndsWith(tail)).ToListAsync()).FirstOrDefault(c => Last10(c.Mobile) == tail);
            if (found is not null) return found;
        }
        await subscriptions.EnsureWithinLimitAsync(tenantId, s => s.MaxCustomers, await db.Customers.CountAsync(), "customers");
        var customer = new Customer { FullName = Cut(name, 100) ?? "Walk-in customer", Mobile = mobile };
        if (mobile.Length == 0)
            do customer.Mobile = "NO" + Random.Shared.Next(10_000_000, 99_999_999); while (await db.Customers.AnyAsync(c => c.Mobile == customer.Mobile));
        db.Customers.Add(customer);
        await db.SaveChangesAsync();
        return customer;
    }

    /// <summary>The customer a screen means: the one picked, or one found or created from a typed name and/or mobile. Used wherever staff choose a customer.</summary>
    public async Task<int> ResolveAsync(int? id, string? name, string? mobile)
    {
        if (id is int existing)
        {
            if (!await db.Customers.AnyAsync(c => c.Id == existing)) throw new BusinessException("Customer not found.");
            return existing;
        }
        if (string.IsNullOrWhiteSpace(name) && string.IsNullOrWhiteSpace(mobile))
            throw new BusinessException("Choose a customer, or type a name or mobile number to add a new one.");
        return (await QuickAsync(db, subscriptions, db.CurrentTenantId ?? throw new UnauthorizedAccessException(), name, mobile)).Id;
    }

    /// <summary>True for the stand-in number given to a customer who shared none.</summary>
    public static bool NoMobile(string mobile) => mobile.StartsWith("NO", StringComparison.Ordinal);

    private static string Last10(string mobile) => mobile.Length > 10 ? mobile[^10..] : mobile;

    /// <summary>Records that look like one person: same number, email or name.</summary>
    public async Task<IReadOnlyList<DuplicateGroup>> DuplicatesAsync()
    {
        var all = await db.Customers.AsNoTracking().OrderBy(c => c.Id).ToListAsync();
        var seen = new HashSet<string>();
        var groups = new List<DuplicateGroup>();
        void Find(string why, Func<Customer, string?> key)
        {
            foreach (var g in all.GroupBy(c => key(c)?.Trim().ToLowerInvariant()).Where(g => !string.IsNullOrEmpty(g.Key) && g.Count() > 1))
                if (seen.Add(string.Join(',', g.Select(c => c.Id)))) groups.Add(new(why, g.ToList()));
        }
        Find("Same mobile number", c => Last10(c.Mobile));
        Find("Same email", c => c.Email);
        Find("Same name", c => c.FullName);
        return groups.Take(100).ToList();
    }

    /// <summary>Moves everything from one record onto another and removes the empty one.</summary>
    public async Task MergeAsync(int keepId, int removeId)
    {
        if (keepId == removeId) throw new BusinessException("Choose two different customers.");
        await using var tx = await db.Database.BeginTransactionAsync();
        await db.LockAsync($"billing:{TenantId}");
        db.ChangeTracker.Clear();
        var keep = await db.Customers.SingleOrDefaultAsync(c => c.Id == keepId);
        var remove = await db.Customers.SingleOrDefaultAsync(c => c.Id == removeId);
        if (keep is null || remove is null) throw new BusinessException("Customer not found.");

        await db.Appointments.Where(x => x.CustomerId == removeId).ExecuteUpdateAsync(u => u.SetProperty(x => x.CustomerId, keepId));
        await db.Invoices.Where(x => x.CustomerId == removeId).ExecuteUpdateAsync(u => u.SetProperty(x => x.CustomerId, keepId));
        await db.Memberships.Where(x => x.CustomerId == removeId).ExecuteUpdateAsync(u => u.SetProperty(x => x.CustomerId, keepId));
        await db.Reviews.Where(x => x.CustomerId == removeId).ExecuteUpdateAsync(u => u.SetProperty(x => x.CustomerId, keepId));
        await db.Feedback.Where(x => x.CustomerId == removeId).ExecuteUpdateAsync(u => u.SetProperty(x => x.CustomerId, keepId));
        await db.LoyaltyTransactions.Where(x => x.CustomerId == removeId).ExecuteUpdateAsync(u => u.SetProperty(x => x.CustomerId, keepId));
        await db.PaymentOrders.Where(x => x.TenantId == TenantId && x.CustomerId == removeId).ExecuteUpdateAsync(u => u.SetProperty(x => x.CustomerId, keepId));
        await db.Customers.Where(x => x.ReferredById == removeId).ExecuteUpdateAsync(u => u.SetProperty(x => x.ReferredById, x => x.Id == keepId ? null : (int?)keepId));

        // Blanks on the kept record are filled from the other one.
        keep.LoyaltyPoints += remove.LoyaltyPoints;
        keep.Email ??= remove.Email;
        keep.DateOfBirth ??= remove.DateOfBirth;
        keep.Anniversary ??= remove.Anniversary;
        keep.Gender ??= remove.Gender;
        keep.Address ??= remove.Address;
        string? Both(string? a, string? b) => string.IsNullOrWhiteSpace(b) || a == b ? a : string.IsNullOrWhiteSpace(a) ? b : Cut($"{a}; {b}", 1000);
        (keep.Notes, keep.AllergyNotes, keep.PrivateNotes) = (Both(keep.Notes, remove.Notes), Both(keep.AllergyNotes, remove.AllergyNotes), Both(keep.PrivateNotes, remove.PrivateNotes));
        db.Customers.Remove(remove);
        db.Audit("Customers merged", $"{removeId} into {keepId}");
        await db.SaveChangesAsync();
        await tx.CommitAsync();
    }
}
