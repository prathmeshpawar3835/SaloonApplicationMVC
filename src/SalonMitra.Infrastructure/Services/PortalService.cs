using System.Security.Cryptography;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SalonMitra.Domain.Entities;
using SalonMitra.Domain.Enums;
using SalonMitra.Infrastructure.Data;
using SalonMitra.Infrastructure.Integrations;

namespace SalonMitra.Infrastructure.Services;

/// <summary>
/// Online accounts for a salon's customers, kept apart from staff sign-in. An account is "verified" only when the
/// person proved they hold the mobile number (a code) or the salon set the password; until then it sees nothing
/// that the salon recorded about that number.
/// </summary>
public partial class PortalService(AppDbContext db, SalonClock clock, IMessageSender sender, SubscriptionService subscriptions)
{
    private static readonly PasswordHasher<Customer> Hasher = new();
    private const int MinPassword = 8;

    [GeneratedRegex(@"^\+?[0-9]{10,14}$")]
    private static partial Regex MobilePattern();

    private static string Clean(string? mobile)
    {
        var value = (mobile ?? "").Replace(" ", "");
        return MobilePattern().IsMatch(value) ? value : throw new BusinessException("Enter a mobile number of 10 to 14 digits.");
    }

    private Task<Customer?> FindAsync(string mobile)
    {
        var last = mobile[^10..];
        return db.Customers.Where(c => c.Mobile.EndsWith(last)).OrderBy(c => c.Id).FirstOrDefaultAsync();
    }

    /// <summary>The channel a code can be sent on, or null when no provider is set up.</summary>
    public MessageChannel? CodeChannel => sender.IsConfigured(MessageChannel.Sms) ? MessageChannel.Sms
        : sender.IsConfigured(MessageChannel.WhatsApp) ? MessageChannel.WhatsApp : null;

    public async Task<Customer> RegisterAsync(string name, string mobile, string password, string? referralCode = null)
    {
        mobile = Clean(mobile);
        if (string.IsNullOrWhiteSpace(name) || name.Trim().Length > 100) throw new BusinessException("Enter your name.");
        CheckPassword(password);
        var tenantId = db.CurrentTenantId ?? throw new UnauthorizedAccessException();
        await using var tx = await db.Database.BeginTransactionAsync();
        await db.LockAsync($"portal-registration:{tenantId}");
        if (await FindAsync(mobile) is not null)
            throw new BusinessException("Unable to register. Try signing in with a code or contact the salon.");
        await subscriptions.EnsureWithinLimitAsync(db.CurrentTenantId!.Value, s => s.MaxCustomers, await db.Customers.CountAsync(), "customers");
        var customer = new Customer { FullName = name.Trim(), Mobile = mobile, ReferredById = await db.FindReferrerAsync(referralCode) };
        await db.EnsureReferralCodeAsync(customer);
        customer.PasswordHash = Hasher.HashPassword(customer, password);
        customer.PortalSecurityStamp = Guid.NewGuid();
        db.Customers.Add(customer);
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return customer;
    }

    public async Task<Customer?> SignInAsync(string mobile, string password)
    {
        mobile = Clean(mobile);
        var customer = await FindAsync(mobile);
        if (customer?.PasswordHash is null || customer.LockedUntilUtc > clock.UtcNow) return null;
        if (Hasher.VerifyHashedPassword(customer, customer.PasswordHash, password ?? "") == PasswordVerificationResult.Failed)
        {
            if (++customer.FailedLogins >= 5) (customer.LockedUntilUtc, customer.FailedLogins) = (clock.UtcNow.AddMinutes(15), 0);
            await db.SaveChangesAsync();
            return null;
        }
        (customer.FailedLogins, customer.LockedUntilUtc) = (0, null);
        customer.PortalSecurityStamp ??= Guid.NewGuid();
        await db.SaveChangesAsync();
        return customer;
    }

    /// <summary>Sends a one-time code. Says nothing about whether the number is known.</summary>
    public async Task SendCodeAsync(string mobile)
    {
        mobile = Clean(mobile);
        var channel = CodeChannel ?? throw new BusinessException("Codes cannot be sent yet. Ask the salon to set your online password.");
        var customer = await FindAsync(mobile);
        // One code a minute: a code lives ten minutes, so a newer expiry than nine means one just went.
        if (customer is null || customer.OtpExpiresUtc > clock.UtcNow.AddMinutes(9)) return;
        var code = RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("000000");
        (customer.OtpHash, customer.OtpExpiresUtc, customer.OtpAttempts) =
            (Hasher.HashPassword(customer, Challenge(customer, code)), clock.UtcNow.AddMinutes(10), 0);
        try { await db.SaveChangesAsync(); }
        catch (DbUpdateConcurrencyException) { db.ChangeTracker.Clear(); return; }
        // Sent directly so the code is never stored in the message history.
        await sender.SendAsync(channel, customer.Mobile, null, $"Your verification code is {code}. It works for 10 minutes.");
    }

