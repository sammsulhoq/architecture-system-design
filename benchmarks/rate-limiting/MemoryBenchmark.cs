using RateLimitingDemo;

namespace RateLimitingDemo.Benchmarks;

internal static class MemoryBenchmark
{
    private const int ClientCount = 2000;

    private const int Copies = 5;

    public static void Run()
    {
        Console.WriteLine();
        Console.WriteLine(new string('=', 90));
        Console.WriteLine("RETAINED MEMORY BENCHMARK");
        Console.WriteLine(new string('=', 90));

        var clientKeys = Enumerable.Range(0, ClientCount)
            .Select(i => $"memory-client-{i}")
            .ToArray();

        Console.WriteLine(
            $"Client partitions per instance: {ClientCount:N0}");

        Console.WriteLine(
            $"Requests per client: " +
            $"{RateLimiterBenchmarkFactory.PermitLimit:N0}");

        Console.WriteLine(
            $"Retained copies: {Copies}");

        Console.WriteLine();

        Console.WriteLine(
            $"{"Algorithm",-26}" +
            $"{"Total KiB",15}" +
            $"{"Bytes/client",18}");

        Console.WriteLine(new string('-', 59));

        foreach (var algorithm in
                 RateLimiterBenchmarkFactory.Algorithms)
        {
            // Warm up construction and quota operations.

            PopulateLimiter(
                algorithm,
                new[] { "warmup-client" });

            var estimatedBytes =
                MeasureRetainedMemory(
                    algorithm,
                    clientKeys);

            var bytesPerClient =
                (double)estimatedBytes / ClientCount;

            Console.WriteLine(
                $"{algorithm,-26}" +
                $"{estimatedBytes / 1024.0,15:N2}" +
                $"{bytesPerClient,18:N2}");
        }

        GC.KeepAlive(clientKeys);
    }

    private static IRateLimiter PopulateLimiter(
        string algorithm,
        string[] clientKeys)
    {
        var clock = new ManualTimeProvider();

        var limiter =
            RateLimiterBenchmarkFactory.Create(
                algorithm, clock);

        foreach (var clientKey in clientKeys)
        {
            for (var i = 0;
                 i < RateLimiterBenchmarkFactory.PermitLimit;
                 i++)
            {
                limiter.TryAcquire(clientKey);
            }
        }

        var statistics =
            limiter.GetStatistics();

        var expectedRequests =
            (long)clientKeys.Length *
            RateLimiterBenchmarkFactory.PermitLimit;

        if (statistics.AllowedRequests !=
                expectedRequests ||
            statistics.RejectedRequests != 0)
        {
            throw new InvalidOperationException(
                "Memory benchmark population failed.");
        }

        return limiter;
    }

    private static long MeasureRetainedMemory(
        string algorithm,
        string[] clientKeys)
    {
        var instances = new IRateLimiter[Copies];

        var before = GC.GetTotalMemory(
            forceFullCollection: true);

        for (var i = 0; i < Copies; i++)
        {
            instances[i] =
                PopulateLimiter(
                    algorithm,
                    clientKeys);
        }

        var after = GC.GetTotalMemory(
            forceFullCollection: true);

        GC.KeepAlive(instances);
        GC.KeepAlive(clientKeys);

        return Math.Max(
            0,
            (after - before) / Copies);
    }
}