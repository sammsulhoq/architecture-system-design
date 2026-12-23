
namespace LfuCaching;

internal readonly record struct CacheStatistics(
    long Hits,
    long Misses,
    long Insertions,
    long Updates,
    long Evictions,
    long Removals,
    long RemovalMisses,
    long ClearOperations,
    long ClearedEntries,
    long FrequencyPromotions,
    int FrequencyBucketCount,
    long? MinimumFrequency,
    long? MaximumFrequency,
    int Count,
    int Capacity)
{
    public long TotalRequests => Hits + Misses;

    public long TotalWrites => Insertions + Updates;

    public double HitRatio =>
        TotalRequests == 0
            ? 0
            : (double)Hits / TotalRequests;

    public double MissRatio =>
        TotalRequests == 0
            ? 0
            : (double)Misses / TotalRequests;

    public double Utilization =>
        (double)Count / Capacity;
}
