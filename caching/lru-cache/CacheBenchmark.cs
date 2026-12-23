
using System.Diagnostics;

namespace LruCaching;

internal static class CacheBenchmark
{
    private const int Capacity = 100;
    private const int RequestCount = 100_000;
    private const int Iterations = 5;
    private const int Seed = 42;

    private readonly record struct BenchmarkResult(
        long Hits,
        long Misses,
        long Evictions,
        double ElapsedMilliseconds)
    {
        public double HitRatio =>
            (double)Hits / (Hits + Misses);
    }

    public static void Run()
    {
        Console.WriteLine("LRU VS FIFO CACHE BENCHMARK");
        Console.WriteLine("===========================");

        Console.WriteLine($"Cache capacity: {Capacity}");
        Console.WriteLine($"Requests per workload: {RequestCount:N0}");
        Console.WriteLine($"Measured iterations: {Iterations}");
        Console.WriteLine($"Random seed: {Seed}");
        Console.WriteLine($".NET runtime: {Environment.Version}");
        Console.WriteLine($"OS: {Environment.OSVersion}");
        Console.WriteLine(
            $"Logical processors: {Environment.ProcessorCount}");

        var workloads = new Dictionary<string, int[]>
        {
            ["Working Set Fits"] = CreateWorkingSet(),
            ["Hot-Cold Traffic"] = CreateHotColdTraffic(),
            ["Uniform Random"] = CreateUniformRandom(),
            ["Sequential Scan"] = CreateSequentialScan()
        };

        foreach (var workload in workloads)
        {
            RunWorkload(workload.Key, workload.Value);
        }
    }

    private static int[] CreateWorkingSet()
    {
        return Enumerable.Range(0, RequestCount)
            .Select(i => i % 80)
            .ToArray();
    }

    private static int[] CreateHotColdTraffic()
    {
        var random = new Random(Seed);

        return Enumerable.Range(0, RequestCount)
            .Select(i => random.NextDouble() < 0.8
                ? random.Next(0, 50)
                : 50 + i)
            .ToArray();
    }

    private static int[] CreateUniformRandom()
    {
        var random = new Random(Seed);

        return Enumerable.Range(0, RequestCount)
            .Select(_ => random.Next(0, 1_000))
            .ToArray();
    }

    private static int[] CreateSequentialScan()
    {
        return Enumerable.Range(0, RequestCount)
            .Select(i => i % 1_000)
            .ToArray();
    }

    private static void RunWorkload(
        string name,
        int[] requests)
    {
        Console.WriteLine($"\n{name.ToUpperInvariant()}");
        Console.WriteLine(new string('-', 45));

        // Warm up both implementations.
        BenchmarkLru(requests);
        BenchmarkFifo(requests);

        var lruResults = new List<BenchmarkResult>();
        var fifoResults = new List<BenchmarkResult>();

        // Alternate execution order to reduce ordering bias.
        for (int i = 0; i < Iterations; i++)
        {
            if (i % 2 == 0)
            {
                lruResults.Add(BenchmarkLru(requests));
                fifoResults.Add(BenchmarkFifo(requests));
            }
            else
            {
                fifoResults.Add(BenchmarkFifo(requests));
                lruResults.Add(BenchmarkLru(requests));
            }
        }

        PrintResults("LRU", lruResults);
        PrintResults("FIFO", fifoResults);

        double improvement =
            (lruResults[0].HitRatio - fifoResults[0].HitRatio) * 100;

        Console.WriteLine(
            $"\nLRU hit ratio difference: " +
            $"{improvement:F2} percentage points");
    }

    private static BenchmarkResult BenchmarkLru(
        int[] requests)
    {
        var cache = new LruCache<int, int>(Capacity);

        return Measure(
            requests,
            key => cache.TryGet(key, out _),
            key => cache.Put(key, key),
            () => cache.GetStatistics().Evictions);
    }

    private static BenchmarkResult BenchmarkFifo(
        int[] requests)
    {
        var cache = new FifoCache<int, int>(Capacity);

        return Measure(
            requests,
            cache.TryGet,
            key => cache.Put(key, key),
            () => cache.Evictions);
    }

    private static BenchmarkResult Measure(
        int[] requests,
        Func<int, bool> tryGet,
        Action<int> put,
        Func<long> getEvictions)
    {
        long hits = 0;
        long misses = 0;

        var stopwatch = Stopwatch.StartNew();

        foreach (int key in requests)
        {
            if (tryGet(key))
            {
                hits++;
            }
            else
            {
                misses++;

                // Simulate cache-aside population after a miss.
                put(key);
            }
        }

        stopwatch.Stop();

        return new BenchmarkResult(
            hits,
            misses,
            getEvictions(),
            stopwatch.Elapsed.TotalMilliseconds);
    }

    private static void PrintResults(
        string name,
        List<BenchmarkResult> results)
    {
        var medianResult = results
            .OrderBy(result => result.ElapsedMilliseconds)
            .ElementAt(results.Count / 2);

        double throughput =
            RequestCount /
            (medianResult.ElapsedMilliseconds / 1000.0);

        Console.WriteLine($"\n{name}");
        Console.WriteLine($"Hits: {medianResult.Hits:N0}");
        Console.WriteLine($"Misses: {medianResult.Misses:N0}");
        Console.WriteLine($"Hit ratio: {medianResult.HitRatio:P2}");
        Console.WriteLine($"Evictions: {medianResult.Evictions:N0}");

        Console.WriteLine(
            $"Median duration: " +
            $"{medianResult.ElapsedMilliseconds:F2} ms");

        Console.WriteLine(
            $"Throughput: {throughput:N0} requests/sec");

        Console.WriteLine(
            $"Min/Max duration: " +
            $"{results.Min(r => r.ElapsedMilliseconds):F2} / " +
            $"{results.Max(r => r.ElapsedMilliseconds):F2} ms");
    }
}
