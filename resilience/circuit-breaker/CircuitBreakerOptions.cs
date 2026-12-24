namespace CircuitBreakerDemo;

internal sealed record CircuitBreakerOptions
{
    public FailureDetectionMode FailureDetectionMode { get; init; } =
        FailureDetectionMode.ConsecutiveFailures;
    public int FailureThreshold { get; init; } = 3;
    public TimeSpan OpenDuration { get; init; } = TimeSpan.FromSeconds(10);
    public int RecoverySuccessThreshold { get; init; } = 1;
    public TimeSpan SamplingWindow { get; init; } = TimeSpan.FromSeconds(30);
    public int MinimumThroughput { get; init; } = 10;
    public decimal FailureRatioThreshold { get; init; } = 0.5m;

    // Caller cancellation is always neutral. Other exceptions can be
    // classified by the application. The default ignores cancellations.
    public Func<Exception, bool> ShouldHandleException { get; init; } =
        static exception => exception is not OperationCanceledException;

    public void Validate()
    {
        if (!Enum.IsDefined(FailureDetectionMode))
            throw new ArgumentOutOfRangeException(nameof(FailureDetectionMode));

        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(FailureThreshold);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(RecoverySuccessThreshold);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(MinimumThroughput);
        ArgumentNullException.ThrowIfNull(ShouldHandleException);

        if (OpenDuration <= TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(OpenDuration));

        if (SamplingWindow <= TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(SamplingWindow));

        if (FailureRatioThreshold <= 0 || FailureRatioThreshold > 1)
            throw new ArgumentOutOfRangeException(nameof(FailureRatioThreshold));
    }
}
