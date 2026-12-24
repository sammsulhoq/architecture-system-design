namespace RateLimitingDemo.Benchmarks;

internal static class WorkloadGenerator
{
    public static BenchmarkWorkload[] CreateAll()
    {
        return new[]
        {
            CreateSteadyTraffic(),
            CreateSuddenBurst(),
            CreateBoundaryBurst(),
            CreateHighCardinality(),
            CreateConcurrentSingleClient(),
            CreateConcurrentMultiClient()
        };
    }

    private static BenchmarkWorkload CreateSteadyTraffic()
    {
        // Ten requests per second over approximately
        // 100 seconds of simulated time.

        var batches = Enumerable.Range(0, 1000)
            .Select(i => new RequestBatch(
                i == 0
                    ? TimeSpan.Zero
                    : TimeSpan.FromMilliseconds(100),
                new[] { "steady-client" }))
            .ToArray();

        return new BenchmarkWorkload(
            "Steady traffic",
            batches);
    }

    private static BenchmarkWorkload CreateSuddenBurst()
    {
        return new BenchmarkWorkload(
            "Sudden burst",
            new[]
            {
                new RequestBatch(
                    TimeSpan.Zero,
                    Enumerable.Repeat(
                        "burst-client", 500).ToArray()),

                new RequestBatch(
                    TimeSpan.FromSeconds(2),
                    Enumerable.Repeat(
                        "burst-client", 100).ToArray()),

                new RequestBatch(
                    TimeSpan.FromSeconds(8),
                    Enumerable.Repeat(
                        "burst-client", 100).ToArray())
            });
    }

    private static BenchmarkWorkload CreateBoundaryBurst()
    {
        return new BenchmarkWorkload(
            "Boundary burst",
            new[]
            {
                new RequestBatch(
                    TimeSpan.FromMilliseconds(9900),
                    Enumerable.Repeat(
                        "boundary-client", 100).ToArray()),

                new RequestBatch(
                    TimeSpan.FromMilliseconds(100),
                    Enumerable.Repeat(
                        "boundary-client", 100).ToArray())
            });
    }

    private static BenchmarkWorkload CreateHighCardinality()
    {
        const int clients = 20000;
        const int requestsPerClient = 5;

        var keys = Enumerable.Range(0, clients)
            .SelectMany(i => Enumerable.Repeat(
                $"client-{i}",
                requestsPerClient))
            .ToArray();

        return new BenchmarkWorkload(
            "High client cardinality",
            new[]
            {
                new RequestBatch(
                    TimeSpan.Zero,
                    keys)
            });
    }

    private static BenchmarkWorkload
        CreateConcurrentSingleClient()
    {
        return new BenchmarkWorkload(
            "Concurrent single-client traffic",
            new[]
            {
                new RequestBatch(
                    TimeSpan.Zero,
                    Enumerable.Repeat(
                        "shared-client", 100000).ToArray(),
                    IsConcurrent: true)
            });
    }

    private static BenchmarkWorkload
        CreateConcurrentMultiClient()
    {
        const int clients = 1000;
        const int requestsPerClient = 200;

        var keys = Enumerable.Range(
                0, clients * requestsPerClient)
            .Select(i => $"client-{i % clients}")
            .ToArray();

        return new BenchmarkWorkload(
            "Concurrent multi-client traffic",
            new[]
            {
                new RequestBatch(
                    TimeSpan.Zero,
                    keys,
                    IsConcurrent: true)
            });
    }
}