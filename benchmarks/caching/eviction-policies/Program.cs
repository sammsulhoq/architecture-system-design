
using System.Diagnostics;

using Fifo = LruCaching.FifoCache<int, int>;
using Lru = LruCaching.LruCache<int, int>;
using Lfu = LfuCaching.LfuCache<int, int>;

const int capacity = 100;
const int requestCount = 100_000;
const int iterations = 5;
const int seed = 42;

Console.WriteLine("CACHE EVICTION STRATEGIES BENCHMARK");
Console.WriteLine("===================================");

Console.WriteLine($"Cache capacity: {capacity}");
Console.WriteLine($"Requests per workload: {requestCount:N0}");
Console.WriteLine($"Measured iterations: {iterations}");
Console.WriteLine($"Random seed: {seed}");
Console.WriteLine($".NET runtime: {Environment.Version}");
Console.WriteLine($"OS: {Environment.OSVersion}");
Console.WriteLine(
    $"Logical processors: {Environment.ProcessorCount}");

var workloads = new Dictionary<string, int[]>
{
    ["Working Set Fits"] = Enumerable
        .Range(0, requestCount)
        .Select(i => i % 80)
        .ToArray(),

    ["Hot-Cold Traffic"] = CreateHotColdTraffic(),

    ["Uniform Random"] = CreateUniformRandom(),

    ["Sequential Scan"] = Enumerable
        .Range(0, requestCount)
        .Select(i => i % 1_000)
        .ToArray(),

    ["Changing Hotspot"] = Enumerable
        .Range(0, requestCount)
        .Select(i => i < requestCount / 2
            ? i % 100
            : 100 + i % 100)
        .ToArray()
};

var strategies = new[]
{
    "FIFO",
    "LRU",
    "LFU"
};

foreach (var workload in workloads)
{
    Console.WriteLine($"\n{workload.Key.ToUpperInvariant()}");
    Console.WriteLine(new string('-', 60));

    var results = strategies.ToDictionary(
        strategy => strategy,
        _ => new List<BenchmarkResult>());

    // Warm-up runs.
    foreach (string strategy in strategies)
    {
        RunStrategy(strategy, workload.Value);
    }

    // Rotate execution order to reduce systematic timing bias.
    for (int i = 0; i < iterations; i++)
    {
        for (int j = 0; j < strategies.Length; j++)
        {
            string strategy =
                strategies[(i + j) % strategies.Length];

            results[strategy].Add(
                RunStrategy(strategy, workload.Value));
        }
    }

    foreach (string strategy in strategies)
    {
        PrintResults(strategy, results[strategy]);
    }
}

int[] CreateHotColdTraffic()
{
    var random = new Random(seed);

    return Enumerable.Range(0, requestCount)
        .Select(i => random.NextDouble() < 0.8
            ? random.Next(0, 50)
            : 50 + i)
        .ToArray();
}

int[] CreateUniformRandom()
{
    var random = new Random(seed);

    return Enumerable.Range(0, requestCount)
        .Select(_ => random.Next(0, 1_000))
        .ToArray();
}

BenchmarkResult RunStrategy(
    string strategy,
    int[] requests)
{
    switch (strategy)
    {
        case "FIFO":
            {
                var cache = new Fifo(capacity);

                return Measure(
                    requests,
                    cache.TryGet,
                    key => cache.Put(key, key),
                    () => cache.Evictions);
            }

        case "LRU":
            {
                var cache = new Lru(capacity);

                return Measure(
                    requests,
                    key => cache.TryGet(key, out _),
                    key => cache.Put(key, key),
                    () => cache.GetStatistics().Evictions);
            }

        case "LFU":
            {
                var cache = new Lfu(capacity);

                return Measure(
                    requests,
                    key => cache.TryGet(key, out _),
                    key => cache.Put(key, key),
                    () => cache.GetStatistics().Evictions);
            }

        default:
            throw new ArgumentException(
                $"Unknown eviction policy: {strategy}");
    }
}

static BenchmarkResult Measure(
    int[] requests,
    Func<int, bool> tryGet,
    Action<int> put,
    Func<long> getEvictions)
{
    long firstHalfHits = 0;
    long secondHalfHits = 0;
    long misses = 0;

    int midpoint = requests.Length / 2;

    var stopwatch = Stopwatch.StartNew();

    for (int i = 0; i < requests.Length; i++)
    {
        int key = requests[i];

        if (tryGet(key))
        {
            if (i < midpoint)
                firstHalfHits++;
            else
                secondHalfHits++;
        }
        else
        {
            misses++;

            // Simulate population after a cache miss.
            put(key);
        }
    }

    stopwatch.Stop();

    return new BenchmarkResult(
        firstHalfHits,
        secondHalfHits,
        misses,
        getEvictions(),
        stopwatch.Elapsed.TotalMilliseconds);
}

void PrintResults(
    string strategy,
    List<BenchmarkResult> results)
{
    var median = results
        .OrderBy(result => result.ElapsedMilliseconds)
        .ElementAt(results.Count / 2);

    double throughput =
        requestCount /
        (median.ElapsedMilliseconds / 1000.0);

    Console.WriteLine($"\n{strategy}");
    Console.WriteLine($"Hits: {median.Hits:N0}");
    Console.WriteLine($"Misses: {median.Misses:N0}");
    Console.WriteLine($"Hit ratio: {median.HitRatio:P2}");
    Console.WriteLine($"Evictions: {median.Evictions:N0}");

    Console.WriteLine(
        $"First-half hit ratio: " +
        $"{(double)median.FirstHalfHits / (requestCount / 2):P2}");

    Console.WriteLine(
        $"Second-half hit ratio: " +
        $"{(double)median.SecondHalfHits / (requestCount / 2):P2}");

    Console.WriteLine(
        $"Median duration: {median.ElapsedMilliseconds:F2} ms");

    Console.WriteLine(
        $"Throughput: {throughput:N0} requests/sec");

    Console.WriteLine(
        $"Min/Max duration: " +
        $"{results.Min(r => r.ElapsedMilliseconds):F2} / " +
        $"{results.Max(r => r.ElapsedMilliseconds):F2} ms");
}

internal readonly record struct BenchmarkResult(
    long FirstHalfHits,
    long SecondHalfHits,
    long Misses,
    long Evictions,
    double ElapsedMilliseconds)
{
    public long Hits => FirstHalfHits + SecondHalfHits;

    public double HitRatio =>
        (double)Hits / (Hits + Misses);
}
