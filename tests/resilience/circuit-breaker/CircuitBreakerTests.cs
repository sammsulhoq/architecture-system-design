using CircuitBreakerDemo;
using Xunit;

namespace CircuitBreakerDemo.Tests;

public sealed class CircuitBreakerTests
{
    private static CircuitBreaker Create(ManualTimeProvider clock, int threshold = 2) =>
        new(threshold, TimeSpan.FromSeconds(10), clock);

    private static void Fail(CircuitBreaker breaker) =>
        Assert.Throws<TimeoutException>(() =>
            breaker.Execute<int>(() => throw new TimeoutException()));

    [Fact]
    public void InitialStateIsClosed()
    {
        var breaker = Create(new ManualTimeProvider());
        Assert.Equal(CircuitState.Closed, breaker.State);
        Assert.Equal(7, breaker.Execute(() => 7));
    }

    [Fact]
    public void ConsecutiveFailuresOpenAtThreshold()
    {
        var breaker = Create(new ManualTimeProvider());
        Fail(breaker);
        Assert.Equal(CircuitState.Closed, breaker.State);
        Fail(breaker);
        Assert.Equal(CircuitState.Open, breaker.State);
    }

    [Fact]
    public void SuccessResetsConsecutiveFailures()
    {
        var breaker = Create(new ManualTimeProvider());
        Fail(breaker);
        breaker.Execute(() => 1);
        Fail(breaker);
        Assert.Equal(1, breaker.ConsecutiveFailures);
        Assert.Equal(CircuitState.Closed, breaker.State);
    }

    [Fact]
    public void OpenCircuitNeverInvokesOperation()
    {
        var breaker = Create(new ManualTimeProvider(), 1);
        Fail(breaker);
        var calls = 0;
        var exception = Assert.Throws<CircuitOpenException>(() =>
            breaker.Execute(() => ++calls));

        Assert.Equal(0, calls);
        Assert.Equal(CircuitState.Open, exception.RejectedState);
        Assert.Equal(TimeSpan.FromSeconds(10), exception.RetryAfter);
    }

    [Fact]
    public void TrialIsAdmittedAtExactCooldownBoundary()
    {
        var clock = new ManualTimeProvider();
        var breaker = Create(clock, 1);
        Fail(breaker);

        clock.Advance(TimeSpan.FromSeconds(10) - TimeSpan.FromTicks(1));
        var exception = Assert.Throws<CircuitOpenException>(() =>
            breaker.Execute(() => 1));
        Assert.Equal(TimeSpan.FromTicks(1), exception.RetryAfter);

        clock.Advance(TimeSpan.FromTicks(1));
        breaker.Execute(() =>
        {
            Assert.Equal(CircuitState.HalfOpen, breaker.State);
            return 1;
        });
        Assert.Equal(CircuitState.Closed, breaker.State);
    }

    [Fact]
    public void FailedTrialRestartsCooldown()
    {
        var clock = new ManualTimeProvider();
        var breaker = Create(clock, 1);
        Fail(breaker);
        clock.Advance(TimeSpan.FromSeconds(10));
        Fail(breaker);

        var exception = Assert.Throws<CircuitOpenException>(() =>
            breaker.Execute(() => 1));
        Assert.Equal(TimeSpan.FromSeconds(10), exception.RetryAfter);
    }

    [Fact]
    public void MultipleSuccessfulProbesAreRequired()
    {
        var clock = new ManualTimeProvider();
        var breaker = new CircuitBreaker(new CircuitBreakerOptions
        {
            FailureThreshold = 1,
            OpenDuration = TimeSpan.FromSeconds(10),
            RecoverySuccessThreshold = 3
        }, clock);
        Fail(breaker);
        clock.Advance(TimeSpan.FromSeconds(10));

        breaker.Execute(() => 1);
        breaker.Execute(() => 1);
        Assert.Equal(CircuitState.HalfOpen, breaker.State);
        Assert.Equal(2, breaker.RecoverySuccesses);

        breaker.Execute(() => 1);
        Assert.Equal(CircuitState.Closed, breaker.State);
        Assert.Equal(0, breaker.RecoverySuccesses);
    }

    [Fact]
    public void FailedProbeDiscardsRecoveryProgress()
    {
        var clock = new ManualTimeProvider();
        var breaker = new CircuitBreaker(new CircuitBreakerOptions
        {
            FailureThreshold = 1,
            RecoverySuccessThreshold = 2
        }, clock);

        Fail(breaker);
        clock.Advance(TimeSpan.FromSeconds(10));
        breaker.Execute(() => 1);
        Fail(breaker);
        Assert.Equal(0, breaker.RecoverySuccesses);
        Assert.Equal(CircuitState.Open, breaker.State);
    }

    [Fact]
    public void RollingPolicyRequiresMinimumThroughput()
    {
        var breaker = new CircuitBreaker(new CircuitBreakerOptions
        {
            FailureDetectionMode = FailureDetectionMode.RollingFailureRate,
            MinimumThroughput = 4,
            FailureRatioThreshold = 0.5m
        }, new ManualTimeProvider());

        Fail(breaker);
        Fail(breaker);
        Fail(breaker);
        Assert.Equal(CircuitState.Closed, breaker.State);
        breaker.Execute(() => 1);
        Assert.Equal(CircuitState.Open, breaker.State);
    }

    [Fact]
    public void RollingPolicyOpensAtExactRatioThreshold()
    {
        var breaker = new CircuitBreaker(new CircuitBreakerOptions
        {
            FailureDetectionMode = FailureDetectionMode.RollingFailureRate,
            MinimumThroughput = 4,
            FailureRatioThreshold = 0.5m
        }, new ManualTimeProvider());

        Fail(breaker);
        breaker.Execute(() => 1);
        Fail(breaker);
        breaker.Execute(() => 1);
        Assert.Equal(CircuitState.Open, breaker.State);
    }

