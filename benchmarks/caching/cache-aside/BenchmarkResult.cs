namespace CacheAside.Benchmarks;

internal sealed record BenchmarkResult(
    int RequestCount,
    TimeSpan Duration,
    long DatabaseReads,
    long FoundCount,
    double? HitRatio)
{
    public double RequestsPerSecond =>
        Duration.TotalSeconds > 0
            ? RequestCount / Duration.TotalSeconds
            : 0;
}