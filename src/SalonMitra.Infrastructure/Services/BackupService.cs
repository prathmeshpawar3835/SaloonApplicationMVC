using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using SalonMitra.Domain.Entities;
using SalonMitra.Infrastructure.Data;

namespace SalonMitra.Infrastructure.Services;

/// <summary>
/// Full SQL Server backups, checked with RESTORE VERIFYONLY. The file is written by the SQL Server service, so the
/// folder is a folder on the database server that its account can write to.
/// </summary>
public class BackupService(AppDbContext db, IConfiguration config, SalonClock clock)
{
    public async Task<BackupRun> RunAsync(string trigger)
    {
        var run = new BackupRun { StartedUtc = clock.UtcNow, Trigger = trigger };
        db.BackupRuns.Add(run);
        try
        {
            var folder = config["Backup:Path"] is { Length: > 0 } set ? set
                : (await db.Database.SqlQueryRaw<string>("SELECT CAST(SERVERPROPERTY('InstanceDefaultBackupPath') AS nvarchar(400)) AS [Value]").ToListAsync()).Single();
            var database = db.Database.GetDbConnection().Database;
            run.Path = Path.Combine(folder, $"{database}-{run.StartedUtc:yyyyMMdd-HHmmss}.bak");
            db.Database.SetCommandTimeout(TimeSpan.FromMinutes(30));
            var path = new SqlParameter("@path", run.Path);
            var name = new SqlParameter("@name", database);
            // BACKUP takes the database and file as variables, so neither is pasted into the statement.
            await db.Database.ExecuteSqlRawAsync("BACKUP DATABASE @name TO DISK = @path WITH INIT, CHECKSUM", name, path);
            await db.Database.ExecuteSqlRawAsync("RESTORE VERIFYONLY FROM DISK = @path WITH CHECKSUM", new SqlParameter("@path", run.Path));
            run.Succeeded = true;
            try { run.SizeBytes = new FileInfo(run.Path).Length; }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        }
        catch (Exception ex) when (ex is SqlException or InvalidOperationException or ArgumentException)
        {
            run.Error = ex.Message.Length > 500 ? ex.Message[..500] : ex.Message;
        }
        if (!run.Succeeded) db.ToPlatform("Backup", "Database backup failed: " + run.Error, "/SuperAdmin/System");
        db.Audit(run.Succeeded ? "Backup completed" : "Backup failed", run.Succeeded ? run.Path : run.Error);
        await db.SaveChangesAsync();
        return run;
    }

    /// <summary>Called every hour; takes the day's backup once the configured hour has come.</summary>
    public async Task RunIfDueAsync()
    {
        if (!int.TryParse(config["Backup:Hour"], out var hour) || clock.Now.Hour < hour) return;
        var midnight = clock.ToUtc(clock.Today.ToDateTime(TimeOnly.MinValue));
        if (await db.BackupRuns.AnyAsync(r => r.Trigger == "Scheduled" && r.StartedUtc >= midnight)) return;
        await RunAsync("Scheduled");
    }
}
