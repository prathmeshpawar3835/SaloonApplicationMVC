using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using SalonMitra.Domain.Entities;
using SalonMitra.Infrastructure.Data;

namespace SalonMitra.Infrastructure.Services;

public record QueueEntry(QueueToken Token, int Position, int WaitMinutes, string? ServiceName);
public record QueueBoard(string Branch, IReadOnlyList<(int Number, string Name, string? Staff)> Serving, IReadOnlyList<(int Number, bool Priority)> Waiting, int WaitingCount, int WaitMinutes);

/// <summary>
/// The digital walk-in queue: tokens numbered from 1 each day, priority people first, and a waiting-time estimate.
/// The estimate adds up the service times of the people ahead (20 minutes when none was chosen) and divides by the staff
/// present at the branch, so it is a guide and not a promise.
/// </summary>
public class QueueService(AppDbContext db, SalonClock clock)
{
    public const int DefaultMinutes = 20, MaxOpen = 200;
    private static readonly Regex Mobile = new(@"^[6-9]\d{9}$");

    public static string? CleanMobile(string? mobile)
    {
        if (string.IsNullOrWhiteSpace(mobile)) return null;
        var digits = new string(mobile.Where(char.IsDigit).ToArray());
        if (digits.Length == 12 && digits.StartsWith("91")) digits = digits[2..];
        if (!Mobile.IsMatch(digits)) throw new BusinessException("Enter a 10-digit Indian mobile number.");
        return digits;
    }

    private static readonly QueueStatus[] Open = [QueueStatus.Waiting, QueueStatus.Serving];

    public async Task<QueueToken> JoinAsync(int branchId, string name, string? mobile, int? serviceId, bool priority, bool selfJoined)
    {
        name = (name ?? "").Trim();
        if (name.Length is < 2 or > 80) throw new BusinessException("Enter the customer's name (2 to 80 characters).");
        var phone = CleanMobile(mobile);
        var branch = await db.Branches.AsNoTracking().SingleOrDefaultAsync(b => b.Id == branchId && b.IsActive) ?? throw new BusinessException("That branch is not available.");
        if (serviceId is int sid && !await db.Services.AnyAsync(s => s.Id == sid && s.IsActive)) throw new BusinessException("That service is not available.");
        var day = clock.Today;
        await using var tx = await db.Database.BeginTransactionAsync();
        await db.LockAsync($"queue:{branch.Id}:{day:yyyyMMdd}");
        if (await db.QueueTokens.CountAsync(q => q.BranchId == branch.Id && q.Day == day && Open.Contains(q.Status)) >= MaxOpen) throw new BusinessException("The queue is full for today.");
        if (phone is not null && await db.QueueTokens.AnyAsync(q => q.BranchId == branch.Id && q.Day == day && q.Mobile == phone && Open.Contains(q.Status)))
            throw new BusinessException("This mobile number is already in the queue.");
        var number = (await db.QueueTokens.Where(q => q.BranchId == branch.Id && q.Day == day).MaxAsync(q => (int?)q.Number) ?? 0) + 1;
        var customerId = phone is null ? (int?)null : await db.Customers.Where(c => c.Mobile == phone).Select(c => (int?)c.Id).FirstOrDefaultAsync();
        var token = new QueueToken { BranchId = branch.Id, Day = day, Number = number, Name = name, Mobile = phone, CustomerId = customerId, ServiceId = serviceId, Priority = priority, SelfJoined = selfJoined };
        db.QueueTokens.Add(token);
        db.Audit("Queue", $"Token {number} at {branch.Name}");
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return token;
    }

    /// <summary>Waiting people in the order they will be called: priority first, then by number.</summary>
    private IQueryable<QueueToken> WaitingLine(int branchId, DateOnly day) =>
        db.QueueTokens.Where(q => q.BranchId == branchId && q.Day == day && q.Status == QueueStatus.Waiting).OrderByDescending(q => q.Priority).ThenBy(q => q.Number);

    private async Task<int> StaffPresentAsync(int branchId)
    {
        var day = clock.Today;
        var present = await db.Attendances.CountAsync(a => a.BranchId == branchId && a.Date == day && a.CheckOutUtc == null);
        return Math.Max(1, present > 0 ? present : await db.Employees.CountAsync(e => e.BranchId == branchId && e.IsActive));
    }

    public async Task<List<QueueEntry>> LineAsync(int branchId)
    {
        var day = clock.Today;
        var waiting = await WaitingLine(branchId, day).AsNoTracking().ToListAsync();
        var minutes = await db.Services.AsNoTracking().ToDictionaryAsync(s => s.Id, s => (s.Name, s.DurationMinutes));
        var staff = await StaffPresentAsync(branchId);
        var serving = await db.QueueTokens.CountAsync(q => q.BranchId == branchId && q.Day == day && q.Status == QueueStatus.Serving);
        var ahead = 0; var list = new List<QueueEntry>();
        foreach (var (token, index) in waiting.Select((t, i) => (t, i)))
        {
            // People already being served occupy staff too, so they count as one slot of work each.
            var wait = (int)Math.Ceiling((ahead + serving * (double)DefaultMinutes) / staff);
            list.Add(new QueueEntry(token, index + 1, wait, token.ServiceId is int s && minutes.TryGetValue(s, out var m) ? m.Name : null));
            ahead += token.ServiceId is int sv && minutes.TryGetValue(sv, out var mm) && mm.DurationMinutes > 0 ? mm.DurationMinutes : DefaultMinutes;
        }
        return list;
    }

