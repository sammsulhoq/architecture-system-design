
using ConsistentHashingCache;

if (args.Contains("--benchmark", StringComparer.Ordinal))
{
    ConsistentHashingBenchmark.Run();
    return;
}

const int keyCount = 10_000;

using var cache = new DistributedCache(
[
    new("Node-A"),
    new("Node-B"),
    new("Node-C")
]);

Console.WriteLine("CONSISTENT HASHING SIMULATION");
Console.WriteLine("=============================");

for (int i = 0; i < keyCount; i++)
{
    cache.Put($"key-{i}", $"value-{i}");
}

PrintDistribution("Initial distribution");

var beforeAdd = CaptureRouting();

int movedOnAdd = cache.AddNode("Node-D");

PrintDistribution("After adding Node-D");
PrintMovement(movedOnAdd, beforeAdd);
ValidateData();

var beforeRemove = CaptureRouting();

int movedOnRemove = cache.RemoveNode("Node-B");

PrintDistribution("After removing Node-B");
PrintMovement(movedOnRemove, beforeRemove);
ValidateData();

Console.WriteLine("\nAll validations passed.");

void PrintDistribution(string title)
{
    Console.WriteLine($"\n{title}");
    Console.WriteLine(new string('-', 45));

    foreach (var entry in cache.GetDistribution()
                 .OrderBy(entry => entry.Key))
    {
        double percentage = entry.Value * 100.0 / keyCount;

        Console.WriteLine(
            $"{entry.Key}: {entry.Value:N0} keys ({percentage:F2}%)");
    }

    Console.WriteLine($"Total keys: {cache.TotalKeys:N0}");
}

void PrintMovement(
    int movedKeys,
    Dictionary<string, string> previousRouting)
{
    int actualChanges = previousRouting.Count(
        entry => cache.GetNodeName(entry.Key) != entry.Value);

    Console.WriteLine($"Keys migrated: {movedKeys:N0}");
    Console.WriteLine($"Routing changes: {actualChanges:N0}");
    Console.WriteLine(
        $"Redistribution: {movedKeys * 100.0 / keyCount:F2}%");

    if (actualChanges != movedKeys)
    {
        throw new InvalidOperationException(
            "Migration count does not match routing changes.");
    }
}

Dictionary<string, string> CaptureRouting()
{
    return Enumerable.Range(0, keyCount)
        .ToDictionary(
            i => $"key-{i}",
            i => cache.GetNodeName($"key-{i}"));
}

void ValidateData()
{
    if (cache.TotalKeys != keyCount)
    {
        throw new InvalidOperationException(
            "Unexpected total key count.");
    }

    for (int i = 0; i < keyCount; i++)
    {
        if (cache.Get($"key-{i}") != $"value-{i}")
        {
            throw new InvalidOperationException(
                $"Data validation failed for key-{i}.");
        }
    }

    Console.WriteLine("Data integrity: PASS");
}


Console.WriteLine("\nCONCURRENT OPERATIONS SIMULATION");
Console.WriteLine("================================");

const int workerCount = 4;
const int keysPerWorker = 2_000;
const int topologyChanges = 20;

using var concurrentCache = new DistributedCache(
[
    new("Node-A"),
    new("Node-B"),
    new("Node-C")
]);

var startSignal = new TaskCompletionSource(
    TaskCreationOptions.RunContinuationsAsynchronously);

var workers = Enumerable.Range(0, workerCount)
    .Select(workerId => Task.Run(async () =>
    {
        await startSignal.Task;

        for (int i = 0; i < keysPerWorker; i++)
        {
            string key = $"worker-{workerId}-key-{i}";
            string value = $"value-{workerId}-{i}";

            concurrentCache.Put(key, value);

            if (concurrentCache.Get(key) != value)
            {
                throw new InvalidOperationException(
                    $"Concurrent read failed for {key}.");
            }

            if (i % 3 == 0)
            {
                if (!concurrentCache.Delete(key))
                {
                    throw new InvalidOperationException(
                        $"Concurrent delete failed for {key}.");
                }
            }

            if (i % 100 == 0)
                await Task.Yield();
        }
    }))
    .ToArray();

var topologyWorker = Task.Run(async () =>
{
    await startSignal.Task;

    for (int i = 0; i < topologyChanges; i++)
    {
        if (i % 2 == 0)
        {
            concurrentCache.AddNode("Node-D");
        }
        else
        {
            concurrentCache.RemoveNode("Node-D");
        }

        await Task.Yield();
    }
});

startSignal.SetResult();

await Task.WhenAll(workers.Append(topologyWorker));

int expectedKeys = 0;

for (int workerId = 0; workerId < workerCount; workerId++)
{
    for (int i = 0; i < keysPerWorker; i++)
    {
        string key = $"worker-{workerId}-key-{i}";

        string? expected = i % 3 == 0
            ? null
            : $"value-{workerId}-{i}";

        if (expected is not null)
            expectedKeys++;

        if (concurrentCache.Get(key) != expected)
        {
            throw new InvalidOperationException(
                $"Final data validation failed for {key}.");
        }
    }
}

if (concurrentCache.TotalKeys != expectedKeys)
{
    throw new InvalidOperationException(
        "Concurrent key count does not match expected count.");
}

Console.WriteLine($"Concurrent workers: {workerCount}");
Console.WriteLine($"PUT operations: {workerCount * keysPerWorker:N0}");
Console.WriteLine($"Topology changes: {topologyChanges}");
Console.WriteLine($"Final node count: {concurrentCache.NodeCount}");
Console.WriteLine($"Expected retained keys: {expectedKeys:N0}");
Console.WriteLine($"Actual retained keys: {concurrentCache.TotalKeys:N0}");
Console.WriteLine("Concurrent data integrity: PASS");
