namespace RateLimitingDemo;

internal sealed class SlidingWindowCounterRateLimiter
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

    public SlidingWindowCounterRateLimiter(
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
            (Int128)_window.Ticks * 2);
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

        var elapsed =
            _timeProvider.GetElapsedTime(
                _originTimestamp,
                currentTimestamp);

        var windowTicks = _window.Ticks;

        var currentWindow =
            elapsed.Ticks / windowTicks;

        var elapsedWindowTicks =
            elapsed.Ticks % windowTicks;

        var remainingWindowTicks =
            windowTicks - elapsedWindowTicks;

        if (!_partitions.TryGetValue(
                partitionKey,
                out var state))
        {
            state = new WindowState(
                currentWindow,
                PreviousCount: 0,
                CurrentCount: 0);
        }
        else if (state.WindowIndex != currentWindow)
        {
            state = RotateWindow(
                state,
                currentWindow);
        }

        // Use scaled integer arithmetic to avoid
        // floating-point boundary errors.

        var estimatedUsage =
            (Int128)state.CurrentCount * windowTicks +
            (Int128)state.PreviousCount *
                remainingWindowTicks;

        var budget =
            (Int128)_permitLimit * windowTicks;

        var requestCost =
            (Int128)windowTicks;

        if (estimatedUsage + requestCost > budget)
        {
            _partitions[partitionKey] = state;

            var retryAfter = CalculateRetryAfter(
                state,
                estimatedUsage,
                remainingWindowTicks);

            return new RateLimitDecision(
                IsAllowed: false,
                RemainingPermits: 0,
                RetryAfter: retryAfter);
        }

        state = state with
        {
            CurrentCount = state.CurrentCount + 1
        };

        _partitions[partitionKey] = state;

        var remainingBudget =
            budget - estimatedUsage - requestCost;

        var remainingPermits =
            (int)(remainingBudget / windowTicks);

        return new RateLimitDecision(
            IsAllowed: true,
            RemainingPermits: remainingPermits,
            RetryAfter: null);
    }

    private static WindowState RotateWindow(
        WindowState state,
        long currentWindow)
    {
        if (currentWindow - state.WindowIndex == 1)
        {
            return new WindowState(
                currentWindow,
                PreviousCount: state.CurrentCount,
                CurrentCount: 0);
        }

        // Two or more windows have elapsed.
        // Older counters no longer contribute.

        return new WindowState(
            currentWindow,
            PreviousCount: 0,
            CurrentCount: 0);
    }

    private TimeSpan CalculateRetryAfter(
        WindowState state,
        Int128 estimatedUsage,
        long remainingWindowTicks)
    {
        var windowTicks = _window.Ticks;

        Int128 retryTicks;

        if (state.CurrentCount >= _permitLimit)
        {
            // Wait until the next window and then
            // allow sufficient weighted counter decay.

            var additionalTicks = DivideCeiling(
                windowTicks,
                state.CurrentCount);

            retryTicks =
                (Int128)remainingWindowTicks +
                additionalTicks;
        }
        else
        {
            // Calculate the decay required to
            // accommodate one additional request.

            var requiredUsage =
                (Int128)(_permitLimit - 1) *
                windowTicks;

            var excessUsage =
                estimatedUsage - requiredUsage;

            retryTicks = DivideCeiling(
                excessUsage,
                state.PreviousCount);
        }

        if (retryTicks > TimeSpan.MaxValue.Ticks)
        {
            return TimeSpan.MaxValue;
        }

        return TimeSpan.FromTicks(
            (long)retryTicks);
    }

    private static Int128 DivideCeiling(
        Int128 numerator,
        Int128 denominator)
    {
        return numerator / denominator +
            (numerator % denominator == 0 ? 0 : 1);
    }

    private readonly record struct WindowState(
        long WindowIndex,
        int PreviousCount,
        int CurrentCount);
}