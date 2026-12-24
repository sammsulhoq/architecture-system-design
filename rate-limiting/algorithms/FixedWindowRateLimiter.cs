namespace RateLimitingDemo;

internal sealed class FixedWindowRateLimiter
    : IRateLimiter
{
    private readonly int _permitLimit;

    private readonly TimeSpan _window;

    private readonly TimeProvider _timeProvider;

    private readonly long _originTimestamp;

    private readonly RateLimiterCoordinator _coordinator;

    private readonly Dictionary<string, WindowState> _partitions =
        new(StringComparer.Ordinal);

    public int PermitLimit => _permitLimit;

    public TimeSpan Window => _window;

    public int PartitionCount =>
        _coordinator.PartitionCount;

    public FixedWindowRateLimiter(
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

        _originTimestamp =
            _timeProvider.GetTimestamp();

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

        var elapsed = _timeProvider.GetElapsedTime(
            _originTimestamp,
            currentTimestamp);

        var currentWindow =
            elapsed.Ticks / _window.Ticks;

        var ticksWithinWindow =
            elapsed.Ticks % _window.Ticks;

        if (!_partitions.TryGetValue(
                partitionKey,
                out var state) ||
            state.WindowIndex != currentWindow)
        {
            state = new WindowState(
                currentWindow,
                0);
        }

        if (state.RequestCount >= _permitLimit)
        {
            var retryAfter = TimeSpan.FromTicks(
                _window.Ticks - ticksWithinWindow);

            return new RateLimitDecision(
                IsAllowed: false,
                RemainingPermits: 0,
                RetryAfter: retryAfter);
        }

        state = state with
        {
            RequestCount = state.RequestCount + 1
        };

        _partitions[partitionKey] = state;

        return new RateLimitDecision(
            IsAllowed: true,
            RemainingPermits:
                _permitLimit - state.RequestCount,
            RetryAfter: null);
    }

    private readonly record struct WindowState(
        long WindowIndex,
        int RequestCount);
}