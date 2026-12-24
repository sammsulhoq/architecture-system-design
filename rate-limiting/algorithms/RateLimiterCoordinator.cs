namespace RateLimitingDemo;

internal sealed class RateLimiterCoordinator
{
    private readonly object _syncRoot = new();

    private readonly TimeProvider _timeProvider;

    private readonly Int128 _safeRetentionTicks;

    private readonly Dictionary<string, long> _lastActivity =
        new(StringComparer.Ordinal);

    private long _allowedRequests;

    private long _rejectedRequests;

    private long _evictedPartitions;

    public RateLimiterCoordinator(
        TimeProvider timeProvider,
        Int128 safeRetentionTicks)
    {
        ArgumentNullException.ThrowIfNull(timeProvider);

        if (safeRetentionTicks <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(safeRetentionTicks));
        }

        _timeProvider = timeProvider;
        _safeRetentionTicks = safeRetentionTicks;
    }

    public int PartitionCount
    {
        get
        {
            lock (_syncRoot)
            {
                return _lastActivity.Count;
            }
        }
    }

    public RateLimitDecision Execute(
        string partitionKey,
        Func<string, RateLimitDecision> acquire)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(
            partitionKey);

        ArgumentNullException.ThrowIfNull(acquire);

        lock (_syncRoot)
        {
            var decision = acquire(partitionKey);

            _lastActivity[partitionKey] =
                _timeProvider.GetTimestamp();

            if (decision.IsAllowed)
            {
                _allowedRequests++;
            }
            else
            {
                _rejectedRequests++;
            }

            return decision;
        }
    }

    public int RemoveInactivePartitions(
        TimeSpan minimumIdleTime,
        Func<string, bool> removePartition)
    {
        if (minimumIdleTime <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(
                nameof(minimumIdleTime));
        }

        ArgumentNullException.ThrowIfNull(
            removePartition);

        lock (_syncRoot)
        {
            var currentTimestamp =
                _timeProvider.GetTimestamp();

            var removableKeys = new List<string>();

            foreach (var entry in _lastActivity)
            {
                var elapsed =
                    _timeProvider.GetElapsedTime(
                        entry.Value,
                        currentTimestamp);

                if (elapsed >= minimumIdleTime &&
                    (Int128)elapsed.Ticks >
                        _safeRetentionTicks)
                {
                    removableKeys.Add(entry.Key);
                }
            }

            var removedCount = 0;

            foreach (var key in removableKeys)
            {
                if (removePartition(key))
                {
                    _lastActivity.Remove(key);

                    _evictedPartitions++;

                    removedCount++;
                }
            }

            return removedCount;
        }
    }

    public RateLimiterStatistics GetStatistics()
    {
        lock (_syncRoot)
        {
            return new RateLimiterStatistics(
                _allowedRequests,
                _rejectedRequests,
                _evictedPartitions,
                _lastActivity.Count);
        }
    }
}