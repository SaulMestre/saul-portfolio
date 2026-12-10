using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Portfolio.Api.Administration;
using Portfolio.Application.Administration;
using Xunit;

namespace Portfolio.Tests;

public sealed class AdminAuditRetentionTests
{
    [Fact]
    public async Task StopsAfterPartialBatch()
    {
        var store = new TestStore(500, 500, 12);
        var retention = new AdminAuditRetention(store);

        Assert.Equal(1012, await retention.RunAsync(CancellationToken.None));
        Assert.Equal(3, store.Calls);
    }

    [Fact]
    public async Task LimitsEachRunAndCanResume()
    {
        var store = new TestStore(Enumerable.Repeat(500, 11).Append(0).ToArray());
        var retention = new AdminAuditRetention(store);

        Assert.Equal(5000, await retention.RunAsync(CancellationToken.None));
        Assert.Equal(10, store.Calls);
        Assert.Equal(500, await retention.RunAsync(CancellationToken.None));
        Assert.Equal(12, store.Calls);
    }

    [Fact]
    public async Task DoesNotSuppressErrorsOrCancellation()
    {
        var store = new TestStore();
        var retention = new AdminAuditRetention(store);
        await Assert.ThrowsAsync<InvalidOperationException>(() => retention.RunAsync(CancellationToken.None));
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => retention.RunAsync(cancellation.Token));
    }

    [Fact]
    public async Task WorkerRetriesAfterAnOutageAndPropagatesShutdown()
    {
        var store = new TestStore(-1, 500, 0);
        using var lifetime = new TestLifetime();
        using var worker = new AdminAuditRetentionWorker(
            new AdminAuditRetention(store), lifetime, TimeProvider.System,
            NullLogger<AdminAuditRetentionWorker>.Instance);

        await worker.RunCycleAsync(CancellationToken.None);
        Assert.Equal(1, store.Calls);
        await worker.RunCycleAsync(CancellationToken.None);
        Assert.Equal(3, store.Calls);
        using var cancelled = new CancellationTokenSource();
        cancelled.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => worker.RunCycleAsync(cancelled.Token));
    }

    private sealed class TestLifetime : IHostApplicationLifetime, IDisposable
    {
        private readonly CancellationTokenSource started = new();
        private readonly CancellationTokenSource stopping = new();
        private readonly CancellationTokenSource stopped = new();
        public CancellationToken ApplicationStarted => started.Token;
        public CancellationToken ApplicationStopping => stopping.Token;
        public CancellationToken ApplicationStopped => stopped.Token;
        public void StopApplication() => stopping.Cancel();

        public void Dispose()
        {
            started.Dispose();
            stopping.Dispose();
            stopped.Dispose();
        }
    }

    private sealed class TestStore(params int[] counts) : IAdminAuditRetentionStore
    {
        public int Calls { get; private set; }

        public Task<int> PruneBatchAsync(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (Calls == counts.Length)
            {
                throw new InvalidOperationException("Synthetic outage.");
            }

            var count = counts[Calls++];
            if (count < 0)
            {
                throw new InvalidOperationException("Synthetic outage.");
            }

            return Task.FromResult(count);
        }
    }
}
