using Microsoft.EntityFrameworkCore;
using SalonMitra.Infrastructure.Data;

namespace SalonMitra.Infrastructure.Services;

/// <summary>A rule the user broke; the message is safe to show them.</summary>
public class BusinessException(string message) : Exception(message);

public class SalonClock(TimeProvider time)
{
    private static TimeZoneInfo Zone => Prefs.Zone;
    public DateTime UtcNow => time.GetUtcNow().UtcDateTime;
    public DateTime Now => ToLocal(UtcNow);
    public DateOnly Today => DateOnly.FromDateTime(Now);
    public DateTime ToLocal(DateTime utc) => TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), Zone);
    public DateTime ToUtc(DateTime local) => TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(local, DateTimeKind.Unspecified), Zone);
}

public static class DbLocks
{
    /// <summary>Serialises writers on one key until the surrounding transaction ends.</summary>
    public static async Task LockAsync(this AppDbContext db, string resource, CancellationToken ct = default)
    {
        if (db.Database.CurrentTransaction is null) throw new InvalidOperationException("A lock needs a transaction.");
        await db.Database.ExecuteSqlInterpolatedAsync($@"
DECLARE @r int;
EXEC @r = sp_getapplock @Resource = {resource}, @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = 10000;
IF @r < 0 THROW 50001, 'The record is busy. Please try again.', 1;", ct);
    }
}
