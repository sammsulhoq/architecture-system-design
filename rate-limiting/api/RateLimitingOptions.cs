namespace RateLimitingDemo.Api;

internal sealed class RateLimitingOptions
{
    public int PermitLimit { get; set; } = 5;

    public int WindowSeconds { get; set; } = 10;

    public int TokenCapacity { get; set; } = 5;

    public int RefillTokens { get; set; } = 1;

    public int RefillPeriodSeconds { get; set; } = 2;

    public int CleanupIntervalSeconds { get; set; } = 15;

    public int MinimumIdleSeconds { get; set; } = 60;
}