    /// <summary>Signs in with the code alone, no password needed.</summary>
    public async Task<Customer> SignInWithCodeAsync(string mobile, string code)
    {
        var customer = await CheckCodeAsync(Clean(mobile), code);
        // Verification must not promote another browser's unverified session.
        if (!customer.PortalVerified || customer.PortalSecurityStamp is null) customer.PortalSecurityStamp = Guid.NewGuid();
        customer.PortalVerified = true;
        (customer.OtpHash, customer.OtpExpiresUtc, customer.OtpAttempts, customer.FailedLogins, customer.LockedUntilUtc) = (null, null, 0, 0, null);
        await db.EnsureReferralCodeAsync(customer);
        await SaveCodeResultAsync();
        return customer;
    }

    public async Task<Customer> SetPasswordWithCodeAsync(string mobile, string code, string password)
    {
        mobile = Clean(mobile);
        CheckPassword(password);
        var customer = await CheckCodeAsync(mobile, code);
        SetPassword(customer, password);
        await SaveCodeResultAsync();
        return customer;
    }

    private async Task<Customer> CheckCodeAsync(string mobile, string code)
    {
        var customer = await FindAsync(mobile);
        var bad = new BusinessException("That code is not correct or has expired.");
        if (customer?.OtpHash is null || customer.OtpExpiresUtc is null || customer.OtpExpiresUtc <= clock.UtcNow || customer.OtpAttempts >= 5) throw bad;
        code = (code ?? "").Trim();
        if (code.Length != 6 || !code.All(char.IsAsciiDigit) ||
            Hasher.VerifyHashedPassword(customer, customer.OtpHash, Challenge(customer, code)) == PasswordVerificationResult.Failed)
        {
            customer.OtpAttempts++;
            await SaveCodeResultAsync();
            throw bad;
        }
        return customer;
    }

    /// <summary>Used by the salon, which knows the person, to give or reset online access.</summary>
    public async Task SetBySalonAsync(int customerId, string password)
    {
        CheckPassword(password);
        var customer = await db.Customers.SingleOrDefaultAsync(c => c.Id == customerId) ?? throw new BusinessException("Customer not found.");
        SetPassword(customer, password);
        db.Audit("Customer online access set", customer.FullName);
        await db.SaveChangesAsync();
    }

    private static void SetPassword(Customer customer, string password)
    {
        customer.PasswordHash = Hasher.HashPassword(customer, password);
        customer.PortalSecurityStamp = Guid.NewGuid();
        customer.PortalVerified = true;
        (customer.OtpHash, customer.OtpExpiresUtc, customer.OtpAttempts, customer.FailedLogins, customer.LockedUntilUtc) = (null, null, 0, 0, null);
    }

    private static void CheckPassword(string? password)
    {
        if (password is null || password.Length < MinPassword || password.Length > 100) throw new BusinessException($"Use a password of at least {MinPassword} characters.");
    }

    private static string Challenge(Customer c, string code) => $"otp:{c.TenantId}:{c.Id}:{c.Mobile}:{code}";

    private async Task SaveCodeResultAsync()
    {
        // SQL Server rowversion allows only one concurrent use of a code.
        try { await db.SaveChangesAsync(); }
        catch (DbUpdateConcurrencyException)
        {
            db.ChangeTracker.Clear();
            throw new BusinessException("That code is not correct or has expired.");
        }
    }

    public async Task RevokeSessionsAsync(int customerId)
    {
        var customer = await db.Customers.SingleOrDefaultAsync(c => c.Id == customerId)
            ?? throw new BusinessException("Customer not found.");
        customer.PortalSecurityStamp = Guid.NewGuid();
        (customer.OtpHash, customer.OtpExpiresUtc, customer.OtpAttempts) = (null, null, 0);
        db.Audit("Customer sessions revoked", $"Customer {customerId}");
        await db.SaveChangesAsync();
    }
}
