using System.Security.Cryptography;
using System.Text;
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

    public static string? SessionStamp(Customer customer) =>
        customer.PortalSessionStamp?.ToString("N") ?? (customer.PasswordHash is { Length: >= 16 } hash ? hash[^16..] : null);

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
        if (await FindAsync(mobile) is not null)
            throw new BusinessException("This number is already known to the salon. Use 'Get a code', or ask the salon to set your online password.");
        await subscriptions.EnsureWithinLimitAsync(db.CurrentTenantId!.Value, s => s.MaxCustomers, await db.Customers.CountAsync(), "customers");
        var customer = new Customer { FullName = name.Trim(), Mobile = mobile, ReferredById = await db.FindReferrerAsync(referralCode) };
        await db.EnsureReferralCodeAsync(customer);
        customer.PasswordHash = Hasher.HashPassword(customer, password);
        db.Customers.Add(customer);
        await db.SaveChangesAsync();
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
        (customer.OtpHash, customer.OtpExpiresUtc, customer.OtpAttempts) = (Hasher.HashPassword(customer, code), clock.UtcNow.AddMinutes(10), 0);
        await db.SaveChangesAsync();
        // Sent directly so the code is never stored in the message history.
        await sender.SendAsync(channel, customer.Mobile, null, $"Your verification code is {code}. It works for 10 minutes.");
    }

    /// <summary>Signs in with the code alone, no password needed.</summary>
    public async Task<Customer> SignInWithCodeAsync(string mobile, string code)
    {
        var customer = await CheckCodeAsync(Clean(mobile), code);
        customer.PortalVerified = true;
        customer.PortalSessionStamp ??= Guid.NewGuid();
        (customer.OtpHash, customer.OtpExpiresUtc, customer.OtpAttempts, customer.FailedLogins, customer.LockedUntilUtc) = (null, null, 0, 0, null);
        await db.EnsureReferralCodeAsync(customer);
        await db.SaveChangesAsync();
        return customer;
    }

    public async Task<Customer> SetPasswordWithCodeAsync(string mobile, string code, string password)
    {
        mobile = Clean(mobile);
        CheckPassword(password);
        var customer = await CheckCodeAsync(mobile, code);
        SetPassword(customer, password);
        await db.SaveChangesAsync();
        return customer;
    }

    private async Task<Customer> CheckCodeAsync(string mobile, string code)
    {
        var customer = await FindAsync(mobile);
        var bad = new BusinessException("That code is not correct or has expired.");
        if (customer?.OtpHash is not { } hash || customer.OtpExpiresUtc is not DateTime expires || expires <= clock.UtcNow || customer.OtpAttempts >= 5)
            throw bad;
        var supplied = (code ?? "").Trim();
        var valid = supplied.Length == 6 && supplied.All(char.IsAsciiDigit) && (hash.Length == 64
            ? CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(hash), Encoding.ASCII.GetBytes(Hash(supplied)))
            : Hasher.VerifyHashedPassword(customer, hash, supplied) != PasswordVerificationResult.Failed);
        if (!valid)
        {
            customer.OtpAttempts++;
            await db.SaveChangesAsync();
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
        customer.PortalSessionStamp = Guid.NewGuid();
        customer.PortalVerified = true;
        (customer.OtpHash, customer.OtpExpiresUtc, customer.OtpAttempts, customer.FailedLogins, customer.LockedUntilUtc) = (null, null, 0, 0, null);
    }

    private static void CheckPassword(string? password)
    {
        if (password is null || password.Length < MinPassword || password.Length > 100) throw new BusinessException($"Use a password of at least {MinPassword} characters.");
    }

    private static string Hash(string value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
}
