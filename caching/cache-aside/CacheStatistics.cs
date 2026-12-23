namespace CacheAsidePattern;

internal sealed record CacheStatistics(
    long Hits,
    long Misses,
    long NegativeHits,
    long Expirations,
    long DatabaseReads,
    long Invalidations)
{
    public long TotalRequests =>
        Hits + Misses + NegativeHits;

    public double HitRatio =>
        TotalRequests == 0
            ? 0
            : (double)(Hits + NegativeHits) / TotalRequests;

    public double DatabaseAvoidanceRatio =>
        TotalRequests == 0
            ? 0
            : 1.0 - ((double)DatabaseReads / TotalRequests);
}