    [Fact]
    public void RollingPolicyRemainsClosedBelowThreshold()
    {
        var breaker = new CircuitBreaker(new CircuitBreakerOptions
        {
            FailureDetectionMode = FailureDetectionMode.RollingFailureRate,
            MinimumThroughput = 4,
            FailureRatioThreshold = 0.5m
        }, new ManualTimeProvider());

        for (var i = 0; i < 3; i++) breaker.Execute(() => 1);
        Fail(breaker);

        Assert.Equal(CircuitState.Closed, breaker.State);
        Assert.Equal(0.25m, breaker.GetFailureWindowSnapshot().FailureRatio);
    }

    [Fact]
    public void RollingPolicyExpiresOldOutcomes()
    {
        var clock = new ManualTimeProvider();
        var breaker = new CircuitBreaker(new CircuitBreakerOptions
        {
            FailureDetectionMode = FailureDetectionMode.RollingFailureRate,
            SamplingWindow = TimeSpan.FromSeconds(10),
            MinimumThroughput = 10
        }, clock);

        Fail(breaker);
        clock.Advance(TimeSpan.FromSeconds(9));
        breaker.Execute(() => 1);
        clock.Advance(TimeSpan.FromSeconds(1));

        var snapshot = breaker.GetFailureWindowSnapshot();
        Assert.Equal(1, snapshot.TotalRequests);
        Assert.Equal(0, snapshot.FailedRequests);
    }

    [Fact]
    public void RecoveredCircuitStartsFreshFailureWindow()
    {
        var clock = new ManualTimeProvider();
        var breaker = new CircuitBreaker(new CircuitBreakerOptions
        {
            FailureDetectionMode = FailureDetectionMode.RollingFailureRate,
            MinimumThroughput = 1,
            FailureRatioThreshold = 1m
        }, clock);

        Fail(breaker);
        Assert.Equal(0, breaker.GetFailureWindowSnapshot().TotalRequests);
        clock.Advance(TimeSpan.FromSeconds(10));
        breaker.Execute(() => 1);
        breaker.Execute(() => 1);
        Assert.Equal(1, breaker.GetFailureWindowSnapshot().TotalRequests);
    }

    [Theory]
    [InlineData(0, 1, 1)]
    [InlineData(1, 0, 1)]
    [InlineData(1, 1, 0)]
    public void InvalidIntegerOptionsAreRejected(int threshold, int recovery, int throughput)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new CircuitBreaker(new CircuitBreakerOptions
            {
                FailureThreshold = threshold,
                RecoverySuccessThreshold = recovery,
                MinimumThroughput = throughput
            }));
    }

    [Fact]
    public void InvalidDurationsAndRatioAreRejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new CircuitBreaker(new CircuitBreakerOptions { OpenDuration = TimeSpan.Zero }));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new CircuitBreaker(new CircuitBreakerOptions { SamplingWindow = TimeSpan.Zero }));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new CircuitBreaker(new CircuitBreakerOptions { FailureRatioThreshold = 0m }));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new CircuitBreaker(new CircuitBreakerOptions { FailureRatioThreshold = 1.01m }));
    }

    [Fact]
    public void OriginalExceptionIsPropagated()
    {
        var breaker = Create(new ManualTimeProvider());
        var expected = new InvalidOperationException("failure");
        var actual = Assert.Throws<InvalidOperationException>(() =>
            breaker.Execute<int>(() => throw expected));
        Assert.Same(expected, actual);
    }

    [Fact]
    public void ClassifierCanIgnoreNonTransientExceptions()
    {
        var breaker = new CircuitBreaker(new CircuitBreakerOptions
        {
            FailureThreshold = 1,
            ShouldHandleException = ex => ex is TimeoutException
        });

        Assert.Throws<ArgumentException>(() =>
            breaker.Execute<int>(() => throw new ArgumentException()));
        Assert.Equal(CircuitState.Closed, breaker.State);
        Assert.Equal(1L, breaker.GetStatistics().IgnoredOperations);

        Fail(breaker);
        Assert.Equal(CircuitState.Open, breaker.State);
    }

    [Fact]
    public void ClassifierErrorPreservesOriginalFailureAndAccounting()
    {
        var breaker = new CircuitBreaker(new CircuitBreakerOptions
        {
            ShouldHandleException = _ => throw new InvalidOperationException()
        });

        Fail(breaker);
        var stats = breaker.GetStatistics();
        Assert.Equal(1L, stats.ClassifierErrors);
        Assert.Equal(1L, stats.IgnoredOperations);
        Assert.Equal(0L, stats.InFlight);
    }

    [Fact]
    public void StatisticsTrackTransitionsAndRejections()
    {
        var clock = new ManualTimeProvider();
        var breaker = Create(clock, 1);
        Fail(breaker);
        Assert.Throws<CircuitOpenException>(() => breaker.Execute(() => 1));
        clock.Advance(TimeSpan.FromSeconds(10));
        breaker.Execute(() => 1);

        var stats = breaker.GetStatistics();
        Assert.Equal(3L, stats.TotalRequests);
        Assert.Equal(2L, stats.StartedOperations);
        Assert.Equal(1L, stats.SuccessfulOperations);
        Assert.Equal(1L, stats.FailedOperations);
        Assert.Equal(1L, stats.RejectedOpen);
        Assert.Equal(1L, stats.OpenTransitions);
        Assert.Equal(1L, stats.HalfOpenTransitions);
        Assert.Equal(1L, stats.CloseTransitions);
        Assert.Equal(0L, stats.InFlight);
    }
}
