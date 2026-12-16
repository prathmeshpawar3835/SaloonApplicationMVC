using Hangfire;
using Hangfire.Dashboard;
using SalonMitra.Infrastructure.Identity;
using SalonMitra.Infrastructure.Services;

namespace SalonMitra.Web.Infrastructure;

public sealed class JobOptions
{
    public bool Enabled { get; init; } = true;
    public bool? WorkerEnabled { get; init; }
    public int WorkerCount { get; init; } = 2;
}

/// <summary>Background work run by Hangfire. Its storage locks keep two instances from running one job at once.</summary>
public class ScheduledJobs(MessageQueue queue, BackupService backups, CommerceService commerce, ReviewService reviews, RebookService rebook)
{
    [DisableConcurrentExecution(10), AutomaticRetry(Attempts = 0)]
    public Task SendMessages() => queue.SendDueAsync();

    [DisableConcurrentExecution(10), AutomaticRetry(Attempts = 2)]
    public async Task Reminders()
    {
        await queue.QueueRemindersAsync();
        await queue.QueueSubscriptionRemindersAsync();
        await queue.RunCustomerDayAsync();
        await queue.NotifyMembershipsEndingAsync();
        await commerce.RaiseAutoRenewalsAsync();
        await reviews.QueueAutoAsync();
        await rebook.QueueAutoAsync();
    }

    [DisableConcurrentExecution(10), AutomaticRetry(Attempts = 0)]
    public Task Backup() => backups.RunIfDueAsync();

    public static void Register(IRecurringJobManager jobs)
    {
        jobs.AddOrUpdate<ScheduledJobs>("send-messages", j => j.SendMessages(), Cron.Minutely());
        jobs.AddOrUpdate<ScheduledJobs>("reminders", j => j.Reminders(), Cron.Hourly());
        jobs.AddOrUpdate<ScheduledJobs>("backup", j => j.Backup(), Cron.Hourly(5));
    }
}

public class SuperAdminDashboard : IDashboardAuthorizationFilter
{
    public bool Authorize(DashboardContext context) => context.GetHttpContext().User.IsInRole(Roles.SuperAdmin);
}
