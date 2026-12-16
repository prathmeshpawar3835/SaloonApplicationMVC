using Microsoft.EntityFrameworkCore;
using SalonMitra.Domain.Entities;
using SalonMitra.Infrastructure.Data;

namespace SalonMitra.Infrastructure.Services;

public static class ReferralCodes
{
    private const string Letters = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";

    /// <summary>Gives the customer a short unique code if they have none. Saved with the caller's next SaveChanges.</summary>
    public static async Task EnsureReferralCodeAsync(this AppDbContext db, Customer customer)
    {
        if (customer.ReferralCode is not null) return;
        string code;
        do code = "R" + new string(Enumerable.Range(0, 6).Select(_ => Letters[System.Security.Cryptography.RandomNumberGenerator.GetInt32(Letters.Length)]).ToArray());
        while (await db.Customers.AnyAsync(c => c.ReferralCode == code));
        customer.ReferralCode = code;
    }

    /// <summary>Finds who a typed code or mobile number belongs to.</summary>
    public static async Task<int?> FindReferrerAsync(this AppDbContext db, string? codeOrMobile)
    {
        var text = (codeOrMobile ?? "").Trim();
        if (text.Length == 0) return null;
        return await db.Customers.Where(c => c.ReferralCode == text.ToUpper() || c.Mobile == text).Select(c => (int?)c.Id).FirstOrDefaultAsync();
    }
}

public static class Loyalty
{
    /// <summary>
    /// The one way a points balance changes: the balance never goes below zero and the history records what
    /// was actually applied. The row is saved with the caller's next SaveChanges.
    /// </summary>
    public static async Task<int> PointsAsync(this AppDbContext db, int customerId, int points, string reason, int? invoiceId = null)
    {
        if (points == 0) return 0;
        var customer = await db.Customers.IgnoreQueryFilters().AsNoTracking().Where(c => c.Id == customerId)
            .Select(c => new { c.TenantId, c.LoyaltyPoints }).SingleAsync();
        var applied = Math.Max(points, -customer.LoyaltyPoints);
        if (applied == 0) return 0;
        await db.Customers.IgnoreQueryFilters().Where(c => c.Id == customerId)
            .ExecuteUpdateAsync(u => u.SetProperty(c => c.LoyaltyPoints, c => c.LoyaltyPoints + applied < 0 ? 0 : c.LoyaltyPoints + applied));
        db.LoyaltyTransactions.Add(new LoyaltyTransaction { TenantId = customer.TenantId, CustomerId = customerId, Points = applied, Reason = reason, InvoiceId = invoiceId });
        return applied;
    }
}
