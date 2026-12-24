using RateLimitingDemo;
using Xunit;

namespace RateLimitingDemo.Tests;

public sealed class AlgorithmBehaviourTests
{
    // Fixed Window

    [Fact]
    public void FixedWindowShouldResetAtExactBoundary()
    {
        var clock = new ManualTimeProvider();

        var limiter = new FixedWindowRateLimiter(
            1,
            TimeSpan.FromSeconds(10),
            clock);

        Assert.True(
            limiter.TryAcquire("client-a").IsAllowed);

        clock.Advance(
            TimeSpan.FromSeconds(10) -
            TimeSpan.FromTicks(1));

        var rejected =
            limiter.TryAcquire("client-a");

        Assert.False(rejected.IsAllowed);

        Assert.Equal(
            TimeSpan.FromTicks(1),
            rejected.RetryAfter.GetValueOrDefault());

        clock.Advance(TimeSpan.FromTicks(1));

        Assert.True(
            limiter.TryAcquire("client-a").IsAllowed);
    }

    [Fact]
    public void FixedWindowShouldDemonstrateBoundaryBurst()
    {
        var clock = new ManualTimeProvider();

        var limiter = new FixedWindowRateLimiter(
            5,
            TimeSpan.FromSeconds(10),
            clock);

        clock.Advance(
            TimeSpan.FromMilliseconds(9900));

        for (var i = 0; i < 5; i++)
        {
            Assert.True(
                limiter.TryAcquire("client-a").IsAllowed);
        }

        clock.Advance(
            TimeSpan.FromMilliseconds(100));

        for (var i = 0; i < 5; i++)
        {
            Assert.True(
                limiter.TryAcquire("client-a").IsAllowed);
        }

        Assert.Equal(
            10L,
            limiter.GetStatistics().AllowedRequests);
    }

    // Sliding Window Log

    [Fact]
    public void SlidingWindowLogShouldExpireIndividualRequests()
    {
        var clock = new ManualTimeProvider();

        var limiter = new SlidingWindowLogRateLimiter(
            2,
            TimeSpan.FromSeconds(10),
            clock);

        Assert.True(
            limiter.TryAcquire("client-a").IsAllowed);

        clock.Advance(TimeSpan.FromSeconds(1));

        Assert.True(
            limiter.TryAcquire("client-a").IsAllowed);

        clock.Advance(TimeSpan.FromSeconds(9));

        Assert.True(
            limiter.TryAcquire("client-a").IsAllowed);

        var rejected =
            limiter.TryAcquire("client-a");

        Assert.False(rejected.IsAllowed);

        Assert.Equal(
            TimeSpan.FromSeconds(1),
            rejected.RetryAfter.GetValueOrDefault());

        clock.Advance(TimeSpan.FromSeconds(1));

        Assert.True(
            limiter.TryAcquire("client-a").IsAllowed);
    }

    // Sliding Window Counter

    [Fact]
    public void SlidingWindowCounterShouldApplyWeightedDecay()
    {
        var clock = new ManualTimeProvider();

        var limiter =
            new SlidingWindowCounterRateLimiter(
                5,
                TimeSpan.FromSeconds(10),
                clock);

        for (var i = 0; i < 5; i++)
        {
            limiter.TryAcquire("client-a");
        }

        var rejected =
            limiter.TryAcquire("client-a");

        Assert.Equal(
            TimeSpan.FromSeconds(12),
            rejected.RetryAfter.GetValueOrDefault());

        clock.Advance(TimeSpan.FromSeconds(10));

        Assert.False(
            limiter.TryAcquire("client-a").IsAllowed);

        clock.Advance(TimeSpan.FromSeconds(2));

        var accepted =
            limiter.TryAcquire("client-a");

        Assert.True(accepted.IsAllowed);
        Assert.Equal(0, accepted.RemainingPermits);
    }

    [Fact]
    public void SlidingWindowCounterShouldDemonstrateApproximation()
    {
        var clock = new ManualTimeProvider();

        var counter =
            new SlidingWindowCounterRateLimiter(
                5,
                TimeSpan.FromSeconds(10),
                clock);

        var log =
            new SlidingWindowLogRateLimiter(
                5,
                TimeSpan.FromSeconds(10),
                clock);

        clock.Advance(
            TimeSpan.FromMilliseconds(9900));

        for (var i = 0; i < 5; i++)
        {
            counter.TryAcquire("client-a");
            log.TryAcquire("client-a");
        }

        clock.Advance(
            TimeSpan.FromMilliseconds(2100));

        Assert.True(
            counter.TryAcquire("client-a").IsAllowed);

        Assert.False(
            log.TryAcquire("client-a").IsAllowed);
    }

    // Token Bucket

    [Fact]
    public void TokenBucketShouldPreserveFractionalTokens()
    {
        var clock = new ManualTimeProvider();

        var limiter = new TokenBucketRateLimiter(
            1,
            2,
            TimeSpan.FromSeconds(1),
            clock);

        Assert.True(
            limiter.TryAcquire("client-a").IsAllowed);

        clock.Advance(
            TimeSpan.FromMilliseconds(250));

        var rejected =
            limiter.TryAcquire("client-a");

        Assert.False(rejected.IsAllowed);

        Assert.Equal(
            TimeSpan.FromMilliseconds(250),
            rejected.RetryAfter.GetValueOrDefault());

        clock.Advance(
            TimeSpan.FromMilliseconds(250));

        Assert.True(
            limiter.TryAcquire("client-a").IsAllowed);
    }

    [Fact]
    public void TokenBucketShouldNeverExceedMaximumCapacity()
    {
        var clock = new ManualTimeProvider();

        var limiter = new TokenBucketRateLimiter(
            5,
            2,
            TimeSpan.FromSeconds(1),
            clock);

        limiter.TryAcquire("client-a");

        clock.Advance(TimeSpan.FromHours(1));

        var allowed = 0;

        for (var i = 0; i < 10; i++)
        {
            if (limiter.TryAcquire("client-a").IsAllowed)
            {
                allowed++;
            }
        }

        Assert.Equal(5, allowed);
    }

    [Fact]
    public void TokenBucketShouldRoundRetryDurationUpward()
    {
        var clock = new ManualTimeProvider();

        var limiter = new TokenBucketRateLimiter(
            1,
            3,
            TimeSpan.FromSeconds(1),
            clock);

        limiter.TryAcquire("client-a");

        var rejected =
            limiter.TryAcquire("client-a");

        Assert.Equal(
            TimeSpan.FromTicks(3333334),
            rejected.RetryAfter.GetValueOrDefault());

        clock.Advance(
            TimeSpan.FromTicks(3333333));

        Assert.False(
            limiter.TryAcquire("client-a").IsAllowed);

        clock.Advance(TimeSpan.FromTicks(1));

        Assert.True(
            limiter.TryAcquire("client-a").IsAllowed);
    }
}