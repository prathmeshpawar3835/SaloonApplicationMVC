using Hangfire;
using Hangfire.Dashboard;
using SalonMitra.Infrastructure.Identity;
using SalonMitra.Infrastructure.Services;

namespace SalonMitra.Web.Infrastructure;

/// <summary>Background work run by Hangfire. Its storage locks keep two instances from running one job at once.</summary>
public class ScheduledJobs(MessageQueue queue, BackupService backups, CommerceService commerce, ReviewService reviews, RebookService rebook, ShopService shop,
    AiWhatsAppAssistant whatsapp)
{
    [DisableConcurrentExecution(10), AutomaticRetry(Attempts = 0)]
    public Task SendMessages() => queue.SendDueAsync();

    [DisableConcurrentExecution(10), AutomaticRetry(Attempts = 2)]
    public Task Reminders() => Reminders(CancellationToken.None);

    [DisableConcurrentExecution(10), AutomaticRetry(Attempts = 2)]
    public async Task Reminders(CancellationToken ct)
    {
        await queue.QueueRemindersAsync(ct);
        await queue.QueueSubscriptionRemindersAsync(ct);
        await queue.RunCustomerDayAsync(ct);
        await queue.NotifyMembershipsEndingAsync(ct);
        ct.ThrowIfCancellationRequested();
        await commerce.RaiseAutoRenewalsAsync();
        await reviews.QueueAutoAsync(ct);
        await rebook.QueueAutoAsync(ct);
    }

    [DisableConcurrentExecution(10), AutomaticRetry(Attempts = 0)]
    public Task Backup() => backups.RunIfDueAsync();

    [DisableConcurrentExecution(10), AutomaticRetry(Attempts = 2)]
    public Task ExpireShopReservations(CancellationToken ct) => shop.ExpireReservationsAsync(ct);

    [DisableConcurrentExecution(10), AutomaticRetry(Attempts = 0)]
    public Task ProcessAiWhatsApp(CancellationToken ct) => whatsapp.ProcessAsync(ct);

    public static void Register(IRecurringJobManager jobs)
    {
        jobs.AddOrUpdate<ScheduledJobs>("send-messages", j => j.SendMessages(), Cron.Minutely());
        jobs.AddOrUpdate<ScheduledJobs>("reminders", j => j.Reminders(CancellationToken.None), Cron.Hourly());
        jobs.AddOrUpdate<ScheduledJobs>("backup", j => j.Backup(), Cron.Hourly(5));
        jobs.AddOrUpdate<ScheduledJobs>("expire-shop-reservations", j => j.ExpireShopReservations(CancellationToken.None), Cron.Minutely());
        jobs.AddOrUpdate<ScheduledJobs>("ai-whatsapp-booking", j => j.ProcessAiWhatsApp(CancellationToken.None), Cron.Minutely());
    }
}

public class SuperAdminDashboard : IDashboardAuthorizationFilter
{
    public bool Authorize(DashboardContext context) => context.GetHttpContext().User.IsInRole(Roles.SuperAdmin);
}
