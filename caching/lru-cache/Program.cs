
using LruCaching;

if (args.Contains("--benchmark", StringComparer.Ordinal))
{
    CacheBenchmark.Run();
    return;
}

var cache = new LruCache<string, string>(capacity: 3);

Console.WriteLine("LRU CACHE SIMULATION");
Console.WriteLine("====================");
Console.WriteLine($"Capacity: {cache.Capacity}");

cache.Put("A", "Apple");
cache.Put("B", "Banana");
cache.Put("C", "Cherry");

PrintState("Initial population", cache);

// Access A to mark it as recently used.
AssertCondition(
    cache.TryGet("A", out var value) && value == "Apple",
    "GET A returns Apple");

PrintState("After accessing A", cache);

// B should now be the least recently used entry.
cache.Put("D", "Dragon Fruit");

PrintState("After inserting D", cache);

AssertCondition(
    !cache.TryGet("B", out _),
    "Least recently used entry B was evicted");

AssertCondition(
    cache.Count == 3,
    "Cache capacity is maintained");

// Update an existing entry.
cache.Put("C", "Coconut");

AssertCondition(
    cache.TryGet("C", out var updated) && updated == "Coconut",
    "Existing entry updated successfully");

PrintState("After updating C", cache);

// Explicit removal.
AssertCondition(
    cache.Remove("D"),
    "Entry D removed successfully");

AssertCondition(
    !cache.TryGet("D", out _),
    "Removed entry is no longer accessible");

PrintState("After removing D", cache);

// Clear the cache.
cache.Clear();

AssertCondition(
    cache.Count == 0,
    "Cache cleared successfully");

// Validate null/default values with TryGet.
var nullableCache = new LruCache<string, string?>(1);

nullableCache.Put("nullable", null);

AssertCondition(
    nullableCache.TryGet("nullable", out var nullValue)
    && nullValue is null,
    "Cached null value distinguished from cache miss");


var statistics = cache.GetStatistics();

Console.WriteLine("\nCACHE STATISTICS");
Console.WriteLine("================");

Console.WriteLine($"Hits: {statistics.Hits}");
Console.WriteLine($"Misses: {statistics.Misses}");
Console.WriteLine($"Total requests: {statistics.TotalRequests}");
Console.WriteLine($"Hit ratio: {statistics.HitRatio:P2}");
Console.WriteLine($"Miss ratio: {statistics.MissRatio:P2}");

Console.WriteLine($"Insertions: {statistics.Insertions}");
Console.WriteLine($"Updates: {statistics.Updates}");
Console.WriteLine($"Total writes: {statistics.TotalWrites}");
Console.WriteLine($"Evictions: {statistics.Evictions}");
Console.WriteLine($"Explicit removals: {statistics.Removals}");
Console.WriteLine($"Removal misses: {statistics.RemovalMisses}");
Console.WriteLine($"Clear operations: {statistics.ClearOperations}");
Console.WriteLine($"Cleared entries: {statistics.ClearedEntries}");

Console.WriteLine($"Capacity: {statistics.Capacity}");
Console.WriteLine($"Current entries: {statistics.Count}");
Console.WriteLine($"Utilization: {statistics.Utilization:P2}");

AssertCondition(
    statistics.Hits == 2,
    "Cache hit count is correct");

AssertCondition(
    statistics.Misses == 2,
    "Cache miss count is correct");

AssertCondition(
    statistics.Evictions == 1,
    "Cache eviction count is correct");

AssertCondition(
    statistics.Insertions == 4 &&
    statistics.Updates == 1,
    "Write statistics are correct");

AssertCondition(
    statistics.Removals == 1 &&
    statistics.ClearedEntries == 2,
    "Removal statistics are correct");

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
    LruCache<string, string> cache)
{
    Console.WriteLine($"\n{title}");
    Console.WriteLine($"Count: {cache.Count}/{cache.Capacity}");

    Console.WriteLine(
        $"MRU -> LRU: {string.Join(" -> ", cache.GetRecencyOrder())}");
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
