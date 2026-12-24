namespace RateLimitingDemo;

internal sealed record RateLimiterStatistics(
    long AllowedRequests,
    long RejectedRequests,
    long EvictedPartitions,
    int ActivePartitions)
{
    public long TotalRequests =>
        AllowedRequests + RejectedRequests;

    public double AcceptanceRatio =>
        TotalRequests == 0
            ? 0
            : (double)AllowedRequests / TotalRequests;

    public double RejectionRatio =>
        TotalRequests == 0
            ? 0
            : (double)RejectedRequests / TotalRequests;
}