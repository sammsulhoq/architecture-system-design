using RateLimitingDemo;
using Xunit;

namespace RateLimitingDemo.Tests;

public sealed class RateLimiterContractTests
{
    public static IEnumerable<object[]> Algorithms =>
        new[]
        {
            new object[] { "fixed-window" },
            new object[] { "sliding-window-log" },
            new object[] { "sliding-window-counter" },
            new object[] { "token-bucket" }
        };

    [Theory]
    [MemberData(nameof(Algorithms))]
    public void RequestsShouldRespectConfiguredQuota(
        string algorithm)
    {
        var clock = new ManualTimeProvider();

        var limiter = RateLimiterTestFactory.Create(
            algorithm, clock);

        for (var i = 0; i < 5; i++)
        {
            var decision =
                limiter.TryAcquire("client-a");

            Assert.True(decision.IsAllowed);

            Assert.Equal(
                4 - i,
                decision.RemainingPermits);

            Assert.Null(decision.RetryAfter);
        }

        var rejected =
            limiter.TryAcquire("client-a");

        Assert.False(rejected.IsAllowed);
        Assert.Equal(0, rejected.RemainingPermits);
        Assert.NotNull(rejected.RetryAfter);

        Assert.True(
            rejected.RetryAfter.Value >
            TimeSpan.Zero);
    }

    [Theory]
    [MemberData(nameof(Algorithms))]
    public void ClientsShouldHaveIndependentQuotas(
        string algorithm)
    {
        var clock = new ManualTimeProvider();

        var limiter = RateLimiterTestFactory.Create(
            algorithm, clock);

        for (var i = 0; i < 5; i++)
        {
            limiter.TryAcquire("client-a");
        }

        Assert.False(
            limiter.TryAcquire("client-a").IsAllowed);

        var secondClient =
            limiter.TryAcquire("client-b");

        Assert.True(secondClient.IsAllowed);

        Assert.Equal(
            4,
            secondClient.RemainingPermits);

        Assert.Equal(2, limiter.PartitionCount);
    }

    [Theory]
    [MemberData(nameof(Algorithms))]
    public void StatisticsShouldRepresentRequestOutcomes(
        string algorithm)
    {
        var clock = new ManualTimeProvider();

        var limiter = RateLimiterTestFactory.Create(
            algorithm, clock);

        for (var i = 0; i < 10; i++)
        {
            limiter.TryAcquire("client-a");
        }

        var statistics = limiter.GetStatistics();

        Assert.Equal(10L, statistics.TotalRequests);
        Assert.Equal(5L, statistics.AllowedRequests);
        Assert.Equal(5L, statistics.RejectedRequests);
        Assert.Equal(1, statistics.ActivePartitions);
        Assert.Equal(0L, statistics.EvictedPartitions);

        Assert.Equal(
            0.5,
            statistics.AcceptanceRatio,
            6);

        Assert.Equal(
            0.5,
            statistics.RejectionRatio,
            6);
    }

    [Theory]
    [MemberData(nameof(Algorithms))]
    public void ConcurrentRequestsShouldNotExceedQuota(
        string algorithm)
    {
        var clock = new ManualTimeProvider();

        var limiter = RateLimiterTestFactory.Create(
            algorithm,
            clock,
            permitLimit: 100);

        var allowed = 0;

        Parallel.For(0, 1000, _ =>
        {
            if (limiter.TryAcquire(
                    "shared-client").IsAllowed)
            {
                Interlocked.Increment(ref allowed);
            }
        });

        var statistics = limiter.GetStatistics();

        Assert.Equal(100, allowed);
        Assert.Equal(100L, statistics.AllowedRequests);
        Assert.Equal(900L, statistics.RejectedRequests);
        Assert.Equal(1000L, statistics.TotalRequests);
    }

