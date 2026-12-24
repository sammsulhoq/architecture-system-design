using RateLimitingDemo;

namespace RateLimitingDemo.Tests;

internal static class RateLimiterTestFactory
{
    public static IRateLimiter Create(
        string algorithm,
        ManualTimeProvider clock,
        int permitLimit = 5)
    {
        var window = TimeSpan.FromSeconds(10);

        return algorithm switch
        {
            "fixed-window" =>
                new FixedWindowRateLimiter(
                    permitLimit,
                    window,
                    clock),

            "sliding-window-log" =>
                new SlidingWindowLogRateLimiter(
                    permitLimit,
                    window,
                    clock),

            "sliding-window-counter" =>
                new SlidingWindowCounterRateLimiter(
                    permitLimit,
                    window,
                    clock),

            "token-bucket" =>
                new TokenBucketRateLimiter(
                    capacity: permitLimit,
                    refillTokens: permitLimit,
                    refillPeriod: window,
                    timeProvider: clock),

            _ => throw new ArgumentException(
                $"Unsupported algorithm: {algorithm}",
                nameof(algorithm))
        };
    }
}