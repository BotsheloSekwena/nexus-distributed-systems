using Api.Data;
using Api.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Api.Health;

/// <summary>
/// Readiness: the API can publish telemetry only if RabbitMQ is reachable.
/// </summary>
public sealed class RabbitMqReadinessCheck(ITelemetryPublisher publisher) : IHealthCheck
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(2);

    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(Timeout);

        return await publisher.CanReachBrokerAsync(timeout.Token)
            ? HealthCheckResult.Healthy("Broker reachable")
            : new HealthCheckResult(context.Registration.FailureStatus, "Broker unreachable");
    }
}

/// <summary>
/// Reports database connectivity. Registered as Degraded on failure, because the
/// API accepts telemetry without the database; the Telemetry Worker persists it.
/// </summary>
public sealed class DatabaseReadinessCheck(NexusDbContext db) : IHealthCheck
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(2);

    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(Timeout);

        try
        {
            return await db.Database.CanConnectAsync(timeout.Token)
                ? HealthCheckResult.Healthy("Database reachable")
                : new HealthCheckResult(context.Registration.FailureStatus, "Database unreachable");
        }
        catch (Exception exception)
        {
            return new HealthCheckResult(
                context.Registration.FailureStatus,
                "Database check failed",
                exception);
        }
    }
}