    [Theory]
    [MemberData(nameof(Algorithms))]
    public void ConcurrentClientsShouldRemainIsolated(
        string algorithm)
    {
        var clock = new ManualTimeProvider();

        var limiter = RateLimiterTestFactory.Create(
            algorithm, clock);

        const int clientCount = 100;

        var incorrectResults = 0;

        Parallel.For(0, clientCount, i =>
        {
            var clientId = $"client-{i}";

            var allowed = 0;

            for (var request = 0;
                 request < 10;
                 request++)
            {
                if (limiter.TryAcquire(
                        clientId).IsAllowed)
                {
                    allowed++;
                }
            }

            if (allowed != 5)
            {
                Interlocked.Increment(
                    ref incorrectResults);
            }
        });

        var statistics = limiter.GetStatistics();

        Assert.Equal(0, incorrectResults);
        Assert.Equal(clientCount, limiter.PartitionCount);
        Assert.Equal(500L, statistics.AllowedRequests);
        Assert.Equal(500L, statistics.RejectedRequests);
    }

    [Theory]
    [MemberData(nameof(Algorithms))]
    public void CleanupShouldRespectSafeRetentionHorizon(
        string algorithm)
    {
        var clock = new ManualTimeProvider();

        var limiter = RateLimiterTestFactory.Create(
            algorithm, clock);

        for (var i = 0; i < 5; i++)
        {
            limiter.TryAcquire("client-a");
        }

        clock.Advance(TimeSpan.FromSeconds(1));

        Assert.Equal(
            0,
            limiter.RemoveInactivePartitions(
                TimeSpan.FromMilliseconds(500)));

        Assert.Equal(1, limiter.PartitionCount);

        clock.Advance(TimeSpan.FromSeconds(20));

        // Even when the safe horizon has elapsed,
        // respect the configured minimum idle time.

        Assert.Equal(
            0,
            limiter.RemoveInactivePartitions(
                TimeSpan.FromSeconds(30)));

        Assert.Equal(
            1,
            limiter.RemoveInactivePartitions(
                TimeSpan.FromSeconds(5)));

        Assert.Equal(0, limiter.PartitionCount);

        var statistics = limiter.GetStatistics();

        Assert.Equal(1L, statistics.EvictedPartitions);
        Assert.Equal(5L, statistics.TotalRequests);

        var recreated =
            limiter.TryAcquire("client-a");

        Assert.True(recreated.IsAllowed);
        Assert.Equal(4, recreated.RemainingPermits);
    }

    [Theory]
    [MemberData(nameof(Algorithms))]
    public void CleanupShouldPreserveRecentlyActiveClients(
        string algorithm)
    {
        var clock = new ManualTimeProvider();

        var limiter = RateLimiterTestFactory.Create(
            algorithm, clock);

        limiter.TryAcquire("inactive-client");
        limiter.TryAcquire("active-client");

        clock.Advance(TimeSpan.FromSeconds(25));

        limiter.TryAcquire("active-client");

        var removed =
            limiter.RemoveInactivePartitions(
                TimeSpan.FromSeconds(5));

        Assert.Equal(1, removed);
        Assert.Equal(1, limiter.PartitionCount);

        var activeDecision =
            limiter.TryAcquire("active-client");

        Assert.Equal(
            3,
            activeDecision.RemainingPermits);

        var inactiveDecision =
            limiter.TryAcquire("inactive-client");

        Assert.Equal(
            4,
            inactiveDecision.RemainingPermits);
    }

    [Theory]
    [MemberData(nameof(Algorithms))]
    public void InvalidInputShouldNotCreatePartitions(
        string algorithm)
    {
        var clock = new ManualTimeProvider();

        var limiter = RateLimiterTestFactory.Create(
            algorithm, clock);

        Assert.Throws<ArgumentNullException>(
            () => limiter.TryAcquire(null!));

        Assert.Throws<ArgumentException>(
            () => limiter.TryAcquire(string.Empty));

        Assert.Throws<ArgumentException>(
            () => limiter.TryAcquire("   "));

        Assert.Throws<ArgumentOutOfRangeException>(
            () => limiter.RemoveInactivePartitions(
                TimeSpan.Zero));

        var statistics = limiter.GetStatistics();

        Assert.Equal(0, limiter.PartitionCount);
        Assert.Equal(0L, statistics.TotalRequests);
        Assert.Equal(0L, statistics.AllowedRequests);
        Assert.Equal(0L, statistics.RejectedRequests);
        Assert.Equal(0.0, statistics.AcceptanceRatio);
        Assert.Equal(0.0, statistics.RejectionRatio);
    }
}