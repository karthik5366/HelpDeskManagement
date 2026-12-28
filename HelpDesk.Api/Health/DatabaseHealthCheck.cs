using HelpDesk.Api.Data;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace HelpDesk.Api.Health;

public sealed class DatabaseHealthCheck : IHealthCheck
{
    private readonly HelpDeskContext _context;

    public DatabaseHealthCheck(HelpDeskContext context)
    {
        _context = context;
    }

    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var canConnect = await _context.Database.CanConnectAsync(cancellationToken);
            return canConnect
                ? HealthCheckResult.Healthy("Database connection is available.")
                : HealthCheckResult.Unhealthy("Database connection could not be established.");
        }
        catch (Exception ex)
        {
            return HealthCheckResult.Unhealthy("Database health check failed.", ex);
        }
    }
}
