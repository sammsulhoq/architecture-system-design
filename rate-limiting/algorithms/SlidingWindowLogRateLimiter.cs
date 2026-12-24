namespace RateLimitingDemo;

internal sealed class SlidingWindowLogRateLimiter
    : IRateLimiter
{
    private readonly int _permitLimit;

    private readonly TimeSpan _window;

    private readonly TimeProvider _timeProvider;

    private readonly RateLimiterCoordinator _coordinator;

    private readonly Dictionary<string, Queue<long>> _partitions =
        new(StringComparer.Ordinal);

    public int PermitLimit => _permitLimit;

    public TimeSpan Window => _window;

    public int PartitionCount =>
        _coordinator.PartitionCount;

    public SlidingWindowLogRateLimiter(
        int permitLimit,
        TimeSpan window,
        TimeProvider? timeProvider = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(
            permitLimit);

        if (window <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(
                nameof(window));
        }

        _permitLimit = permitLimit;
        _window = window;
        _timeProvider = timeProvider ?? TimeProvider.System;

        _coordinator = new RateLimiterCoordinator(
            _timeProvider,
            _window.Ticks);
    }

    public RateLimitDecision TryAcquire(
        string partitionKey)
    {
        return _coordinator.Execute(
            partitionKey,
            TryAcquireCore);
    }

    public RateLimiterStatistics GetStatistics()
    {
        return _coordinator.GetStatistics();
    }

    public int RemoveInactivePartitions(
        TimeSpan minimumIdleTime)
    {
        return _coordinator.RemoveInactivePartitions(
            minimumIdleTime,
            _partitions.Remove);
    }

    private RateLimitDecision TryAcquireCore(
        string partitionKey)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(
            partitionKey);

        var currentTimestamp =
            _timeProvider.GetTimestamp();

        if (!_partitions.TryGetValue(
                partitionKey,
                out var requests))
        {
            requests = new Queue<long>();

            _partitions[partitionKey] = requests;
        }

        RemoveExpiredRequests(
            requests,
            currentTimestamp);

        if (requests.Count >= _permitLimit)
        {
            var oldestTimestamp =
                requests.Peek();

            var elapsed =
                _timeProvider.GetElapsedTime(
                    oldestTimestamp,
                    currentTimestamp);

            var retryAfter = _window - elapsed;

            return new RateLimitDecision(
                IsAllowed: false,
                RemainingPermits: 0,
                RetryAfter: retryAfter);
        }

        requests.Enqueue(currentTimestamp);

        return new RateLimitDecision(
            IsAllowed: true,
            RemainingPermits:
                _permitLimit - requests.Count,
            RetryAfter: null);
    }

    private void RemoveExpiredRequests(
        Queue<long> requests,
        long currentTimestamp)
    {
        while (requests.TryPeek(
                   out var oldestTimestamp))
        {
            var elapsed =
                _timeProvider.GetElapsedTime(
                    oldestTimestamp,
                    currentTimestamp);

            if (elapsed < _window)
            {
                break;
            }

            requests.Dequeue();
        }
    }
}