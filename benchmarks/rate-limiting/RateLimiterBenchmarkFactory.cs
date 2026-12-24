using RateLimitingDemo;

namespace RateLimitingDemo.Benchmarks;

internal static class RateLimiterBenchmarkFactory
{
    public const int PermitLimit = 100;

    public static readonly TimeSpan Window =
        TimeSpan.FromSeconds(10);

    public static IReadOnlyList<string> Algorithms { get; } =
        new[]
        {
            "Fixed Window",
            "Sliding Window Log",
            "Sliding Window Counter",
            "Token Bucket"
        };

    public static IRateLimiter Create(
        string algorithm,
        ManualTimeProvider clock)
    {
        return algorithm switch
        {
            "Fixed Window" =>
                new FixedWindowRateLimiter(
                    PermitLimit,
                    Window,
                    clock),

            "Sliding Window Log" =>
                new SlidingWindowLogRateLimiter(
                    PermitLimit,
                    Window,
                    clock),

            "Sliding Window Counter" =>
                new SlidingWindowCounterRateLimiter(
                    PermitLimit,
                    Window,
                    clock),

            "Token Bucket" =>
                new TokenBucketRateLimiter(
                    capacity: PermitLimit,
                    refillTokens: 10,
                    refillPeriod: TimeSpan.FromSeconds(1),
                    timeProvider: clock),

            _ => throw new ArgumentException(
                $"Unknown algorithm: {algorithm}",
                nameof(algorithm))
        };
    }
}