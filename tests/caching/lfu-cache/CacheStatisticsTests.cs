
using LfuCaching;
using Xunit;

namespace LfuCache.Tests;

public class CacheStatisticsTests
{
    [Fact]
    public void InitialStatistics_AreEmpty()
    {
        var cache = new LfuCache<string, int>(3);

        var stats = cache.GetStatistics();

        Assert.Equal(0, stats.TotalRequests);
        Assert.Equal(0, stats.TotalWrites);
        Assert.Equal(0, stats.FrequencyPromotions);
        Assert.Equal(0, stats.FrequencyBucketCount);

        Assert.Null(stats.MinimumFrequency);
        Assert.Null(stats.MaximumFrequency);

        Assert.Equal(0.0, stats.HitRatio);
        Assert.Equal(0.0, stats.Utilization);
    }

    [Fact]
    public void Statistics_AccuratelyReflectOperations()
    {
        var cache = new LfuCache<string, int>(2);

        cache.Put("A", 10);
        cache.Put("B", 20);

        Assert.True(cache.TryGet("A", out _));
        Assert.False(cache.TryGet("missing", out _));

        cache.Put("A", 30);
        cache.Put("C", 40);

        Assert.True(cache.Remove("A"));
        Assert.False(cache.Remove("missing"));

        cache.Clear();

        var stats = cache.GetStatistics();

        Assert.Equal(1, stats.Hits);
        Assert.Equal(1, stats.Misses);
        Assert.Equal(0.5, stats.HitRatio);

        Assert.Equal(3, stats.Insertions);
        Assert.Equal(1, stats.Updates);
        Assert.Equal(1, stats.Evictions);
        Assert.Equal(1, stats.Removals);
        Assert.Equal(1, stats.RemovalMisses);
        Assert.Equal(1, stats.ClearOperations);
        Assert.Equal(1, stats.ClearedEntries);

        Assert.Equal(2, stats.FrequencyPromotions);
        Assert.Equal(0, stats.FrequencyBucketCount);

        Assert.Null(stats.MinimumFrequency);
        Assert.Null(stats.MaximumFrequency);

        AssertAccountingInvariant(stats);
    }

    [Fact]
    public void FrequencyStatistics_ReflectCurrentBuckets()
    {
        var cache = new LfuCache<string, int>(3);

        cache.Put("A", 10);
        cache.Put("B", 20);
        cache.Put("C", 30);

        cache.TryGet("A", out _);
        cache.TryGet("A", out _);
        cache.TryGet("B", out _);

        var stats = cache.GetStatistics();

        Assert.Equal(3, stats.FrequencyBucketCount);
        Assert.Equal(1L, stats.MinimumFrequency);
        Assert.Equal(3L, stats.MaximumFrequency);
        Assert.Equal(3, stats.FrequencyPromotions);
        Assert.Equal(1.0, stats.Utilization);
    }

    [Fact]
    public void StatisticsSnapshot_RemainsImmutable()
    {
        var cache = new LfuCache<string, int>(3);

        cache.Put("A", 10);

        var before = cache.GetStatistics();

        cache.TryGet("A", out _);

        var after = cache.GetStatistics();

        Assert.Equal(1L, before.MinimumFrequency);
        Assert.Equal(2L, after.MinimumFrequency);

        Assert.Equal(0, before.FrequencyPromotions);
        Assert.Equal(1, after.FrequencyPromotions);
    }

    [Fact]
    public async Task ConcurrentOperations_PreserveDataAndFrequency()
    {
        const int workers = 4;
        const int keysPerWorker = 1_000;

        var cache = new LfuCache<string, int>(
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
        Assert.Equal(4_000, stats.FrequencyPromotions);
        Assert.Equal(2_000, stats.Removals);
        Assert.Equal(0, stats.Evictions);
        Assert.Equal(2_000, cache.Count);

        Assert.Equal(1, stats.FrequencyBucketCount);
        Assert.Equal(2L, stats.MinimumFrequency);
        Assert.Equal(2L, stats.MaximumFrequency);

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

        var cache = new LfuCache<int, int>(capacity);

        Parallel.For(0, inserts, key =>
        {
            cache.Put(key, key);
        });

        var stats = cache.GetStatistics();

        Assert.Equal(capacity, cache.Count);
        Assert.Equal(inserts, stats.Insertions);
        Assert.Equal(inserts - capacity, stats.Evictions);

        Assert.Equal(1, stats.FrequencyBucketCount);
        Assert.Equal(1L, stats.MinimumFrequency);
        Assert.Equal(1L, stats.MaximumFrequency);

        var entries = cache.GetEvictionOrder();

        Assert.Equal(capacity, entries.Length);
        Assert.Equal(
            capacity,
            entries.Select(entry => entry.Key).Distinct().Count());

        foreach (var entry in entries)
        {
            Assert.Equal(1L, entry.Frequency);
            Assert.True(cache.TryGet(entry.Key, out var value));
            Assert.Equal(entry.Key, value);
        }

        AssertAccountingInvariant(cache.GetStatistics());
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
