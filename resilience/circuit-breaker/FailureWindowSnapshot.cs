namespace CircuitBreakerDemo;

internal sealed record FailureWindowSnapshot(
    int TotalRequests,
    int FailedRequests)
{
    public decimal FailureRatio =>
        TotalRequests == 0 ? 0 : (decimal)FailedRequests / TotalRequests;
}
