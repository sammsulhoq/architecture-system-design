namespace CircuitBreakerDemo;

internal sealed record CircuitBreakerStatistics(
    CircuitState State,
    long StartedOperations,
    long SuccessfulOperations,
    long FailedOperations,
    long IgnoredOperations,
    long RejectedOpen,
    long RejectedHalfOpen,
    long InFlight,
    long OpenTransitions,
    long HalfOpenTransitions,
    long CloseTransitions,
    long StaleCompletions,
    long ClassifierErrors,
    int ConsecutiveFailures,
    int RecoverySuccesses)
{
    public long RejectedOperations => RejectedOpen + RejectedHalfOpen;
    public long TotalRequests => StartedOperations + RejectedOperations;
    public long CompletedOperations =>
        SuccessfulOperations + FailedOperations + IgnoredOperations;
    public double RejectionRatio => TotalRequests == 0
        ? 0 : (double)RejectedOperations / TotalRequests;
}
