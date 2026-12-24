using Microsoft.Extensions.Options;
using RateLimitingDemo;

namespace RateLimitingDemo.Api;

internal sealed class RateLimitPolicyRegistry
{
    private readonly Dictionary<string, IRateLimiter> _policies;

    public IReadOnlyDictionary<string, IRateLimiter> Policies =>
        _policies;

    public RateLimitPolicyRegistry(
        IOptions<RateLimitingOptions> options,
        TimeProvider timeProvider)
    {
        var configuration = options.Value;

        var window = TimeSpan.FromSeconds(
            configuration.WindowSeconds);

        _policies = new Dictionary<string, IRateLimiter>(
            StringComparer.OrdinalIgnoreCase)
        {
            ["fixed-window"] =
                new FixedWindowRateLimiter(
                    configuration.PermitLimit,
                    window,
                    timeProvider),

            ["sliding-window-log"] =
                new SlidingWindowLogRateLimiter(
                    configuration.PermitLimit,
                    window,
                    timeProvider),

            ["sliding-window-counter"] =
                new SlidingWindowCounterRateLimiter(
                    configuration.PermitLimit,
                    window,
                    timeProvider),

            ["token-bucket"] =
                new TokenBucketRateLimiter(
                    configuration.TokenCapacity,
                    configuration.RefillTokens,
                    TimeSpan.FromSeconds(
                        configuration.RefillPeriodSeconds),
                    timeProvider)
        };
    }

    public bool TryGetPolicy(
        string name,
        out IRateLimiter? limiter)
    {
        return _policies.TryGetValue(
            name,
            out limiter);
    }

    public Dictionary<string, RateLimiterStatistics>
        GetStatistics()
    {
        return _policies.ToDictionary(
            entry => entry.Key,
            entry => entry.Value.GetStatistics());
    }
}