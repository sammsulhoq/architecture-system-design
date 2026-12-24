namespace RateLimitingDemo;

internal sealed record RateLimitDecision(
    bool IsAllowed,
    int RemainingPermits,
    TimeSpan? RetryAfter);