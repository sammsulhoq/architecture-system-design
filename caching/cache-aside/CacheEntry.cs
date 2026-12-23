namespace CacheAsidePattern;

internal sealed record CacheEntry(
    Product? Product,
    long Timestamp,
    TimeSpan Ttl);