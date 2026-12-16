using Microsoft.Extensions.Diagnostics.HealthChecks;
using SalonMitra.Infrastructure.Data;

namespace SalonMitra.Web.Infrastructure;

public class DatabaseHealthCheck(AppDbContext db) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken ct = default) =>
        await db.Database.CanConnectAsync(ct) ? HealthCheckResult.Healthy() : HealthCheckResult.Unhealthy("Database unreachable.");
}
