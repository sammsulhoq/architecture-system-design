
using LruCaching;
using Xunit;

namespace LruCache.Tests;

public class LruCacheTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void InvalidCapacity_ThrowsException(int capacity)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
        {
            new LruCache<string, string>(capacity);
        });
    }

    [Fact]
    public void PutAndGet_ReturnsStoredValue()
    {
        var cache = new LruCache<string, string>(3);

        cache.Put("A", "Apple");

        Assert.True(cache.TryGet("A", out var value));
        Assert.Equal("Apple", value);
        Assert.Equal(1, cache.Count);
    }

    [Fact]
    public void MissingKey_ReturnsFalse()
    {
        var cache = new LruCache<string, string>(3);

        Assert.False(cache.TryGet("missing", out _));
    }

    [Fact]
    public void Put_MaintainsRecencyOrder()
    {
        var cache = CreatePopulatedCache();

        Assert.Equal(
            new[] { "C", "B", "A" },
            cache.GetRecencyOrder());
    }

    [Fact]
    public void Get_PromotesEntryToMostRecentlyUsed()
    {
        var cache = CreatePopulatedCache();

        Assert.True(cache.TryGet("A", out _));

        Assert.Equal(
            new[] { "A", "C", "B" },
            cache.GetRecencyOrder());
    }

    [Fact]
    public void MissingKey_DoesNotChangeRecencyOrder()
    {
        var cache = CreatePopulatedCache();

        Assert.False(cache.TryGet("missing", out _));

        Assert.Equal(
            new[] { "C", "B", "A" },
            cache.GetRecencyOrder());
    }

    [Fact]
    public void Put_AtCapacity_EvictsLeastRecentlyUsed()
    {
        var cache = CreatePopulatedCache();

        Assert.True(cache.TryGet("A", out _));

        cache.Put("D", "Dragon Fruit");

        Assert.False(cache.TryGet("B", out _));
        Assert.Equal(3, cache.Count);

        Assert.Equal(
            new[] { "D", "A", "C" },
            cache.GetRecencyOrder());
    }

    [Fact]
    public void UpdatingEntry_DoesNotCauseEviction()
    {
        var cache = CreatePopulatedCache();

        cache.Put("A", "Apricot");

        Assert.True(cache.TryGet("A", out var value));
        Assert.Equal("Apricot", value);
        Assert.Equal(3, cache.Count);
        Assert.Equal(0, cache.GetStatistics().Evictions);

        Assert.Equal(
            new[] { "A", "C", "B" },
            cache.GetRecencyOrder());
    }

    [Fact]
    public void CapacityOne_EvictsPreviousEntry()
    {
        var cache = new LruCache<string, int>(1);

        cache.Put("A", 10);
        cache.Put("B", 20);

        Assert.False(cache.TryGet("A", out _));
        Assert.True(cache.TryGet("B", out var value));
        Assert.Equal(20, value);
        Assert.Equal(1, cache.Count);
    }

    [Fact]
    public void Remove_DeletesEntryFromBothDataStructures()
    {
        var cache = CreatePopulatedCache();

        Assert.True(cache.Remove("B"));
        Assert.False(cache.TryGet("B", out _));
        Assert.Equal(2, cache.Count);

        Assert.Equal(
            new[] { "C", "A" },
            cache.GetRecencyOrder());
    }

    [Fact]
    public void RemoveMissingKey_ReturnsFalse()
    {
        var cache = CreatePopulatedCache();

        Assert.False(cache.Remove("missing"));
        Assert.Equal(3, cache.Count);
    }

    [Fact]
    public void Clear_RemovesAllEntries()
    {
        var cache = CreatePopulatedCache();

        cache.Clear();

        Assert.Equal(0, cache.Count);
        Assert.Empty(cache.GetRecencyOrder());
        Assert.False(cache.TryGet("A", out _));

        cache.Put("D", "Dragon Fruit");

        Assert.True(cache.TryGet("D", out _));
    }

    [Fact]
    public void CustomComparer_SupportsCaseInsensitiveKeys()
    {
        var cache = new LruCache<string, int>(
            3,
            StringComparer.OrdinalIgnoreCase);

        cache.Put("Product-A", 100);
        cache.Put("product-a", 200);

        Assert.True(cache.TryGet("PRODUCT-A", out var value));

        Assert.Equal(200, value);
        Assert.Equal(1, cache.Count);
        Assert.Equal(1, cache.GetStatistics().Updates);
    }

    [Fact]
    public void CachedNull_IsDistinguishedFromCacheMiss()
    {
        var cache = new LruCache<string, string?>(3);

        cache.Put("nullable", null);

        Assert.True(cache.TryGet("nullable", out var value));
        Assert.Null(value);

        Assert.False(cache.TryGet("missing", out _));
    }

    [Fact]
    public void CachedDefaultValue_IsDistinguishedFromCacheMiss()
    {
        var cache = new LruCache<string, int>(3);

        cache.Put("zero", 0);

        Assert.True(cache.TryGet("zero", out var value));
        Assert.Equal(0, value);

        Assert.False(cache.TryGet("missing", out _));
    }

    private static LruCache<string, string> CreatePopulatedCache()
    {
        var cache = new LruCache<string, string>(3);

        cache.Put("A", "Apple");
        cache.Put("B", "Banana");
        cache.Put("C", "Cherry");

        return cache;
    }
}
