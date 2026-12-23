
using LfuCaching;
using Xunit;

namespace LfuCache.Tests;

public class LfuCacheTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void InvalidCapacity_ThrowsException(int capacity)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
        {
            new LfuCache<string, int>(capacity);
        });
    }

    [Fact]
    public void NewEntry_HasFrequencyOne()
    {
        var cache = new LfuCache<string, int>(3);

        cache.Put("A", 10);

        Assert.Equal(
            new[] { ("A", 1L) },
            cache.GetEvictionOrder());
    }

    [Fact]
    public void SuccessfulLookup_IncreasesFrequency()
    {
        var cache = new LfuCache<string, int>(3);

        cache.Put("A", 10);

        Assert.True(cache.TryGet("A", out var value));
        Assert.Equal(10, value);

        Assert.Equal(
            new[] { ("A", 2L) },
            cache.GetEvictionOrder());
    }

    [Fact]
    public void MissingKey_DoesNotAffectFrequencyBuckets()
    {
        var cache = new LfuCache<string, int>(3);

        cache.Put("A", 10);

        Assert.False(cache.TryGet("missing", out _));

        Assert.Equal(
            new[] { ("A", 1L) },
            cache.GetEvictionOrder());
    }

    [Fact]
    public void Eviction_RemovesLeastFrequentlyUsedEntry()
    {
        var cache = CreatePopulatedCache();

        cache.TryGet("A", out _);
        cache.TryGet("A", out _);
        cache.TryGet("B", out _);

        cache.Put("D", 40);

        Assert.False(cache.TryGet("C", out _));
        Assert.Equal(3, cache.Count);

        Assert.Equal(
            new[] { ("D", 1L), ("B", 2L), ("A", 3L) },
            cache.GetEvictionOrder());
    }

    [Fact]
    public void EqualFrequency_EvictsLeastRecentlyUsedEntry()
    {
        var cache = new LfuCache<string, int>(2);

        cache.Put("A", 10);
        cache.Put("B", 20);

        cache.TryGet("A", out _);
        cache.TryGet("B", out _);

        cache.Put("C", 30);

        Assert.False(cache.TryGet("A", out _));
        Assert.Equal(2, cache.Count);

        Assert.Equal(
            new[] { ("C", 1L), ("B", 2L) },
            cache.GetEvictionOrder());
    }

    [Fact]
    public void Update_IncreasesFrequencyWithoutDuplicatingEntry()
    {
        var cache = new LfuCache<string, int>(2);

        cache.Put("A", 10);
        cache.Put("A", 20);

        Assert.Equal(1, cache.Count);

        Assert.Equal(
            new[] { ("A", 2L) },
            cache.GetEvictionOrder());

        Assert.True(cache.TryGet("A", out var value));
        Assert.Equal(20, value);
        Assert.Equal(0, cache.GetStatistics().Evictions);
    }

    [Fact]
    public void Promote_RemovesEmptyFrequencyBucket()
    {
        var cache = new LfuCache<string, int>(3);

        cache.Put("A", 10);
        cache.TryGet("A", out _);

        var stats = cache.GetStatistics();

        Assert.Equal(1, stats.FrequencyBucketCount);
        Assert.Equal(2L, stats.MinimumFrequency);
        Assert.Equal(2L, stats.MaximumFrequency);
    }

    [Fact]
    public void Promote_ReusesExistingFrequencyBucket()
    {
        var cache = new LfuCache<string, int>(3);

        cache.Put("A", 10);
        cache.Put("B", 20);

        cache.TryGet("A", out _);
        cache.TryGet("B", out _);

        Assert.Equal(1, cache.GetStatistics().FrequencyBucketCount);

        Assert.Equal(
            new[] { ("A", 2L), ("B", 2L) },
            cache.GetEvictionOrder());
    }

    [Fact]
    public void RemovingMinimumBucket_HandlesFrequencyGaps()
    {
        var cache = new LfuCache<string, int>(3);

        cache.Put("A", 10);
        cache.Put("B", 20);

        for (int i = 0; i < 4; i++)
        {
            cache.TryGet("A", out _);
        }

        Assert.True(cache.Remove("B"));

        var stats = cache.GetStatistics();

        Assert.Equal(1, stats.FrequencyBucketCount);
        Assert.Equal(5L, stats.MinimumFrequency);
        Assert.Equal(5L, stats.MaximumFrequency);
    }

    [Fact]
    public void RemovingMissingKey_ReturnsFalse()
    {
        var cache = CreatePopulatedCache();

        Assert.False(cache.Remove("missing"));
        Assert.Equal(3, cache.Count);
    }

    [Fact]
    public void CapacityOne_EvictsExistingEntry()
    {
        var cache = new LfuCache<string, int>(1);

        cache.Put("A", 10);

        cache.TryGet("A", out _);
        cache.TryGet("A", out _);

        cache.Put("B", 20);

        Assert.False(cache.TryGet("A", out _));

        Assert.Equal(
            new[] { ("B", 1L) },
            cache.GetEvictionOrder());
    }

    [Fact]
    public void Clear_RemovesEntriesAndFrequencyBuckets()
    {
        var cache = CreatePopulatedCache();

        cache.TryGet("A", out _);
        cache.TryGet("B", out _);

        cache.Clear();

        var stats = cache.GetStatistics();

        Assert.Equal(0, cache.Count);
        Assert.Empty(cache.GetEvictionOrder());
        Assert.Equal(0, stats.FrequencyBucketCount);
        Assert.Null(stats.MinimumFrequency);
        Assert.Null(stats.MaximumFrequency);

        cache.Put("D", 40);

        Assert.Equal(
            new[] { ("D", 1L) },
            cache.GetEvictionOrder());
    }

    [Fact]
    public void CustomComparer_HandlesEquivalentKeys()
    {
        var cache = new LfuCache<string, int>(
            3,
            StringComparer.OrdinalIgnoreCase);

        cache.Put("Product-A", 10);
        cache.Put("PRODUCT-A", 20);

        Assert.Equal(1, cache.Count);

        Assert.True(cache.TryGet("product-a", out var value));
        Assert.Equal(20, value);
    }

    [Fact]
    public void CachedNull_IsDistinguishedFromMissingKey()
    {
        var cache = new LfuCache<string, string?>(3);

        cache.Put("nullable", null);

        Assert.True(cache.TryGet("nullable", out var value));
        Assert.Null(value);

        Assert.False(cache.TryGet("missing", out _));
    }

    [Fact]
    public void CachedDefaultValue_IsDistinguishedFromMissingKey()
    {
        var cache = new LfuCache<string, int>(3);

        cache.Put("zero", 0);

        Assert.True(cache.TryGet("zero", out var value));
        Assert.Equal(0, value);

        Assert.False(cache.TryGet("missing", out _));
    }

    private static LfuCache<string, int> CreatePopulatedCache()
    {
        var cache = new LfuCache<string, int>(3);

        cache.Put("A", 10);
        cache.Put("B", 20);
        cache.Put("C", 30);

        return cache;
    }
}
