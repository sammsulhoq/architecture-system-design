namespace BloomFilterDemo;

internal sealed record BloomLookupStatistics(
    long RejectedRequests,
    long ForwardedRequests,
    long ForwardedMisses)
{
    public long TotalRequests =>
        RejectedRequests + ForwardedRequests;

    public double DatabaseAvoidanceRatio =>
        TotalRequests == 0
            ? 0
            : (double)RejectedRequests /
              TotalRequests;

    public double ObservedFalsePositiveRate =>
        RejectedRequests + ForwardedMisses == 0
            ? 0
            : (double)ForwardedMisses /
              (RejectedRequests + ForwardedMisses);
}