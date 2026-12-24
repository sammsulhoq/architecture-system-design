namespace RateLimitingDemo;

internal static class TokenBucketDemo
{
    public static void Run()
    {
        Console.WriteLine("\n--- Token Bucket ---");

        var clock = new ManualTimeProvider();

        var limiter = new TokenBucketRateLimiter(
            capacity: 5,
            refillTokens: 2,
            refillPeriod: TimeSpan.FromSeconds(1),
            timeProvider: clock);

        Console.WriteLine(
            $"Bucket capacity: {limiter.Capacity}");

        Console.WriteLine(
            $"Refill rate    : " +
            $"{limiter.TokensPerSecond:N2} tokens/sec");

        Console.WriteLine("\n--- Initial Burst ---");

        for (var i = 0; i < 5; i++)
        {
            var decision =
                limiter.TryAcquire("client-a");

            Check(
                decision.IsAllowed,
                $"Burst request {i + 1} is accepted");

            Check(
                decision.RemainingPermits == 4 - i,
                $"Remaining tokens: {4 - i}");
        }

        var rejected =
            limiter.TryAcquire("client-a");

        Check(
            !rejected.IsAllowed,
            "Sixth immediate request is rejected");

        Check(
            rejected.RetryAfter ==
                TimeSpan.FromMilliseconds(500),
            "First token becomes available in 500 ms");

        Console.WriteLine(
            "\n--- Fractional Token Replenishment ---");

        clock.Advance(
            TimeSpan.FromMilliseconds(250));

        rejected =
            limiter.TryAcquire("client-a");

        Check(
            !rejected.IsAllowed,
            "Half a token is insufficient");

        Check(
            rejected.RetryAfter ==
                TimeSpan.FromMilliseconds(250),
            "Remaining retry duration is 250 ms");

        clock.Advance(
            TimeSpan.FromMilliseconds(250));

        var accepted =
            limiter.TryAcquire("client-a");

        Check(
            accepted.IsAllowed,
            "One token is replenished after 500 ms");

        Check(
            accepted.RemainingPermits == 0,
            "Replenished token is consumed");

        // Accumulate another 1.5 tokens.

        clock.Advance(
            TimeSpan.FromMilliseconds(750));

        accepted =
            limiter.TryAcquire("client-a");

        Check(
            accepted.IsAllowed,
            "Accumulated fractional tokens permit a request");

        rejected =
            limiter.TryAcquire("client-a");

        Check(
            !rejected.IsAllowed,
            "Remaining half token is insufficient");

        Check(
            rejected.RetryAfter ==
                TimeSpan.FromMilliseconds(250),
            "Fractional balance is preserved");

        clock.Advance(
            TimeSpan.FromMilliseconds(250));

        accepted =
            limiter.TryAcquire("client-a");

        Check(
            accepted.IsAllowed,
            "Remaining fractional balance completes a token");

        Console.WriteLine(
            "\n--- Independent Client Quotas ---");

        var secondClient =
            limiter.TryAcquire("client-b");

        Check(
            secondClient.IsAllowed,
            "Client B starts with a full bucket");

        Check(
            secondClient.RemainingPermits == 4,
            "Client B has four remaining tokens");

        Console.WriteLine(
            "\n--- Maximum Bucket Capacity ---");

        clock.Advance(TimeSpan.FromSeconds(100));

        var acceptedAfterIdle = 0;

        for (var i = 0; i < 10; i++)
        {
            if (limiter.TryAcquire("client-a").IsAllowed)
            {
                acceptedAfterIdle++;
            }
        }

        Check(
            acceptedAfterIdle == 5,
            "Long inactivity does not exceed bucket capacity");

        Console.WriteLine(
            "\n--- Non-Integral Refill Interval ---");

        ValidateRefillPrecision();

        Console.WriteLine(
            "\nToken Bucket validations passed.");
    }

    private static void ValidateRefillPrecision()
    {
        var clock = new ManualTimeProvider();

        var limiter = new TokenBucketRateLimiter(
            capacity: 1,
            refillTokens: 3,
            refillPeriod: TimeSpan.FromSeconds(1),
            timeProvider: clock);

        Check(
            limiter.TryAcquire("client-a").IsAllowed,
            "Initial token is available");

        var rejected =
            limiter.TryAcquire("client-a");

        Check(
            rejected.RetryAfter ==
                TimeSpan.FromTicks(3333334),
            "Retry duration is rounded upward");

        clock.Advance(
            TimeSpan.FromTicks(3333333));

        rejected =
            limiter.TryAcquire("client-a");

        Check(
            !rejected.IsAllowed,
            "Request one tick before replenishment is rejected");

        Check(
            rejected.RetryAfter == TimeSpan.FromTicks(1),
            "Exactly one tick remains");

        clock.Advance(TimeSpan.FromTicks(1));

        Check(
            limiter.TryAcquire("client-a").IsAllowed,
            "Request is accepted when sufficient units accumulate");
    }

    private static void Check(
        bool condition,
        string message)
    {
        if (!condition)
        {
            throw new InvalidOperationException(
                message);
        }

        Console.WriteLine($"PASS: {message}");
    }
}