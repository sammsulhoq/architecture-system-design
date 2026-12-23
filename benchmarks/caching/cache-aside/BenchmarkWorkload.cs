namespace CacheAside.Benchmarks;

internal sealed record BenchmarkWorkload(
    string Name,
    string[] Keys,
    string[] WarmupKeys,
    bool IsConcurrent = false);