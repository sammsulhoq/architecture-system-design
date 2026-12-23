using System.Diagnostics;
using CacheAsidePattern;

namespace CacheAside.Benchmarks;

internal sealed class BenchmarkRunner
{
    private readonly string _databasePath;

    private readonly int _parallelism =
        Math.Min(8, Math.Max(2, Environment.ProcessorCount));

    public BenchmarkRunner(string databasePath)
    {
        _databasePath = databasePath;
    }

    public BenchmarkResult Run(
        BenchmarkWorkload workload,
        bool useCache)
    {
        var repository =
            new SqliteProductRepository(_databasePath);

        // Long TTLs isolate lookup performance from expiration.
        var service = new ProductService(
            repository,
            positiveTtl: TimeSpan.FromHours(1),
            negativeTtl: TimeSpan.FromHours(1));

        Func<string, Product?> getProduct = useCache
            ? service.GetProduct
            : repository.GetById;

        // Warmup is deliberately excluded from measurement.
        foreach (var key in workload.WarmupKeys)
        {
            getProduct(key);
        }

        var readsBefore = repository.ReadCount;
        var statisticsBefore = service.GetStatistics();

        long foundCount = 0;

        var stopwatch = Stopwatch.StartNew();

        if (workload.IsConcurrent)
        {
            Parallel.ForEach(
                workload.Keys,
                new ParallelOptions
                {
                    MaxDegreeOfParallelism = _parallelism
                },
                key =>
                {
                    if (getProduct(key) is not null)
                    {
                        Interlocked.Increment(ref foundCount);
                    }
                });
        }
        else
        {
            foreach (var key in workload.Keys)
            {
                if (getProduct(key) is not null)
                {
                    foundCount++;
                }
            }
        }

        stopwatch.Stop();

        var databaseReads =
            repository.ReadCount - readsBefore;

        double? hitRatio = null;

        if (useCache)
        {
            var statisticsAfter =
                service.GetStatistics();

            var hits =
                statisticsAfter.Hits -
                statisticsBefore.Hits;

            var negativeHits =
                statisticsAfter.NegativeHits -
                statisticsBefore.NegativeHits;

            hitRatio =
                (double)(hits + negativeHits) /
                workload.Keys.Length;
        }

        return new BenchmarkResult(
            workload.Keys.Length,
            stopwatch.Elapsed,
            databaseReads,
            foundCount,
            hitRatio);
    }
}