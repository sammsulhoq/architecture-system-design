using BloomFilterDemo;

namespace BloomFilterDemo.Benchmarks;

internal static class SaturationBenchmark
{
    public static void Run()
    {
        Console.WriteLine("\n--- SATURATION BENCHMARK ---");

        const int capacity = 10000;
        const int absentCount = 20000;

        var utilizationLevels = new[]
        {
            0.5,
            1.0,
            2.0,
            5.0
        };

        Console.WriteLine($"Designed capacity: {capacity:N0}");
        Console.WriteLine("Target FPR       : 1%");
        Console.WriteLine($"Absent keys      : {absentCount:N0}");

        Console.WriteLine();

        Console.WriteLine(
            $"{"Capacity",-12}" +
            $"{"Inserted",12}" +
            $"{"Occupancy",12}" +
            $"{"Theoretical",14}" +
            $"{"Estimated",12}" +
            $"{"Observed",12}" +
            $"{"FN",8}");

        Console.WriteLine(new string('-', 82));

        foreach (var utilization in utilizationLevels)
        {
            var insertedCount =
                (int)(capacity * utilization);

            var filter = new BloomFilter(
                capacity, 0.01);

            for (var i = 0; i < insertedCount; i++)
            {
                filter.Add($"existing-{i}");
            }

            var falseNegatives = 0;

            for (var i = 0; i < insertedCount; i++)
            {
                if (!filter.MightContain($"existing-{i}"))
                {
                    falseNegatives++;
                }
            }

            var falsePositives = 0;

            for (var i = 0; i < absentCount; i++)
            {
                if (filter.MightContain($"absent-{i}"))
                {
                    falsePositives++;
                }
            }

            var statistics = filter.GetStatistics();

            var theoreticalProbability = Math.Pow(
                1 - Math.Exp(
                    -(double)filter.HashFunctionCount
                    * insertedCount / filter.BitCount),
                filter.HashFunctionCount);

            var observedProbability =
                (double)falsePositives / absentCount;

            Console.WriteLine(
                $"{utilization,-12:P0}" +
                $"{insertedCount,12:N0}" +
                $"{statistics.BitOccupancy,12:P2}" +
                $"{theoreticalProbability,14:P2}" +
                $"{statistics.EstimatedFalsePositiveProbability,12:P2}" +
                $"{observedProbability,12:P2}" +
                $"{falseNegatives,8:N0}");

            if (falseNegatives != 0)
            {
                throw new InvalidOperationException(
                    "False negative detected.");
            }
        }
    }
}