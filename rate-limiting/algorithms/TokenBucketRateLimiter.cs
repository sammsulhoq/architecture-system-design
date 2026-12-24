namespace RateLimitingDemo;

internal sealed class TokenBucketRateLimiter
    : IRateLimiter
{
    private readonly int _capacity;

    private readonly int _refillTokens;

    private readonly TimeSpan _refillPeriod;

    private readonly TimeProvider _timeProvider;

    private readonly long _originTimestamp;

    private readonly Int128 _unitsPerToken;

    private readonly Int128 _maximumUnits;

    private readonly RateLimiterCoordinator _coordinator;

    private readonly Dictionary<string, BucketState> _partitions =
        new(StringComparer.Ordinal);

    public int Capacity => _capacity;

    public int RefillTokens => _refillTokens;

    public TimeSpan RefillPeriod => _refillPeriod;

    public double TokensPerSecond =>
        _refillTokens / _refillPeriod.TotalSeconds;

    public int PartitionCount =>
        _coordinator.PartitionCount;

    public TokenBucketRateLimiter(
        int capacity,
        int refillTokens,
        TimeSpan refillPeriod,
        TimeProvider? timeProvider = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(
            capacity);

        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(
            refillTokens);

        if (refillPeriod <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(
                nameof(refillPeriod));
        }

        _capacity = capacity;
        _refillTokens = refillTokens;
        _refillPeriod = refillPeriod;

        _timeProvider =
            timeProvider ?? TimeProvider.System;

        _originTimestamp =
            _timeProvider.GetTimestamp();

        // Represent fractional tokens using integer units.

        _unitsPerToken = refillPeriod.Ticks;

        _maximumUnits =
            (Int128)capacity * _unitsPerToken;

        // Inactive partitions can only be removed
        // after sufficient time for a complete refill.

        var fullRefillTicks = DivideCeiling(
            _maximumUnits,
            _refillTokens);

        _coordinator = new RateLimiterCoordinator(
            _timeProvider,
            fullRefillTicks);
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

        var currentElapsedTicks =
            _timeProvider.GetElapsedTime(
                _originTimestamp,
                currentTimestamp).Ticks;

        if (!_partitions.TryGetValue(
                partitionKey,
                out var state))
        {
            // Every new partition starts with a full bucket.

            state = new BucketState(
                AvailableUnits: _maximumUnits,
                LastRefillTicks: currentElapsedTicks);
        }

        state = Refill(
            state,
            currentElapsedTicks);

        if (state.AvailableUnits < _unitsPerToken)
        {
            _partitions[partitionKey] = state;

            var requiredUnits =
                _unitsPerToken - state.AvailableUnits;

            var retryTicks = DivideCeiling(
                requiredUnits,
                _refillTokens);

            return new RateLimitDecision(
                IsAllowed: false,
                RemainingPermits: 0,
                RetryAfter: TimeSpan.FromTicks(
                    (long)retryTicks));
        }

        state = state with
        {
            AvailableUnits =
                state.AvailableUnits - _unitsPerToken
        };

        _partitions[partitionKey] = state;

        var remainingPermits =
            (int)(state.AvailableUnits / _unitsPerToken);

        return new RateLimitDecision(
            IsAllowed: true,
            RemainingPermits: remainingPermits,
            RetryAfter: null);
    }

    private BucketState Refill(
        BucketState state,
        long currentElapsedTicks)
    {
        var elapsedTicks =
            currentElapsedTicks - state.LastRefillTicks;

        if (elapsedTicks <= 0)
        {
            return state;
        }

        var replenishedUnits =
            (Int128)elapsedTicks * _refillTokens;

        var availableUnits =
            state.AvailableUnits + replenishedUnits;

        if (availableUnits > _maximumUnits)
        {
            availableUnits = _maximumUnits;
        }

        return new BucketState(
            AvailableUnits: availableUnits,
            LastRefillTicks: currentElapsedTicks);
    }

    private static Int128 DivideCeiling(
        Int128 numerator,
        Int128 denominator)
    {
        return numerator / denominator +
            (numerator % denominator == 0 ? 0 : 1);
    }

    private readonly record struct BucketState(
        Int128 AvailableUnits,
        long LastRefillTicks);
}