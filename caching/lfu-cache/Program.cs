
using LfuCaching;

var cache = new LfuCache<string, string>(capacity: 3);

Console.WriteLine("LFU CACHE SIMULATION");
Console.WriteLine("====================");
Console.WriteLine($"Capacity: {cache.Capacity}");

cache.Put("A", "Apple");
cache.Put("B", "Banana");
cache.Put("C", "Cherry");

PrintState("Initial population", cache);

// A has frequency 3.
cache.TryGet("A", out _);
cache.TryGet("A", out _);

// B has frequency 2.
cache.TryGet("B", out _);

PrintState("After accessing A twice and B once", cache);

// C has the lowest frequency and should be evicted.
cache.Put("D", "Dragon Fruit");

AssertCondition(
    !cache.TryGet("C", out _),
    "Lowest frequency entry C was evicted");

AssertCondition(
    cache.Count == 3,
    "Cache capacity is maintained");

PrintState("After inserting D", cache);

// B and D now have equal frequencies.
// B was accessed less recently than D.
cache.TryGet("D", out _);

cache.Put("E", "Elderberry");

AssertCondition(
    !cache.TryGet("B", out _),
    "LRU tie-break correctly evicted B");

PrintState("After inserting E", cache);

// Updating E increases its frequency.
cache.Put("E", "Updated Elderberry");

AssertCondition(
    cache.TryGet("E", out var updated)
    && updated == "Updated Elderberry",
    "Existing value updated successfully");

AssertCondition(
    cache.Count == 3,
    "Update does not increase cache size");

// Explicit removal.
AssertCondition(
    cache.Remove("D"),
    "Entry D removed successfully");

PrintState("After removing D", cache);

var beforeClear = cache.GetStatistics();

Console.WriteLine("\nFREQUENCY DISTRIBUTION");
Console.WriteLine("======================");
Console.WriteLine(
    $"Frequency buckets: {beforeClear.FrequencyBucketCount}");
Console.WriteLine(
    $"Minimum frequency: {beforeClear.MinimumFrequency}");
Console.WriteLine(
    $"Maximum frequency: {beforeClear.MaximumFrequency}");
Console.WriteLine(
    $"Frequency promotions: {beforeClear.FrequencyPromotions}");

cache.Clear();

AssertCondition(
    cache.Count == 0,
    "Cache cleared successfully");

// Verify nullable values.
var nullableCache = new LfuCache<string, string?>(1);

nullableCache.Put("nullable", null);

AssertCondition(
    nullableCache.TryGet("nullable", out var value)
    && value is null,
    "Cached null distinguished from cache miss");


var statistics = cache.GetStatistics();

Console.WriteLine("\nCACHE STATISTICS");
Console.WriteLine("================");

Console.WriteLine($"Hits: {statistics.Hits}");
Console.WriteLine($"Misses: {statistics.Misses}");
Console.WriteLine($"Total requests: {statistics.TotalRequests}");
Console.WriteLine($"Hit ratio: {statistics.HitRatio:P2}");

Console.WriteLine($"Insertions: {statistics.Insertions}");
Console.WriteLine($"Updates: {statistics.Updates}");
Console.WriteLine($"Evictions: {statistics.Evictions}");
Console.WriteLine($"Removals: {statistics.Removals}");
Console.WriteLine($"Cleared entries: {statistics.ClearedEntries}");

Console.WriteLine(
    $"Frequency promotions: {statistics.FrequencyPromotions}");

Console.WriteLine(
    $"Frequency buckets: {statistics.FrequencyBucketCount}");

Console.WriteLine(
    $"Minimum frequency: {statistics.MinimumFrequency?.ToString() ?? "N/A"}");

Console.WriteLine(
    $"Maximum frequency: {statistics.MaximumFrequency?.ToString() ?? "N/A"}");

Console.WriteLine($"Current entries: {statistics.Count}");
Console.WriteLine($"Utilization: {statistics.Utilization:P2}");

AssertCondition(
    statistics.Hits == 5 &&
    statistics.Misses == 2,
    "Lookup statistics are correct");

AssertCondition(
    statistics.FrequencyPromotions == 6,
    "Frequency promotion count is correct");

AssertCondition(
    statistics.Insertions == 5 &&
    statistics.Updates == 1,
    "Write statistics are correct");

AssertCondition(
    statistics.Evictions == 2,
    "Eviction count is correct");

AssertCondition(
    statistics.FrequencyBucketCount == 0 &&
    statistics.MinimumFrequency is null &&
    statistics.MaximumFrequency is null,
    "Frequency metadata is cleared correctly");

AssertCondition(
    statistics.Count ==
        statistics.Insertions -
        statistics.Evictions -
        statistics.Removals -
        statistics.ClearedEntries,
    "Cache entry accounting invariant is maintained");

Console.WriteLine("\nAll validations passed.");

static void PrintState(
    string title,
    LfuCache<string, string> cache)
{
    Console.WriteLine($"\n{title}");
    Console.WriteLine($"Count: {cache.Count}/{cache.Capacity}");

    var entries = cache.GetEvictionOrder()
        .Select(entry =>
            $"{entry.Key}(frequency={entry.Frequency})");

    Console.WriteLine(
        $"Eviction order: {string.Join(" -> ", entries)}");
}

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
