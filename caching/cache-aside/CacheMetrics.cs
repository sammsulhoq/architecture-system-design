namespace CacheAsidePattern;

internal sealed class CacheMetrics
{
    private long _hits;
    private long _misses;
    private long _negativeHits;
    private long _expirations;
    private long _databaseReads;
    private long _invalidations;

    public void RecordHit() =>
        Interlocked.Increment(ref _hits);

    public void RecordMiss() =>
        Interlocked.Increment(ref _misses);

    public void RecordNegativeHit() =>
        Interlocked.Increment(ref _negativeHits);

    public void RecordExpiration() =>
        Interlocked.Increment(ref _expirations);

    public void RecordDatabaseRead() =>
        Interlocked.Increment(ref _databaseReads);

    public void RecordInvalidation() =>
        Interlocked.Increment(ref _invalidations);

    public void RecordInvalidations(int count) =>
        Interlocked.Add(ref _invalidations, count);

    public CacheStatistics GetSnapshot() => new(
        Interlocked.Read(ref _hits),
        Interlocked.Read(ref _misses),
        Interlocked.Read(ref _negativeHits),
        Interlocked.Read(ref _expirations),
        Interlocked.Read(ref _databaseReads),
        Interlocked.Read(ref _invalidations));
}