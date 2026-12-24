using BloomFilterDemo;

Console.WriteLine("BLOOM FILTER DEMONSTRATION");
Console.WriteLine(new string('=', 55));

var filter = new BloomFilter(
    expectedItemCount: 1000,
    falsePositiveProbability: 0.01);

Console.WriteLine(
    $"Expected capacity  : {filter.ExpectedItemCount:N0}");

Console.WriteLine(
    $"Target probability : " +
    $"{filter.TargetFalsePositiveProbability:P2}");

Console.WriteLine(
    $"Bit-array size     : {filter.BitCount:N0}");

Console.WriteLine(
    $"Hash probes        : {filter.HashFunctionCount}");

Console.WriteLine(
    $"Estimated storage  : " +
    $"{filter.EstimatedStorageBytes:N0} bytes");

Console.WriteLine("\n--- Validation ---");

// An empty filter cannot contain an item.

AssertCondition(
    !filter.MightContain("product-0"),
    "Empty filter rejects membership");

// Insert known keys.

for (var i = 0; i < 1000; i++)
{
    filter.Add($"product-{i}");
}

// Verify that no inserted key is incorrectly rejected.

var falseNegatives = 0;

for (var i = 0; i < 1000; i++)
{
    if (!filter.MightContain($"product-{i}"))
    {
        falseNegatives++;
    }
}

AssertCondition(
    falseNegatives == 0,
    "All inserted elements are recognized");

// Duplicate insertion should preserve membership.

filter.Add("product-0");
filter.Add("product-0");

AssertCondition(
    filter.MightContain("product-0"),
    "Duplicate insertion preserves membership");

// Measure false positives using known absent keys.

const int absentKeyCount = 10000;

var falsePositives = 0;

for (var i = 0; i < absentKeyCount; i++)
{
    if (filter.MightContain($"missing-{i}"))
    {
        falsePositives++;
    }
}

var observedProbability =
    (double)falsePositives / absentKeyCount;

Console.WriteLine("\n--- Membership Statistics ---");

Console.WriteLine($"Inserted elements : {1000:N0}");
Console.WriteLine($"Absent keys tested: {absentKeyCount:N0}");
Console.WriteLine($"False negatives   : {falseNegatives}");
Console.WriteLine($"False positives   : {falsePositives}");

Console.WriteLine(
    $"Target rate       : " +
    $"{filter.TargetFalsePositiveProbability:P2}");

Console.WriteLine(
    $"Observed rate     : {observedProbability:P2}");

Console.WriteLine("\n--- Filter Health ---");

var statistics = filter.GetStatistics();

PrintStatistics(statistics);

AssertCondition(
    statistics.InsertionAttempts == 1002,
    "Insertion attempts include duplicate insertions");

AssertCondition(
    statistics.SetBitCount + statistics.UnsetBitCount
        == filter.BitCount,
    "Bit occupancy counters are consistent");

AssertCondition(
    statistics.EstimatedFalsePositiveProbability
        >= 0 &&
    statistics.EstimatedFalsePositiveProbability
        <= 1,
    "Estimated probability is valid");

Console.WriteLine("\n--- Concurrent Insertion ---");

const int concurrentItemCount = 10000;

var concurrentFilter = new BloomFilter(
    expectedItemCount: concurrentItemCount,
    falsePositiveProbability: 0.01);

Parallel.For(0, concurrentItemCount, index =>
{
    concurrentFilter.Add($"concurrent-{index}");
});

var concurrentFalseNegatives = 0;

Parallel.For(0, concurrentItemCount, index =>
{
    if (!concurrentFilter.MightContain(
            $"concurrent-{index}"))
    {
        Interlocked.Increment(
            ref concurrentFalseNegatives);
    }
});

var concurrentStatistics =
    concurrentFilter.GetStatistics();

AssertCondition(
    concurrentFalseNegatives == 0,
    "All concurrently inserted elements are recognized");

AssertCondition(
    concurrentStatistics.InsertionAttempts
        == concurrentItemCount,
    "Concurrent insertion count is correct");

// Compare against a sequentially populated filter.

var sequentialFilter = new BloomFilter(
    concurrentItemCount, 0.01);

for (var i = 0; i < concurrentItemCount; i++)
{
    sequentialFilter.Add($"concurrent-{i}");
}

AssertCondition(
    sequentialFilter.GetStatistics().SetBitCount
        == concurrentStatistics.SetBitCount,
    "Sequential and concurrent bit counts match");

PrintStatistics(concurrentStatistics);

Console.WriteLine("\n--- Capacity Overflow ---");

var overloadedFilter = new BloomFilter(
    expectedItemCount: 1000,
    falsePositiveProbability: 0.01);

for (var i = 0; i < 5000; i++)
{
    overloadedFilter.Add($"overflow-{i}");
}

var overloadedStatistics =
    overloadedFilter.GetStatistics();

PrintStatistics(overloadedStatistics);

AssertCondition(
    overloadedStatistics.IsAboveTargetProbability,
    "Overloaded filter exceeds target probability");

CachePenetrationDemo.Run();

Console.WriteLine("\nAll validations passed.");

static void AssertCondition(
    bool condition,
    string message)
{
    if (!condition)
    {
        throw new InvalidOperationException(message);
    }

    Console.WriteLine($"PASS: {message}");
}

static void PrintStatistics(
    BloomFilterStatistics statistics)
{
    Console.WriteLine(
        $"Expected capacity       : " +
        $"{statistics.ExpectedItemCount:N0}");

    Console.WriteLine(
        $"Insertion attempts      : " +
        $"{statistics.InsertionAttempts:N0}");

    Console.WriteLine(
        $"Set bits                : " +
        $"{statistics.SetBitCount:N0}");

    Console.WriteLine(
        $"Unset bits              : " +
        $"{statistics.UnsetBitCount:N0}");

    Console.WriteLine(
        $"Bit occupancy           : " +
        $"{statistics.BitOccupancy:P2}");

    Console.WriteLine(
        $"Estimated distinct items: " +
        $"{statistics.EstimatedDistinctItemCount:N0}");

    Console.WriteLine(
        $"Capacity utilization    : " +
        $"{statistics.EstimatedCapacityUtilization:P2}");

    Console.WriteLine(
        $"Estimated false positives: " +
        $"{statistics.EstimatedFalsePositiveProbability:P2}");

    Console.WriteLine(
        $"Target probability      : " +
        $"{statistics.TargetFalsePositiveProbability:P2}");

    Console.WriteLine(
        $"Above target probability: " +
        $"{statistics.IsAboveTargetProbability}");

    Console.WriteLine(
        $"Fully saturated         : " +
        $"{statistics.IsFullySaturated}");
}