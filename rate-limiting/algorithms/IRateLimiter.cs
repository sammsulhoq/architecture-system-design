namespace RateLimitingDemo;

internal interface IRateLimiter
{
    int PartitionCount { get; }

    RateLimitDecision TryAcquire(string partitionKey);

    RateLimiterStatistics GetStatistics();

    int RemoveInactivePartitions(TimeSpan minimumIdleTime);
}