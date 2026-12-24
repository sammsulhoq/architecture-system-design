namespace CircuitBreakerDemo;

internal sealed class CircuitOpenException : Exception
{
    public TimeSpan RetryAfter { get; }
    public CircuitState RejectedState { get; }

    public CircuitOpenException(TimeSpan retryAfter)
        : this(CircuitState.Open, retryAfter)
    {
    }

    public CircuitOpenException(CircuitState rejectedState, TimeSpan retryAfter)
        : base(rejectedState == CircuitState.HalfOpen
            ? "Circuit is Half-Open and a recovery probe is already in progress."
            : $"Circuit is open. Retry after {retryAfter.TotalSeconds:N3} seconds.")
    {
        RejectedState = rejectedState;
        RetryAfter = retryAfter;
    }
}
