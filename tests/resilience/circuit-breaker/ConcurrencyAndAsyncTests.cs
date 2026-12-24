using CircuitBreakerDemo;
using Xunit;

namespace CircuitBreakerDemo.Tests;

public sealed class ConcurrencyAndAsyncTests
{
    private static TaskCompletionSource<bool> Signal() =>
        new(TaskCreationOptions.RunContinuationsAsynchronously);

    private static CircuitBreaker Create(ManualTimeProvider clock) =>
        new(1, TimeSpan.FromSeconds(10), clock);

    private static void Open(CircuitBreaker breaker) =>
        Assert.Throws<TimeoutException>(() =>
            breaker.Execute<int>(() => throw new TimeoutException()));

    [Fact]
    public async Task AsyncSuccessReturnsValue()
    {
        var breaker = Create(new ManualTimeProvider());
        Assert.Equal(42, await breaker.ExecuteAsync(_ => Task.FromResult(42)));
        Assert.Equal(1L, breaker.GetStatistics().SuccessfulOperations);
    }

    [Fact]
    public async Task AsyncFailureOpensCircuit()
    {
        var breaker = Create(new ManualTimeProvider());
        await Assert.ThrowsAsync<TimeoutException>(() =>
            breaker.ExecuteAsync<int>(_ => Task.FromException<int>(new TimeoutException())));
        Assert.Equal(CircuitState.Open, breaker.State);
    }

    [Fact]
    public async Task PreCanceledRequestIsNotAdmitted()
    {
        var breaker = Create(new ManualTimeProvider());
        using var source = new CancellationTokenSource();
        source.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            breaker.ExecuteAsync(_ => Task.FromResult(1), source.Token));

        Assert.Equal(0L, breaker.GetStatistics().TotalRequests);
    }

    [Fact]
    public async Task CallerCancellationIsNeutralEvenWithBroadClassifier()
    {
        var breaker = new CircuitBreaker(new CircuitBreakerOptions
        {
            FailureThreshold = 1,
            ShouldHandleException = _ => true
        });
        using var source = new CancellationTokenSource();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            breaker.ExecuteAsync<int>(token =>
            {
                source.Cancel();
                return Task.FromCanceled<int>(token);
            }, source.Token));

        Assert.Equal(CircuitState.Closed, breaker.State);
        Assert.Equal(1L, breaker.GetStatistics().IgnoredOperations);
    }

    [Fact]
    public async Task OnlyOneHalfOpenProbeIsAdmitted()
    {
        var clock = new ManualTimeProvider();
        var breaker = Create(clock);
        Open(breaker);
        clock.Advance(TimeSpan.FromSeconds(10));
        var entered = Signal();
        var release = Signal();

        var probe = breaker.ExecuteAsync(async _ =>
        {
            entered.SetResult(true);
            await release.Task;
            return 1;
        });

        await entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
        try
        {
            await Task.WhenAll(Enumerable.Range(0, 50).Select(async index =>
            {
                var error = await Assert.ThrowsAsync<CircuitOpenException>(() =>
                    breaker.ExecuteAsync(_ => Task.FromResult(2)));
                Assert.Equal(CircuitState.HalfOpen, error.RejectedState);
            }));
            Assert.Equal(1L, breaker.GetStatistics().InFlight);
        }
        finally
        {
            release.TrySetResult(true);
            await probe;
        }

        Assert.Equal(CircuitState.Closed, breaker.State);
        Assert.Equal(50L, breaker.GetStatistics().RejectedHalfOpen);
    }

    [Fact]
    public async Task OldSuccessCannotCloseNewlyOpenedCircuit()
    {
        var breaker = Create(new ManualTimeProvider());
        var release = Signal();

        var old = breaker.ExecuteAsync(async _ =>
        {
            await release.Task;
            return 7;
        });

        try
        {
            Open(breaker);
            Assert.Equal(CircuitState.Open, breaker.State);
        }
        finally
        {
            release.TrySetResult(true);
            await old;
        }

        Assert.Equal(CircuitState.Open, breaker.State);
        Assert.Equal(1L, breaker.GetStatistics().StaleCompletions);
    }

    [Fact]
    public async Task OldFailureCannotReopenRecoveredCircuit()
    {
        var clock = new ManualTimeProvider();
        var breaker = Create(clock);
        var release = Signal();

        var old = breaker.ExecuteAsync<int>(async _ =>
        {
            await release.Task;
            throw new TimeoutException();
        });

        try
        {
            Open(breaker);
            clock.Advance(TimeSpan.FromSeconds(10));
            breaker.Execute(() => 1);
            Assert.Equal(CircuitState.Closed, breaker.State);
        }
        finally
        {
            release.TrySetResult(true);
            await Assert.ThrowsAsync<TimeoutException>(() => old);
        }

        Assert.Equal(CircuitState.Closed, breaker.State);
        Assert.Equal(1L, breaker.GetStatistics().StaleCompletions);
    }

    [Fact]
    public async Task IgnoredProbeReleasesRecoverySlot()
    {
        var clock = new ManualTimeProvider();
        var breaker = Create(clock);
        Open(breaker);
        clock.Advance(TimeSpan.FromSeconds(10));
        using var source = new CancellationTokenSource();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            breaker.ExecuteAsync<int>(token =>
            {
                source.Cancel();
                return Task.FromCanceled<int>(token);
            }, source.Token));

        Assert.Equal(CircuitState.HalfOpen, breaker.State);
        Assert.Equal(0L, breaker.GetStatistics().InFlight);

        Assert.Equal(10, await breaker.ExecuteAsync(_ => Task.FromResult(10)));
        Assert.Equal(CircuitState.Closed, breaker.State);
    }

    [Fact]
    public async Task ParallelHealthyRequestsPreserveMetrics()
    {
        var breaker = Create(new ManualTimeProvider());

        await Task.WhenAll(Enumerable.Range(0, 500).Select(i =>
            Task.Run(() => breaker.Execute(() => i))));

        var stats = breaker.GetStatistics();
        Assert.Equal(500L, stats.StartedOperations);
        Assert.Equal(500L, stats.SuccessfulOperations);
        Assert.Equal(0L, stats.InFlight);
        Assert.Equal(CircuitState.Closed, stats.State);
    }
}
