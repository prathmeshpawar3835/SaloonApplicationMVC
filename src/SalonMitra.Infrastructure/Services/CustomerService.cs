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
        await db.LockAsync($"saved-products:{TenantId}:{Math.Min(keepId, removeId)}");
        await db.LockAsync($"saved-products:{TenantId}:{Math.Max(keepId, removeId)}");
        await db.LockAsync($"saved-stylists:{TenantId}:{Math.Min(keepId, removeId)}");
        await db.LockAsync($"saved-stylists:{TenantId}:{Math.Max(keepId, removeId)}");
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
        await db.ShopOrders.Where(x => x.CustomerId == removeId).ExecuteUpdateAsync(u => u.SetProperty(x => x.CustomerId, keepId));
        var alreadySaved = db.SavedProducts.Where(row => row.CustomerId == keepId).Select(row => row.ProductId);
        await db.SavedProducts.Where(row => row.CustomerId == removeId && alreadySaved.Contains(row.ProductId)).ExecuteDeleteAsync();
        await db.SavedProducts.Where(row => row.CustomerId == removeId).ExecuteUpdateAsync(update => update.SetProperty(row => row.CustomerId, keepId));
        var savedStylists = db.SavedStylists.Where(row => row.CustomerId == keepId).Select(row => row.EmployeeId);
        await db.SavedStylists.Where(row => row.CustomerId == removeId && savedStylists.Contains(row.EmployeeId)).ExecuteDeleteAsync();
        await db.SavedStylists.Where(row => row.CustomerId == removeId).ExecuteUpdateAsync(update => update.SetProperty(row => row.CustomerId, keepId));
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
        (remove.IsDeleted, remove.Mobile, remove.Email, remove.PasswordHash, remove.ReferralCode, remove.PortalVerified)
            = (true, $"del{remove.Id}", null, null, null, false);
        db.Audit("Customers merged", $"{removeId} into {keepId}");
        await db.SaveChangesAsync();
        await tx.CommitAsync();
    }
}
