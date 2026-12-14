using Portfolio.Application.Administration;

namespace Portfolio.Api.Administration;

public sealed class AdminAuditRetentionWorker(
    AdminAuditRetention retention,
    IHostApplicationLifetime lifetime,
    TimeProvider timeProvider,
    ILogger<AdminAuditRetentionWorker> logger) : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromHours(1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var registration = lifetime.ApplicationStarted.Register(() => started.TrySetResult());
        await started.Task.WaitAsync(stoppingToken);
        using var timer = new PeriodicTimer(Interval, timeProvider);
        do
        {
            await RunCycleAsync(stoppingToken);
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    public async Task RunCycleAsync(CancellationToken cancellationToken)
    {
        try
        {
            var removed = await retention.RunAsync(cancellationToken);
            logger.LogInformation("Audit retention completed. Removed: {Removed}", removed);
            if (removed == AdminAuditRetention.BatchSize * AdminAuditRetention.MaximumBatches)
            {
                logger.LogWarning("Audit retention reached its batch limit. Backlog may remain.");
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception)
        {
            // Database exceptions may include private connection or query details.
            logger.LogWarning("Audit retention failed. It will retry on the next scheduled run.");
        }
    }
}