    public async Task<QueueEntry?> FindAsync(Guid publicId)
    {
        var token = await db.QueueTokens.AsNoTracking().SingleOrDefaultAsync(q => q.PublicId == publicId);
        if (token is null) return null;
        if (token.Status != QueueStatus.Waiting) return new QueueEntry(token, 0, 0, null);
        return (await LineAsync(token.BranchId)).FirstOrDefault(e => e.Token.Id == token.Id) ?? new QueueEntry(token, 0, 0, null);
    }

    /// <summary>Calls the next waiting person to a stylist. A stylist already serving someone must finish first.</summary>
    public async Task<QueueToken?> CallNextAsync(int branchId, int? employeeId)
    {
        var day = clock.Today;
        await using var tx = await db.Database.BeginTransactionAsync();
        await db.LockAsync($"queue:{branchId}:{day:yyyyMMdd}");
        if (employeeId is int e)
        {
            if (!await db.Employees.AnyAsync(x => x.Id == e && x.BranchId == branchId && x.IsActive)) throw new BusinessException("Choose a stylist of this branch.");
            if (await db.QueueTokens.AnyAsync(q => q.BranchId == branchId && q.Day == day && q.Status == QueueStatus.Serving && q.EmployeeId == e))
                throw new BusinessException("That stylist is already serving someone. Finish that customer first.");
        }
        var next = await WaitingLine(branchId, day).FirstOrDefaultAsync();
        if (next is null) { await tx.CommitAsync(); return null; }
        (next.Status, next.EmployeeId, next.CalledUtc) = (QueueStatus.Serving, employeeId, clock.UtcNow);
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return next;
    }

    public async Task SetStatusAsync(int id, QueueStatus status)
    {
        var token = await db.QueueTokens.SingleOrDefaultAsync(q => q.Id == id) ?? throw new BusinessException("Token not found.");
        Move(token, status);
        db.Audit("Queue", $"Token {token.Number} {status}");
        await db.SaveChangesAsync();
    }

    private void Move(QueueToken token, QueueStatus status)
    {
        var allowed = token.Status switch
        {
            QueueStatus.Waiting => new[] { QueueStatus.Serving, QueueStatus.Cancelled, QueueStatus.NoShow },
            QueueStatus.Serving => [QueueStatus.Done, QueueStatus.Waiting, QueueStatus.Cancelled],
            _ => []
        };
        if (!allowed.Contains(status)) throw new BusinessException($"A {token.Status.ToString().ToLowerInvariant()} token cannot be set to {status.ToString().ToLowerInvariant()}.");
        if (status == QueueStatus.Waiting) (token.EmployeeId, token.CalledUtc) = (null, null);
        if (status is QueueStatus.Done or QueueStatus.Cancelled or QueueStatus.NoShow) token.FinishedUtc = clock.UtcNow;
        token.Status = status;
    }

    public async Task SetPriorityAsync(int id, bool priority)
    {
        var token = await db.QueueTokens.SingleOrDefaultAsync(q => q.Id == id) ?? throw new BusinessException("Token not found.");
        if (token.Status != QueueStatus.Waiting) throw new BusinessException("Only waiting tokens can change priority.");
        token.Priority = priority;
        await db.SaveChangesAsync();
    }

    /// <summary>The customer leaving the queue from their own ticket.</summary>
    public async Task CancelByCustomerAsync(Guid publicId)
    {
        var token = await db.QueueTokens.SingleOrDefaultAsync(q => q.PublicId == publicId) ?? throw new BusinessException("Ticket not found.");
        if (token.Status != QueueStatus.Waiting) throw new BusinessException("Only a waiting ticket can be cancelled.");
        Move(token, QueueStatus.Cancelled);
        await db.SaveChangesAsync();
    }

    /// <summary>What the waiting-room screen shows. Names are cut to a first name; no phone numbers.</summary>
    public async Task<QueueBoard> BoardAsync(int branchId)
    {
        var day = clock.Today;
        var branch = await db.Branches.AsNoTracking().SingleAsync(b => b.Id == branchId);
        var serving = await db.QueueTokens.AsNoTracking().Where(q => q.BranchId == branchId && q.Day == day && q.Status == QueueStatus.Serving).OrderBy(q => q.CalledUtc).ToListAsync();
        var staff = await db.Employees.AsNoTracking().Where(e => e.BranchId == branchId).ToDictionaryAsync(e => e.Id, e => e.FullName);
        var line = await LineAsync(branchId);
        return new QueueBoard(branch.Name,
            serving.Select(s => (s.Number, s.Name.Split(' ')[0], s.EmployeeId is int e && staff.TryGetValue(e, out var n) ? n : null)).ToList(),
            line.Take(10).Select(l => (l.Token.Number, l.Token.Priority)).ToList(), line.Count, line.Count == 0 ? 0 : line[^1].WaitMinutes);
    }
}
