using CacheAsidePattern;
using CacheAside.Benchmarks;

const int productCount = 1000;
const int iterations = 3;

var directory = Path.Combine(
    Path.GetTempPath(),
    "cache-aside-benchmarks",
    Guid.NewGuid().ToString("N"));

Directory.CreateDirectory(directory);

var databasePath = Path.Combine(directory, "products.db");

try
{
    Console.WriteLine("CACHE-ASIDE PERFORMANCE BENCHMARK");
    Console.WriteLine(new string('=', 70));

    Console.WriteLine(
        $"Runtime: {Environment.Version}");

    Console.WriteLine(
        $"Logical processors: {Environment.ProcessorCount}");

    Console.WriteLine(
        $"Iterations per workload: {iterations}");

    Console.WriteLine(
        $"Timestamp (UTC): {DateTime.UtcNow:O}");

    // Seed the database outside measured execution.

    var repository =
        new SqliteProductRepository(databasePath);

    for (var i = 0; i < productCount; i++)
    {
        repository.Upsert(new Product(
            $"product-{i}",
            $"Product {i}",
            1000 + i));
    }

    var hotKeys = Enumerable.Range(0, 10)
        .Select(i => $"product-{i}")
        .ToArray();

    var workloads = new[]
    {
        new BenchmarkWorkload(
            "Cold cache",
            Enumerable.Range(0, 1000)
                .Select(i => $"product-{i}")
                .ToArray(),
            Array.Empty<string>()),

        new BenchmarkWorkload(
            "Warm cache",
            Enumerable.Range(0, 10000)
                .Select(i => hotKeys[i % hotKeys.Length])
                .ToArray(),
            hotKeys),

        new BenchmarkWorkload(
            "Missing keys",
            Enumerable.Range(0, 10000)
                .Select(i => $"missing-{i % 10}")
                .ToArray(),
            Array.Empty<string>()),

        new BenchmarkWorkload(
            "Mixed workload",
            Enumerable.Range(0, 10000)
                .Select(i => i % 10 == 0
                    ? $"missing-{(i / 10) % 10}"
                    : $"product-{(i / 10) % 100}")
                .ToArray(),
            Array.Empty<string>()),

        new BenchmarkWorkload(
            "Concurrent requests",
            Enumerable.Repeat("product-500", 1000)
                .ToArray(),
            Array.Empty<string>(),
            IsConcurrent: true)
    };

    var runner = new BenchmarkRunner(databasePath);

    // Initial runtime and database warmup.
    // Results from these runs are discarded.

    runner.Run(workloads[0], useCache: false);
    runner.Run(workloads[0], useCache: true);

    runner.Run(workloads[4], useCache: false);
    runner.Run(workloads[4], useCache: true);

    foreach (var workload in workloads)
    {
        Console.WriteLine();
        Console.WriteLine(new string('-', 70));
        Console.WriteLine($"WORKLOAD: {workload.Name}");
        Console.WriteLine($"Requests: {workload.Keys.Length:N0}");
        Console.WriteLine(new string('-', 70));

        for (var iteration = 1; iteration <= iterations; iteration++)
        {
            BenchmarkResult direct;
            BenchmarkResult cached;

            // Alternate execution order to reduce order bias.

            if (iteration % 2 == 1)
            {
                direct = runner.Run(workload, useCache: false);
                cached = runner.Run(workload, useCache: true);
            }
            else
            {
                cached = runner.Run(workload, useCache: true);
                direct = runner.Run(workload, useCache: false);
            }

            if (direct.FoundCount != cached.FoundCount)
            {
                throw new InvalidOperationException(
                    "Benchmark result mismatch.");
            }

            PrintResults(iteration, direct, cached);
        }
    }
}
finally
{
    if (Directory.Exists(directory))
    {
        Directory.Delete(directory, recursive: true);
    }
}

static void PrintResults(
    int iteration,
    BenchmarkResult direct,
    BenchmarkResult cached)
{
    var reduction = direct.DatabaseReads == 0
        ? 0
        : 1.0 -
          ((double)cached.DatabaseReads /
           direct.DatabaseReads);

    var speedup = cached.Duration.TotalSeconds > 0
        ? direct.Duration.TotalSeconds /
          cached.Duration.TotalSeconds
        : 0;

    Console.WriteLine($"\nIteration {iteration}");

    Console.WriteLine(
        $"{"Metric",-24} {"Direct SQLite",18} {"Cache-Aside",18}");

    Console.WriteLine(new string('-', 64));

    Console.WriteLine(
        $"{"Duration (ms)",-24} " +
        $"{direct.Duration.TotalMilliseconds,18:N3} " +
        $"{cached.Duration.TotalMilliseconds,18:N3}");

    Console.WriteLine(
        $"{"Requests/sec",-24} " +
        $"{direct.RequestsPerSecond,18:N0} " +
        $"{cached.RequestsPerSecond,18:N0}");

    Console.WriteLine(
        $"{"Database reads",-24} " +
        $"{direct.DatabaseReads,18:N0} " +
        $"{cached.DatabaseReads,18:N0}");

    Console.WriteLine(
        $"{"Successful lookups",-24} " +
        $"{direct.FoundCount,18:N0} " +
        $"{cached.FoundCount,18:N0}");

    Console.WriteLine(
        $"{"Cache hit ratio",-24} " +
        $"{"N/A",18} " +
        $"{cached.HitRatio.GetValueOrDefault(),18:P2}");

    Console.WriteLine(
        $"Database load reduction: {reduction:P2}");

    Console.WriteLine(
        $"Execution speedup: {speedup:N2}x");
}