using RabbitMQ.Client;
using RabbitMQ.Client.Exceptions;

namespace TelemetryWorker.Services;

/// <summary>
/// Opens a RabbitMQ connection, retrying with exponential back-off and jitter
/// while the broker is unreachable (for example during start-up after a host
/// restart, when start-up ordering is not enforced). Other failures, such as
/// invalid credentials, are not retried.
/// </summary>
public static class RabbitMqConnector
{
    private static readonly TimeSpan InitialDelay = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan MaxDelay = TimeSpan.FromSeconds(30);

    public static async Task<IConnection> ConnectWithRetryAsync(
        IConnectionFactory factory,
        ILogger logger,
        string purpose,
        CancellationToken cancellationToken)
    {
        var delay = InitialDelay;

        for (var attempt = 1; ; attempt++)
        {
            try
            {
                var connection = await factory.CreateConnectionAsync(cancellationToken);

                if (attempt > 1)
                {
                    logger.LogInformation(
                        "Connected to RabbitMQ for {Purpose} after {Attempts} attempts.",
                        purpose,
                        attempt);
                }

                return connection;
            }
            catch (BrokerUnreachableException exception)
                when (!cancellationToken.IsCancellationRequested)
            {
                // ±20% jitter so multiple clients do not retry in lockstep.
                var wait = delay * (0.8 + Random.Shared.NextDouble() * 0.4);

                logger.LogWarning(
                    "RabbitMQ unreachable for {Purpose} (attempt {Attempt}); retrying in {DelaySeconds:N1} s. {Reason}",
                    purpose,
                    attempt,
                    wait.TotalSeconds,
                    exception.InnerException?.Message ?? exception.Message);

                await Task.Delay(wait, cancellationToken);

                delay = TimeSpan.FromTicks(Math.Min(delay.Ticks * 2, MaxDelay.Ticks));
            }
        }
    }
}