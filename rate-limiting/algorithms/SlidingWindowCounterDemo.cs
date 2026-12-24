namespace RateLimitingDemo;

internal static class SlidingWindowCounterDemo
{
    public static void Run()
    {
        Console.WriteLine(
            "\n--- Sliding Window Counter ---");

        var clock = new ManualTimeProvider();

        var limiter = new SlidingWindowCounterRateLimiter(
            permitLimit: 5,
            window: TimeSpan.FromSeconds(10),
            timeProvider: clock);

        Console.WriteLine(
            "\n--- Initial Quota ---");

        for (var i = 0; i < 5; i++)
        {
            var decision =
                limiter.TryAcquire("client-a");

            Check(
                decision.IsAllowed,
                $"Initial request {i + 1} is accepted");

            Check(
                decision.RemainingPermits == 4 - i,
                $"Remaining quota is {4 - i}");
        }

        var rejected =
            limiter.TryAcquire("client-a");

        Check(
            !rejected.IsAllowed,
            "Sixth request is rejected");

        Check(
            rejected.RetryAfter ==
                TimeSpan.FromSeconds(12),
            "Retry includes next window and weighted decay");

        Console.WriteLine(
            "\n--- Independent Client Quotas ---");

        var secondClient =
            limiter.TryAcquire("client-b");

        Check(
            secondClient.IsAllowed,
            "Client B has an independent quota");

        Check(
            secondClient.RemainingPermits == 4,
            "Client B has four remaining permits");

        Console.WriteLine(
            "\n--- Window Rotation ---");

        clock.Advance(TimeSpan.FromSeconds(10));

        rejected =
            limiter.TryAcquire("client-a");

        Check(
            !rejected.IsAllowed,
            "Quota is not immediately restored at boundary");

        Check(
            rejected.RetryAfter ==
                TimeSpan.FromSeconds(2),
            "First weighted permit becomes available in two seconds");

        clock.Advance(TimeSpan.FromSeconds(1));

        rejected =
            limiter.TryAcquire("client-a");

        Check(
            !rejected.IsAllowed,
            "Request remains rejected at 11 seconds");

        Check(
            rejected.RetryAfter ==
                TimeSpan.FromSeconds(1),
            "Remaining retry duration is one second");

        clock.Advance(TimeSpan.FromSeconds(1));

        var accepted =
            limiter.TryAcquire("client-a");

        Check(
            accepted.IsAllowed,
            "First weighted permit is restored at 12 seconds");

        Check(
            accepted.RemainingPermits == 0,
            "Only one additional permit is available");

        rejected =
            limiter.TryAcquire("client-a");

        Check(
            !rejected.IsAllowed,
            "Immediate additional request is rejected");

        Check(
            rejected.RetryAfter ==
                TimeSpan.FromSeconds(2),
            "Next weighted permit requires two seconds");

        clock.Advance(TimeSpan.FromSeconds(2));

        accepted =
            limiter.TryAcquire("client-a");

        Check(
            accepted.IsAllowed,
            "Next weighted permit is restored at 14 seconds");

        Console.WriteLine(
            "\n--- Inactive Window Reset ---");

        clock.Advance(TimeSpan.FromSeconds(26));

        accepted =
            limiter.TryAcquire("client-a");

        Check(
            accepted.IsAllowed,
            "Request accepted after multiple inactive windows");

        Check(
            accepted.RemainingPermits == 4,
            "Old window counters have been discarded");

        Console.WriteLine(
            "\n--- Algorithm Approximation ---");

        ValidateApproximation();

        Console.WriteLine(
            "\nSliding Window Counter validations passed.");
    }

    private static void ValidateApproximation()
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
            Check(
                counter.TryAcquire("client-a").IsAllowed,
                "Counter accepts initial request");

            Check(
                log.TryAcquire("client-a").IsAllowed,
                "Log accepts initial request");
        }

        clock.Advance(
            TimeSpan.FromMilliseconds(100));

        Check(
            !counter.TryAcquire("client-a").IsAllowed,
            "Counter rejects immediate boundary burst");

        Check(
            !log.TryAcquire("client-a").IsAllowed,
            "Log rejects immediate boundary burst");

        clock.Advance(TimeSpan.FromSeconds(2));

        var counterDecision =
            counter.TryAcquire("client-a");

        var logDecision =
            log.TryAcquire("client-a");

        Check(
            counterDecision.IsAllowed,
            "Counter restores an estimated permit");

        Check(
            !logDecision.IsAllowed,
            "Exact rolling log still rejects request");

        Console.WriteLine(
            "Counter decision: ALLOWED");

        Console.WriteLine(
            "Log decision    : REJECTED");

        Console.WriteLine(
            "Demonstrated approximation trade-off.");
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