using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Api.Health;

/// <summary>
/// Tracks whether this instance has begun shutting down. While draining, the
/// instance keeps serving requests but reports itself as not ready, so the
/// load balancer stops sending it new traffic before it stops listening.
/// </summary>
public sealed class ShutdownDrain
{
    /// <summary>
    /// Longer than Traefik's 6-second health-check interval, so the load
    /// balancer observes the failed readiness check before shutdown continues.
    /// </summary>
    public static readonly TimeSpan Delay = TimeSpan.FromSeconds(10);

    private volatile bool _draining;

    public bool IsDraining => _draining;

    public void Begin() => _draining = true;
}

/// <summary>
/// Readiness: fails as soon as the instance begins draining.
/// </summary>
public sealed class DrainingCheck(ShutdownDrain drain) : IHealthCheck
{
    public Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        return Task.FromResult(drain.IsDraining
            ? new HealthCheckResult(context.Registration.FailureStatus, "Instance is shutting down")
            : HealthCheckResult.Healthy("Accepting traffic"));
    }
}