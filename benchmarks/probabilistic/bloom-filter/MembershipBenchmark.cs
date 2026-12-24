using System.Diagnostics;
using BloomFilterDemo;

namespace BloomFilterDemo.Benchmarks;

internal static class MembershipBenchmark
{
    private const int ItemCount = 50000;
    private const int Iterations = 3;

    public static void Run()
    {
        Console.WriteLine("\n--- MEMBERSHIP BENCHMARK ---");

        var existingKeys = Enumerable.Range(0, ItemCount)
            .Select(i => $"product-{i}")
            .ToArray();

        var missingKeys = Enumerable.Range(0, ItemCount)
            .Select(i => $"missing-{i}")
            .ToArray();

        var lookupKeys = new string[ItemCount * 2];

        for (var i = 0; i < ItemCount; i++)
        {
            lookupKeys[i * 2] = existingKeys[i];
            lookupKeys[i * 2 + 1] = missingKeys[i];
        }

        var hashSet = new HashSet<string>(
            existingKeys,
            StringComparer.Ordinal);

        var filter = BuildFilter(existingKeys);

        // Verify that all existing keys are recognized.

        if (existingKeys.Any(key =>
                !filter.MightContain(key)))
        {
            throw new InvalidOperationException(
                "False negative detected.");
        }

        // Warm up both implementations.

        MeasureLookups(hashSet.Contains, lookupKeys);
        MeasureLookups(filter.MightContain, lookupKeys);

        Console.WriteLine($"Inserted keys : {ItemCount:N0}");
        Console.WriteLine($"Lookup count  : {lookupKeys.Length:N0}");
        Console.WriteLine("Workload      : 50% present, 50% absent");

        for (var iteration = 1;
             iteration <= Iterations;
             iteration++)
        {
            (TimeSpan Duration, int Matches) exactResult;
            (TimeSpan Duration, int Matches) bloomResult;

            if (iteration % 2 == 1)
            {
                exactResult = MeasureLookups(
                    hashSet.Contains, lookupKeys);

                bloomResult = MeasureLookups(
                    filter.MightContain, lookupKeys);
            }
            else
            {
                bloomResult = MeasureLookups(
                    filter.MightContain, lookupKeys);

                exactResult = MeasureLookups(
                    hashSet.Contains, lookupKeys);
            }

            var falsePositives =
                bloomResult.Matches - exactResult.Matches;

            Console.WriteLine($"\nIteration {iteration}");

            PrintResult(
                "HashSet",
                exactResult.Duration,
                exactResult.Matches,
                lookupKeys.Length);

            PrintResult(
                "Bloom Filter",
                bloomResult.Duration,
                bloomResult.Matches,
                lookupKeys.Length);

            Console.WriteLine(
                $"False positives: {falsePositives:N0}");

            Console.WriteLine(
                $"Observed FPR   : " +
                $"{(double)falsePositives / ItemCount:P2}");
        }

        Console.WriteLine("\n--- MEMORY COMPARISON ---");

        const int copies = 12;

        var hashSetMemory = EstimateRetainedMemory(
            () => new HashSet<string>(
                existingKeys,
                StringComparer.Ordinal),
            copies);

        var bloomMemory = EstimateRetainedMemory(
            () => BuildFilter(existingKeys),
            copies);

        Console.WriteLine(
            $"HashSet estimated retained bytes : " +
            $"{hashSetMemory:N0}");

        Console.WriteLine(
            $"Bloom estimated retained bytes   : " +
            $"{bloomMemory:N0}");

        Console.WriteLine(
            $"Bloom theoretical bit storage    : " +
            $"{filter.EstimatedStorageBytes:N0}");

        if (hashSetMemory > 0)
        {
            var reduction =
                1.0 - ((double)bloomMemory / hashSetMemory);

            Console.WriteLine(
                $"Estimated memory reduction       : " +
                $"{reduction:P2}");
        }

        GC.KeepAlive(existingKeys);
        GC.KeepAlive(hashSet);
        GC.KeepAlive(filter);
    }

    private static BloomFilter BuildFilter(string[] keys)
    {
        var filter = new BloomFilter(keys.Length, 0.01);

        foreach (var key in keys)
        {
            filter.Add(key);
        }

        return filter;
    }

    private static (TimeSpan Duration, int Matches)
        MeasureLookups(
            Func<string, bool> lookup,
            string[] keys)
    {
        var matches = 0;

        var stopwatch = Stopwatch.StartNew();

        foreach (var key in keys)
        {
            if (lookup(key))
            {
                matches++;
            }
        }

        stopwatch.Stop();

        return (stopwatch.Elapsed, matches);
    }

    private static long EstimateRetainedMemory(
        Func<object> factory,
        int copies)
    {
        var instances = new object[copies];

        var memoryBefore = GC.GetTotalMemory(
            forceFullCollection: true);

        for (var i = 0; i < copies; i++)
        {
            instances[i] = factory();
        }

        var memoryAfter = GC.GetTotalMemory(
            forceFullCollection: true);

        GC.KeepAlive(instances);

        return Math.Max(
            0, (memoryAfter - memoryBefore) / copies);
    }

    private static void PrintResult(
        string name,
        TimeSpan duration,
        int matches,
        int requestCount)
    {
        var throughput = duration.TotalSeconds > 0
            ? requestCount / duration.TotalSeconds
            : 0;

        Console.WriteLine(
            $"{name,-15} | " +
            $"{duration.TotalMilliseconds,10:N3} ms | " +
            $"{throughput,12:N0} lookups/sec | " +
            $"Matches: {matches:N0}");
    }
}