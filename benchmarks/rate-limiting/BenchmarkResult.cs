namespace RateLimitingDemo.Benchmarks;

internal sealed record BenchmarkResult(
    string Algorithm,
    string Workload,
    TimeSpan Duration,
    long Allowed,
    long Rejected,
    int Partitions)
{
    public long TotalRequests =>
        Allowed + Rejected;

    public double RequestsPerSecond =>
        Duration.TotalSeconds > 0
            ? TotalRequests / Duration.TotalSeconds
            : 0;

    public double AcceptanceRatio =>
        TotalRequests == 0
            ? 0
            : (double)Allowed / TotalRequests;
}