namespace RateLimitingDemo.Benchmarks;

internal sealed record RequestBatch(
    TimeSpan AdvanceTime,
    string[] ClientKeys,
    bool IsConcurrent = false);

internal sealed record BenchmarkWorkload(
    string Name,
    RequestBatch[] Batches)
{
    public int TotalRequests =>
        Batches.Sum(batch => batch.ClientKeys.Length);

    public TimeSpan SimulatedDuration =>
        TimeSpan.FromTicks(
            Batches.Sum(batch => batch.AdvanceTime.Ticks));
}