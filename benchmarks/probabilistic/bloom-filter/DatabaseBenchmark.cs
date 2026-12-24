using System.Diagnostics;
using BloomFilterDemo;

namespace BloomFilterDemo.Benchmarks;

internal static class DatabaseBenchmark
{
    private const int ExistingCount = 1000;
    private const int MissingCount = 10000;
    private const int Iterations = 3;

    public static void Run()
    {
        Console.WriteLine("\n--- DATABASE BENCHMARK ---");

        var directory = Path.Combine(
            Path.GetTempPath(),
            "bloom-filter-benchmark",
            Guid.NewGuid().ToString("N"));

        Directory.CreateDirectory(directory);

        var databasePath = Path.Combine(
            directory, "products.db");

        try
        {
            var repository =
                new SqliteProductRepository(databasePath);

            // Database seeding is excluded from measurement.

            for (var i = 0; i < ExistingCount; i++)
            {
                repository.Upsert(
                    new Product(
                        $"product-{i}",
                        $"Product {i}"));
            }

            var keys = new List<string>(
                ExistingCount + MissingCount);

            // Interleave existing and missing keys.

            for (var i = 0; i < MissingCount; i++)
            {
                if (i % 10 == 0)
                {
                    keys.Add($"product-{i / 10}");
                }

                keys.Add($"missing-{i}");
            }

            var lookupKeys = keys.ToArray();

            var warmupService =
                new BloomProtectedProductService(
                    repository, ExistingCount);

            repository.GetById("product-0");
            repository.GetById("missing-0");

            warmupService.GetProduct("product-0");
            warmupService.GetProduct("missing-0");

            Console.WriteLine(
                $"Existing requests : {ExistingCount:N0}");

            Console.WriteLine(
                $"Missing requests  : {MissingCount:N0}");

            Console.WriteLine(
                $"Total requests    : {lookupKeys.Length:N0}");

            for (var iteration = 1;
                 iteration <= Iterations;
                 iteration++)
            {
                var initializationTimer =
                    Stopwatch.StartNew();

                var service =
                    new BloomProtectedProductService(
                        repository, ExistingCount);

                initializationTimer.Stop();

                DatabaseResult direct;
                DatabaseResult protectedResult;

                if (iteration % 2 == 1)
                {
                    direct = Measure(
                        repository,
                        repository.GetById,
                        lookupKeys);

                    protectedResult = Measure(
                        repository,
                        service.GetProduct,
                        lookupKeys);
                }
                else
                {
                    protectedResult = Measure(
                        repository,
                        service.GetProduct,
                        lookupKeys);

                    direct = Measure(
                        repository,
                        repository.GetById,
                        lookupKeys);
                }

                if (direct.FoundCount != ExistingCount ||
                    protectedResult.FoundCount != ExistingCount)
                {
                    throw new InvalidOperationException(
                        "Database benchmark result mismatch.");
                }

                var statistics =
                    service.GetLookupStatistics();

                var reduction =
                    1.0 -
                    (double)protectedResult.DatabaseReads /
                    direct.DatabaseReads;

                var speedup =
                    protectedResult.Duration.TotalSeconds > 0
                    ? direct.Duration.TotalSeconds /
                      protectedResult.Duration.TotalSeconds
                    : 0;

                Console.WriteLine(
                    $"\nIteration {iteration}");

                Console.WriteLine(
                    $"Filter initialization: " +
                    $"{initializationTimer.Elapsed.TotalMilliseconds:N3} ms");

                PrintResult(
                    "Direct SQLite",
                    direct,
                    lookupKeys.Length);

                PrintResult(
                    "Bloom Filter",
                    protectedResult,
                    lookupKeys.Length);

                Console.WriteLine(
                    $"Database load reduction: {reduction:P2}");

                Console.WriteLine(
                    $"Execution speedup      : {speedup:N2}x");

                Console.WriteLine(
                    $"Observed FPR           : " +
                    $"{statistics.ObservedFalsePositiveRate:P2}");

                Console.WriteLine(
                    $"Rejected requests      : " +
                    $"{statistics.RejectedRequests:N0}");
            }
        }
        finally
        {
            if (Directory.Exists(directory))
            {
                Directory.Delete(
                    directory,
                    recursive: true);
            }
        }
    }

    private static DatabaseResult Measure(
        SqliteProductRepository repository,
        Func<string, Product?> lookup,
        string[] keys)
    {
        var readsBefore = repository.ReadCount;

        var foundCount = 0;

        var stopwatch = Stopwatch.StartNew();

        foreach (var key in keys)
        {
            if (lookup(key) is not null)
            {
                foundCount++;
            }
        }

        stopwatch.Stop();

        return new DatabaseResult(
            stopwatch.Elapsed,
            repository.ReadCount - readsBefore,
            foundCount);
    }

    private static void PrintResult(
        string name,
        DatabaseResult result,
        int requestCount)
    {
        var throughput =
            result.Duration.TotalSeconds > 0
            ? requestCount / result.Duration.TotalSeconds
            : 0;

        Console.WriteLine(
            $"{name,-15} | " +
            $"{result.Duration.TotalMilliseconds,10:N3} ms | " +
            $"{throughput,12:N0} req/sec | " +
            $"DB reads: {result.DatabaseReads:N0}");
    }

    private sealed record DatabaseResult(
        TimeSpan Duration,
        long DatabaseReads,
        int FoundCount);
}