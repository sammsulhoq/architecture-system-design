
using LruCaching;
using Xunit;

namespace LruCache.Tests;

public class CacheStatisticsTests
{
    [Fact]
    public void InitialStatistics_AreZero()
    {
        var cache = new LruCache<string, int>(3);

        var stats = cache.GetStatistics();

        Assert.Equal(0, stats.TotalRequests);
        Assert.Equal(0, stats.TotalWrites);
        Assert.Equal(0.0, stats.HitRatio);
        Assert.Equal(0.0, stats.MissRatio);
        Assert.Equal(0.0, stats.Utilization);
        Assert.Equal(3, stats.Capacity);
    }

    [Fact]
    public void Statistics_AccuratelyReflectOperations()
    {
        var cache = new LruCache<string, int>(2);

        cache.Put("A", 1);
        cache.Put("B", 2);

        Assert.True(cache.TryGet("A", out _));
        Assert.False(cache.TryGet("missing", out _));

        cache.Put("A", 10);
        cache.Put("C", 3);

        Assert.True(cache.Remove("A"));
        Assert.False(cache.Remove("missing"));

        cache.Clear();

        var stats = cache.GetStatistics();

        Assert.Equal(1, stats.Hits);
        Assert.Equal(1, stats.Misses);
        Assert.Equal(2, stats.TotalRequests);
        Assert.Equal(0.5, stats.HitRatio);

        Assert.Equal(3, stats.Insertions);
        Assert.Equal(1, stats.Updates);
        Assert.Equal(4, stats.TotalWrites);
        Assert.Equal(1, stats.Evictions);
        Assert.Equal(1, stats.Removals);
        Assert.Equal(1, stats.RemovalMisses);
        Assert.Equal(1, stats.ClearOperations);
        Assert.Equal(1, stats.ClearedEntries);

        Assert.Equal(0, stats.Count);
        Assert.Equal(0.0, stats.Utilization);

        AssertAccountingInvariant(stats);
    }

    [Fact]
    public void StatisticsSnapshot_RemainsImmutable()
    {
        var cache = new LruCache<string, int>(3);

        cache.Put("A", 1);

        var before = cache.GetStatistics();

        cache.Put("B", 2);

        var after = cache.GetStatistics();

        Assert.Equal(1, before.Insertions);
        Assert.Equal(1, before.Count);

        Assert.Equal(2, after.Insertions);
        Assert.Equal(2, after.Count);
    }

    [Fact]
    public void Utilization_ReflectsCapacity()
    {
        var cache = new LruCache<string, int>(4);

        cache.Put("A", 1);
        cache.Put("B", 2);

        Assert.Equal(0.5, cache.GetStatistics().Utilization);

        cache.Put("C", 3);
        cache.Put("D", 4);

        Assert.Equal(1.0, cache.GetStatistics().Utilization);
    }

    [Fact]
    public async Task ConcurrentOperations_PreserveEntriesAndStatistics()
    {
        const int workers = 4;
        const int keysPerWorker = 1_000;

        var cache = new LruCache<string, int>(
            workers * keysPerWorker);

        var start = new TaskCompletionSource(
            TaskCreationOptions.RunContinuationsAsynchronously);

        var tasks = Enumerable.Range(0, workers)
            .Select(worker => Task.Run(async () =>
            {
                await start.Task;

                for (int i = 0; i < keysPerWorker; i++)
                {
                    string key = $"worker-{worker}-key-{i}";

                    cache.Put(key, i);

                    Assert.True(cache.TryGet(key, out var value));
                    Assert.Equal(i, value);

                    if (i % 2 == 0)
                    {
                        Assert.True(cache.Remove(key));
                    }

                    if (i % 100 == 0)
                    {
                        await Task.Yield();
                    }
                }
            }))
            .ToArray();

        start.SetResult();

        await Task.WhenAll(tasks);

        var stats = cache.GetStatistics();

        Assert.Equal(4_000, stats.Insertions);
        Assert.Equal(4_000, stats.Hits);
        Assert.Equal(0, stats.Misses);
        Assert.Equal(0, stats.Evictions);
        Assert.Equal(2_000, stats.Removals);
        Assert.Equal(2_000, cache.Count);

        for (int worker = 0; worker < workers; worker++)
        {
            for (int i = 0; i < keysPerWorker; i++)
            {
                string key = $"worker-{worker}-key-{i}";

                if (i % 2 == 0)
                {
                    Assert.False(cache.TryGet(key, out _));
                }
                else
                {
                    Assert.True(cache.TryGet(key, out var value));
                    Assert.Equal(i, value);
                }
            }
        }

        AssertAccountingInvariant(cache.GetStatistics());
    }

    [Fact]
    public void ConcurrentEvictions_MaintainCapacity()
    {
        const int capacity = 100;
        const int inserts = 10_000;

        var cache = new LruCache<int, int>(capacity);

        Parallel.For(0, inserts, key =>
        {
            cache.Put(key, key);
        });

        var stats = cache.GetStatistics();

        Assert.Equal(capacity, cache.Count);
        Assert.Equal(inserts, stats.Insertions);
        Assert.Equal(inserts - capacity, stats.Evictions);

        int[] retainedKeys = cache.GetRecencyOrder();

        Assert.Equal(capacity, retainedKeys.Length);
        Assert.Equal(capacity, retainedKeys.Distinct().Count());

        foreach (int key in retainedKeys)
        {
            Assert.True(cache.TryGet(key, out var value));
            Assert.Equal(key, value);
        }

        AssertAccountingInvariant(stats);
    }

    private static void AssertAccountingInvariant(
        CacheStatistics stats)
    {
        long expectedCount =
            stats.Insertions
            - stats.Evictions
            - stats.Removals
            - stats.ClearedEntries;

        Assert.Equal(expectedCount, (long)stats.Count);
    }
}
