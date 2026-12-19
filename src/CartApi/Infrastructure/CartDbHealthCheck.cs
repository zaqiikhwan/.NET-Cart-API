using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace CartApi.Infrastructure;

public sealed class CartDbHealthCheck(IDbContextFactory<CartDbContext> dbFactory) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        try
        {
            await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
            var canConnect = await db.Database.CanConnectAsync(cancellationToken);
            return canConnect
                ? HealthCheckResult.Healthy("SQLite database is reachable.")
                : HealthCheckResult.Unhealthy("Cannot connect to SQLite database.");
        }
        catch (Exception ex)
        {
            return HealthCheckResult.Unhealthy("SQLite health check failed.", ex);
        }
    }
}
