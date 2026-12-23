
using System.Diagnostics;

namespace ConsistentHashingCache;

internal static class ConsistentHashingBenchmark
{
    private const int KeyCount = 100_000;
    private const int Iterations = 5;
    private const int VirtualNodes = 100;

    public static void Run()
    {
        string[] keys = Enumerable.Range(0, KeyCount)
            .Select(i => $"benchmark-key-{i}")
            .ToArray();

        string[] initialNodes =
            ["Node-A", "Node-B", "Node-C"];

        string[] expandedNodes =
            ["Node-A", "Node-B", "Node-C", "Node-D"];

        string[] reducedNodes =
            ["Node-A", "Node-C", "Node-D"];

        var ring = new ConsistentHashRing<CacheNode>(
            node => node.Name,
            VirtualNodes);

        foreach (string name in initialNodes)
        {
            ring.AddNode(new CacheNode(name));
        }

        var modulo = new ModuloHashRouter(initialNodes);

        Console.WriteLine("CONSISTENT HASHING BENCHMARK");
        Console.WriteLine("============================");
        Console.WriteLine($"Keys: {KeyCount:N0}");
        Console.WriteLine($"Virtual nodes per physical node: {VirtualNodes}");
        Console.WriteLine($".NET runtime: {Environment.Version}");
        Console.WriteLine($"OS: {Environment.OSVersion}");
        Console.WriteLine($"Logical processors: {Environment.ProcessorCount}");

        // Initial allocation
        var moduloBefore = CaptureRouting(keys, modulo.GetNode);
        var consistentBefore = CaptureRouting(
            keys, key => ring.GetNode(key).Name);

        PrintDistribution(
            "Modulo: initial distribution",
            moduloBefore);

        PrintDistribution(
            "Consistent: initial distribution",
            consistentBefore);

        // Node addition
        modulo = new ModuloHashRouter(expandedNodes);
        ring.AddNode(new CacheNode("Node-D"));

        var moduloExpanded = CaptureRouting(keys, modulo.GetNode);
        var consistentExpanded = CaptureRouting(
            keys, key => ring.GetNode(key).Name);

        PrintDistribution(
            "Modulo: expanded distribution",
            moduloExpanded);

        PrintDistribution(
            "Consistent: expanded distribution",
            consistentExpanded);

        PrintRemapping(
            "ADDING NODE-D (3 -> 4 NODES)",
            moduloBefore,
            moduloExpanded,
            consistentBefore,
            consistentExpanded);

        // Node removal
        modulo = new ModuloHashRouter(reducedNodes);
        ring.RemoveNode(new CacheNode("Node-B"));

        var moduloReduced = CaptureRouting(keys, modulo.GetNode);
        var consistentReduced = CaptureRouting(
            keys, key => ring.GetNode(key).Name);

        PrintRemapping(
            "REMOVING NODE-B (4 -> 3 NODES)",
            moduloExpanded,
            moduloReduced,
            consistentExpanded,
            consistentReduced);

        PrintDistribution(
            "Modulo: final distribution",
            moduloReduced);

        PrintDistribution(
            "Consistent: final distribution",
            consistentReduced);

        // Routing-only lookup benchmark
        Console.WriteLine("\nLOOKUP PERFORMANCE");
        Console.WriteLine("------------------");

        CompareLookupPerformance(
            keys,
            modulo.GetNode,
            key => ring.GetNode(key).Name);
    }

    private static string[] CaptureRouting(
        string[] keys,
        Func<string, string> router)
    {
        return keys.Select(router).ToArray();
    }

    private static void PrintDistribution(
        string title,
        string[] assignments)
    {
        var distribution = assignments
            .GroupBy(node => node)
            .OrderBy(group => group.Key)
            .ToDictionary(
                group => group.Key,
                group => group.Count());

        Console.WriteLine($"\n{title}");
        Console.WriteLine(new string('-', 45));

        foreach (var entry in distribution)
        {
            double percentage =
                entry.Value * 100.0 / assignments.Length;

            Console.WriteLine(
                $"{entry.Key}: {entry.Value:N0} ({percentage:F2}%)");
        }

        double mean = distribution.Values.Average();

        double variance = distribution.Values.Average(
            count => Math.Pow(count - mean, 2));

        double coefficientOfVariation =
            Math.Sqrt(variance) / mean * 100;

        Console.WriteLine(
            $"Distribution variation (CV): {coefficientOfVariation:F2}%");
    }

    private static void PrintRemapping(
        string title,
        string[] moduloBefore,
        string[] moduloAfter,
        string[] consistentBefore,
        string[] consistentAfter)
    {
        int moduloMoved = CountRemapped(
            moduloBefore, moduloAfter);

        int consistentMoved = CountRemapped(
            consistentBefore, consistentAfter);

        Console.WriteLine($"\n{title}");
        Console.WriteLine(new string('-', 45));

        Console.WriteLine(
            $"Modulo hashing: {moduloMoved:N0} keys " +
            $"({moduloMoved * 100.0 / KeyCount:F2}%)");

        Console.WriteLine(
            $"Consistent hashing: {consistentMoved:N0} keys " +
            $"({consistentMoved * 100.0 / KeyCount:F2}%)");

        if (moduloMoved > 0)
        {
            double reduction =
                (moduloMoved - consistentMoved) *
                100.0 / moduloMoved;

            Console.WriteLine(
                $"Relative remapping reduction: {reduction:F2}%");
        }
    }

    private static int CountRemapped(
        string[] before,
        string[] after)
    {
        return before.Zip(after)
            .Count(pair => pair.First != pair.Second);
    }

    private static void CompareLookupPerformance(
        string[] keys,
        Func<string, string> modulo,
        Func<string, string> consistent)
    {
        // Warm-up both implementations.
        MeasureLookup(keys, modulo);
        MeasureLookup(keys, consistent);

        var moduloTimes = new List<double>();
        var consistentTimes = new List<double>();

        // Alternate execution order to reduce ordering bias.
        for (int i = 0; i < Iterations; i++)
        {
            if (i % 2 == 0)
            {
                moduloTimes.Add(MeasureLookup(keys, modulo));
                consistentTimes.Add(MeasureLookup(keys, consistent));
            }
            else
            {
                consistentTimes.Add(MeasureLookup(keys, consistent));
                moduloTimes.Add(MeasureLookup(keys, modulo));
            }
        }

        PrintTiming("Modulo hashing", moduloTimes, keys.Length);
        PrintTiming("Consistent hashing", consistentTimes, keys.Length);
    }

    private static double MeasureLookup(
        string[] keys,
        Func<string, string> router)
    {
        long checksum = 0;

        var stopwatch = Stopwatch.StartNew();

        foreach (string key in keys)
        {
            string node = router(key);
            checksum += node[^1];
        }

        stopwatch.Stop();

        GC.KeepAlive(checksum);

        return stopwatch.Elapsed.TotalMilliseconds;
    }

    private static void PrintTiming(
        string name,
        List<double> measurements,
        int operations)
    {
        measurements.Sort();

        double medianMs =
            measurements[measurements.Count / 2];

        double operationsPerSecond =
            operations / (medianMs / 1000.0);

        Console.WriteLine($"\n{name}");
        Console.WriteLine($"Median duration: {medianMs:F2} ms");

        Console.WriteLine(
            $"Throughput: {operationsPerSecond:N0} lookups/sec");

        Console.WriteLine(
            $"Min/Max: {measurements.First():F2} / " +
            $"{measurements.Last():F2} ms");
    }
}
