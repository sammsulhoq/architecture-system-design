using System.Diagnostics;
using RateLimitingDemo;

namespace RateLimitingDemo.Benchmarks;

internal static class WorkloadBenchmark
{
    private const int Iterations = 3;

    private static readonly int Parallelism =
        Math.Min(
            8,
            Math.Max(2, Environment.ProcessorCount));

    public static void Run()
    {
        var workloads =
            WorkloadGenerator.CreateAll();

        var algorithms =
            RateLimiterBenchmarkFactory.Algorithms;

        Console.WriteLine(
            $"\nMeasured iterations: {Iterations}");

        Console.WriteLine(
            $"Maximum parallelism: {Parallelism}");

        // Discard initial warmup results.

        foreach (var algorithm in algorithms)
        {
            Measure(algorithm, workloads[0]);
            Measure(algorithm, workloads[4]);
        }

        foreach (var workload in workloads)
        {
            Console.WriteLine();
            Console.WriteLine(new string('=', 90));
            Console.WriteLine($"WORKLOAD: {workload.Name}");
            Console.WriteLine(new string('=', 90));

            Console.WriteLine(
                $"Total requests      : " +
                $"{workload.TotalRequests:N0}");

            Console.WriteLine(
                $"Simulated duration  : " +
                $"{workload.SimulatedDuration.TotalSeconds:N2}s");

            var results =
                new Dictionary<string, List<BenchmarkResult>>();

            foreach (var algorithm in algorithms)
            {
                results[algorithm] =
                    new List<BenchmarkResult>();
            }

            for (var iteration = 0;
                 iteration < Iterations;
                 iteration++)
            {
                // Rotate algorithm execution order to
                // reduce systematic measurement bias.

                for (var index = 0;
                     index < algorithms.Count;
                     index++)
                {
                    var algorithm =
                        algorithms[
                            (index + iteration) %
                            algorithms.Count];

                    var result =
                        Measure(algorithm, workload);

                    results[algorithm].Add(result);
                }
            }

            Console.WriteLine();

            Console.WriteLine(
                $"{"Algorithm",-25}" +
                $"{"Median ms",12}" +
                $"{"Req/sec",15}" +
                $"{"Allowed",12}" +
                $"{"Rejected",12}" +
                $"{"Accept %",12}");

            Console.WriteLine(new string('-', 88));

            foreach (var algorithm in algorithms)
            {
                var measurements = results[algorithm];

                ValidateResultConsistency(measurements);

                var median = measurements
                    .OrderBy(result => result.Duration)
                    .ElementAt(Iterations / 2);

                PrintResult(median);

                Console.WriteLine(
                    $"  Iterations (ms): " +
                    string.Join(
                        ", ",
                        measurements.Select(result =>
                            result.Duration.TotalMilliseconds
                                .ToString("N3"))));
            }
        }
    }

    private static BenchmarkResult Measure(
        string algorithm,
        BenchmarkWorkload workload)
    {
        var clock = new ManualTimeProvider();

        var limiter =
            RateLimiterBenchmarkFactory.Create(
                algorithm, clock);

        var stopwatch = Stopwatch.StartNew();

        foreach (var batch in workload.Batches)
        {
            clock.Advance(batch.AdvanceTime);

            if (batch.IsConcurrent)
            {
                Parallel.ForEach(
                    batch.ClientKeys,
                    new ParallelOptions
                    {
                        MaxDegreeOfParallelism = Parallelism
                    },
                    key =>
                    {
                        limiter.TryAcquire(key);
                    });
            }
            else
            {
                foreach (var key in batch.ClientKeys)
                {
                    limiter.TryAcquire(key);
                }
            }
        }

        stopwatch.Stop();

        var statistics = limiter.GetStatistics();

        if (statistics.TotalRequests !=
            workload.TotalRequests)
        {
            throw new InvalidOperationException(
                $"Request count mismatch for {algorithm}.");
        }

        return new BenchmarkResult(
            algorithm,
            workload.Name,
            stopwatch.Elapsed,
            statistics.AllowedRequests,
            statistics.RejectedRequests,
            statistics.ActivePartitions);
    }

    private static void ValidateResultConsistency(
        IReadOnlyList<BenchmarkResult> results)
    {
        var first = results[0];

        foreach (var result in results)
        {
            if (result.Allowed != first.Allowed ||
                result.Rejected != first.Rejected ||
                result.Partitions != first.Partitions)
            {
                throw new InvalidOperationException(
                    $"Inconsistent benchmark results for " +
                    $"{result.Algorithm}.");
            }
        }
    }

    private static void PrintResult(
        BenchmarkResult result)
    {
        Console.WriteLine(
            $"{result.Algorithm,-25}" +
            $"{result.Duration.TotalMilliseconds,12:N3}" +
            $"{result.RequestsPerSecond,15:N0}" +
            $"{result.Allowed,12:N0}" +
            $"{result.Rejected,12:N0}" +
            $"{result.AcceptanceRatio,12:P2}");

        Console.WriteLine(
            $"  Active partitions: {result.Partitions:N0}");
    }
}