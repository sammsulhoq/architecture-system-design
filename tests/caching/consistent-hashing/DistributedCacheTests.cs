
using ConsistentHashingCache;
using Xunit;

namespace ConsistentHashingCache.Tests;

public class DistributedCacheTests
{
    [Fact]
    public void PutAndGet_ReturnsStoredValue()
    {
        using var cache = CreateCache();

        cache.Put("product-101", "Laptop");

        Assert.Equal("Laptop", cache.Get("product-101"));
    }

    [Fact]
    public void Put_UpdatesExistingValue()
    {
        using var cache = CreateCache();

        cache.Put("product-101", "Laptop");
        cache.Put("product-101", "Desktop");

        Assert.Equal("Desktop", cache.Get("product-101"));
        Assert.Equal(1, cache.TotalKeys);
    }

    [Fact]
    public void Get_MissingKey_ReturnsNull()
    {
        using var cache = CreateCache();

        Assert.Null(cache.Get("missing-key"));
    }

    [Fact]
    public void Delete_RemovesExistingValue()
    {
        using var cache = CreateCache();

        cache.Put("product-101", "Laptop");

        Assert.True(cache.Delete("product-101"));
        Assert.Null(cache.Get("product-101"));
        Assert.Equal(0, cache.TotalKeys);
    }

    [Fact]
    public void Delete_MissingKey_ReturnsFalse()
    {
        using var cache = CreateCache();

        Assert.False(cache.Delete("missing-key"));
    }

    [Fact]
    public void AddNode_PreservesAllCachedValues()
    {
        using var cache = CreateCache();

        Populate(cache, 2_000);

        int moved = cache.AddNode("Node-D");

        Assert.Equal(4, cache.NodeCount);
        Assert.InRange(moved, 1, 2_000);

        ValidateData(cache, 2_000);
    }

    [Fact]
    public void RemoveNode_PreservesAllCachedValues()
    {
        using var cache = CreateCache();

        Populate(cache, 2_000);

        int originalCount = cache.GetDistribution()["Node-B"];
        int moved = cache.RemoveNode("Node-B");

        Assert.Equal(2, cache.NodeCount);
        Assert.Equal(originalCount, moved);

        ValidateData(cache, 2_000);
    }

    [Fact]
    public void RemoveLastNode_ThrowsException()
    {
        using var cache = new DistributedCache(
        [
            new("Node-A")
        ]);

        Assert.Throws<InvalidOperationException>(() =>
        {
            cache.RemoveNode("Node-A");
        });

        Assert.Equal(1, cache.NodeCount);
    }

    [Fact]
    public void RemoveMissingNode_ThrowsException()
    {
        using var cache = CreateCache();

        Assert.Throws<KeyNotFoundException>(() =>
        {
            cache.RemoveNode("Unknown");
        });

        Assert.Equal(3, cache.NodeCount);
    }

    [Fact]
    public async Task ConcurrentRequestsAndTopologyChanges_PreserveData()
    {
        using var cache = CreateCache();

        const int workerCount = 4;
        const int keysPerWorker = 500;

        var start = new TaskCompletionSource(
            TaskCreationOptions.RunContinuationsAsynchronously);

        var workers = Enumerable.Range(0, workerCount)
            .Select(worker => Task.Run(async () =>
            {
                await start.Task;

                for (int i = 0; i < keysPerWorker; i++)
                {
                    string key = $"worker-{worker}-{i}";
                    string value = $"value-{worker}-{i}";

                    cache.Put(key, value);

                    Assert.Equal(value, cache.Get(key));

                    if (i % 2 == 0)
                    {
                        Assert.True(cache.Delete(key));
                    }

                    if (i % 50 == 0)
                        await Task.Yield();
                }
            }))
            .ToArray();

        var topologyWorker = Task.Run(async () =>
        {
            await start.Task;

            for (int i = 0; i < 10; i++)
            {
                cache.AddNode("Node-D");
                cache.RemoveNode("Node-D");

                await Task.Yield();
            }
        });

        start.SetResult();

        await Task.WhenAll(workers.Append(topologyWorker));

        Assert.Equal(3, cache.NodeCount);
        Assert.Equal(1_000, cache.TotalKeys);

        for (int worker = 0; worker < workerCount; worker++)
        {
            for (int i = 0; i < keysPerWorker; i++)
            {
                string key = $"worker-{worker}-{i}";

                if (i % 2 == 0)
                {
                    Assert.Null(cache.Get(key));
                }
                else
                {
                    Assert.Equal(
                        $"value-{worker}-{i}",
                        cache.Get(key));
                }
            }
        }

        Assert.Equal(
            cache.TotalKeys,
            cache.GetDistribution().Values.Sum());
    }

    private static DistributedCache CreateCache()
    {
        return new DistributedCache(
        [
            new("Node-A"),
            new("Node-B"),
            new("Node-C")
        ]);
    }

    private static void Populate(
        DistributedCache cache,
        int count)
    {
        for (int i = 0; i < count; i++)
        {
            cache.Put($"key-{i}", $"value-{i}");
        }
    }

    private static void ValidateData(
        DistributedCache cache,
        int count)
    {
        Assert.Equal(count, cache.TotalKeys);

        for (int i = 0; i < count; i++)
        {
            Assert.Equal(
                $"value-{i}",
                cache.Get($"key-{i}"));
        }
    }
}
