namespace RateLimitingDemo;

internal static class SlidingWindowLogDemo
{
    public static void Run()
    {
        Console.WriteLine(
            "\n--- Sliding Window Log ---");

        var clock = new ManualTimeProvider();

        var limiter = new SlidingWindowLogRateLimiter(
            permitLimit: 5,
            window: TimeSpan.FromSeconds(10),
            timeProvider: clock);

        Console.WriteLine(
            $"Permit limit: {limiter.PermitLimit}");

        Console.WriteLine(
            $"Rolling window: {limiter.Window.TotalSeconds} seconds");

        Console.WriteLine(
            "\n--- Initial Quota Consumption ---");

        // Accept one request at each timestamp:
        // 0s, 1s, 2s, 3s and 4s.

        for (var i = 0; i < 5; i++)
        {
            var decision =
                limiter.TryAcquire("client-a");

            Check(
                decision.IsAllowed,
                $"Request at {i}s is allowed");

            Check(
                decision.RemainingPermits == 4 - i,
                $"Remaining quota is {4 - i}");

            if (i < 4)
            {
                clock.Advance(
                    TimeSpan.FromSeconds(1));
            }
        }

        var rejected =
            limiter.TryAcquire("client-a");

        Check(
            !rejected.IsAllowed,
            "Sixth request is rejected");

        Check(
            rejected.RetryAfter ==
                TimeSpan.FromSeconds(6),
            "Oldest request expires after six seconds");

        Console.WriteLine(
            "\n--- Independent Partitions ---");

        var secondClient =
            limiter.TryAcquire("client-b");

        Check(
            secondClient.IsAllowed,
            "Client B has an independent quota");

        Check(
            secondClient.RemainingPermits == 4,
            "Client B has four remaining permits");

        Console.WriteLine(
            "\n--- Rolling Expiration ---");

        // Current time is 4s. Advance to 9s.

        clock.Advance(TimeSpan.FromSeconds(5));

        rejected =
            limiter.TryAcquire("client-a");

        Check(
            !rejected.IsAllowed,
            "Request at 9s is rejected");

        Check(
            rejected.RetryAfter ==
                TimeSpan.FromSeconds(1),
            "Retry duration is one second");

        // Advance to 10s.
        // The request accepted at 0s expires.

        clock.Advance(TimeSpan.FromSeconds(1));

        var accepted =
            limiter.TryAcquire("client-a");

        Check(
            accepted.IsAllowed,
            "Request at 10s is accepted");

        Check(
            accepted.RemainingPermits == 0,
            "Only one expired permit was restored");

        rejected =
            limiter.TryAcquire("client-a");

        Check(
            !rejected.IsAllowed,
            "Additional request at 10s is rejected");

        Check(
            rejected.RetryAfter ==
                TimeSpan.FromSeconds(1),
            "Next permit becomes available at 11s");

        clock.Advance(TimeSpan.FromSeconds(1));

        accepted =
            limiter.TryAcquire("client-a");

        Check(
            accepted.IsAllowed,
            "Request at 11s is accepted");

        Console.WriteLine(
            "\n--- Boundary Burst Prevention ---");

        ValidateBoundaryBurst();

        Console.WriteLine(
            "\nSliding Window Log validations passed.");
    }

    private static void ValidateBoundaryBurst()
    {
        var clock = new ManualTimeProvider();

        var limiter =
            new SlidingWindowLogRateLimiter(
                permitLimit: 5,
                window: TimeSpan.FromSeconds(10),
                timeProvider: clock);

        clock.Advance(
            TimeSpan.FromMilliseconds(9900));

        var allowedRequests = 0;

        for (var i = 0; i < 5; i++)
        {
            if (limiter.TryAcquire(
                    "burst-client").IsAllowed)
            {
                allowedRequests++;
            }
        }

        // Cross the fixed window boundary.

        clock.Advance(
            TimeSpan.FromMilliseconds(100));

        var rejectedRequests = 0;

        for (var i = 0; i < 5; i++)
        {
            var decision =
                limiter.TryAcquire("burst-client");

            if (!decision.IsAllowed)
            {
                rejectedRequests++;
            }
        }

        Check(
            allowedRequests == 5,
            "First batch of five requests is accepted");

        Check(
            rejectedRequests == 5,
            "Second batch is rejected across the boundary");

        var rejected =
            limiter.TryAcquire("burst-client");

        Check(
            rejected.RetryAfter ==
                TimeSpan.FromMilliseconds(9900),
            "Retry duration follows oldest accepted request");

        // Original requests now expire at 19.9s.

        clock.Advance(
            TimeSpan.FromMilliseconds(9900));

        var recoveredRequests = 0;

        for (var i = 0; i < 5; i++)
        {
            if (limiter.TryAcquire(
                    "burst-client").IsAllowed)
            {
                recoveredRequests++;
            }
        }

        Check(
            recoveredRequests == 5,
            "Quota is restored after rolling expiration");

        Console.WriteLine(
            $"Initial allowed requests    : {allowedRequests}");

        Console.WriteLine(
            $"Boundary rejected requests  : {rejectedRequests}");

        Console.WriteLine(
            $"Recovered permits           : {recoveredRequests}");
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