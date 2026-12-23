
using System.Diagnostics.CodeAnalysis;

namespace LfuCaching;

internal sealed class LfuCache<TKey, TValue>
    where TKey : notnull
{
    private sealed class FrequencyBucket(long frequency)
    {
        public long Frequency { get; } = frequency;

        public LinkedList<CacheEntry> Entries { get; } = new();
    }

    private sealed class CacheEntry(
        TKey key,
        TValue value,
        LinkedListNode<FrequencyBucket> bucket)
    {
        public TKey Key { get; } = key;

        public TValue Value { get; set; } = value;

        public LinkedListNode<FrequencyBucket> Bucket { get; set; } =
            bucket;
    }

    private readonly Dictionary<TKey, LinkedListNode<CacheEntry>> _index;

    private readonly LinkedList<FrequencyBucket> _frequencies = new();

    private readonly object _syncRoot = new();

    private long _hits;
    private long _misses;
    private long _insertions;
    private long _updates;
    private long _evictions;
    private long _removals;
    private long _removalMisses;
    private long _clearOperations;
    private long _clearedEntries;
    private long _frequencyPromotions;


    public int Capacity { get; }

    public int Count
    {
        get
        {
            lock (_syncRoot)
            {
                return _index.Count;
            }
        }
    }

    public LfuCache(
        int capacity,
        IEqualityComparer<TKey>? comparer = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(capacity);

        Capacity = capacity;

        _index = new Dictionary<TKey, LinkedListNode<CacheEntry>>(
            comparer);
    }


    public bool TryGet(
        TKey key,
        [MaybeNullWhen(false)] out TValue value)
    {
        lock (_syncRoot)
        {
            if (!_index.TryGetValue(key, out var node))
            {
                _misses++;

                value = default;
                return false;
            }

            _hits++;

            Promote(node);

            value = node.Value.Value;
            return true;
        }
    }



    public void Put(TKey key, TValue value)
    {
        lock (_syncRoot)
        {
            if (_index.TryGetValue(key, out var existingNode))
            {
                existingNode.Value.Value = value;

                Promote(existingNode);

                _updates++;
                return;
            }

            if (_index.Count >= Capacity)
            {
                EvictLeastFrequentlyUsed();
            }

            var bucket = GetInitialFrequencyBucket();

            var entry = new CacheEntry(key, value, bucket);

            var entryNode = bucket.Value.Entries.AddFirst(entry);

            _index.Add(key, entryNode);

            _insertions++;
        }
    }



    public bool Remove(TKey key)
    {
        lock (_syncRoot)
        {
            if (!_index.TryGetValue(key, out var node))
            {
                _removalMisses++;
                return false;
            }

            RemoveEntry(node);

            _removals++;

            return true;
        }
    }

    public void Clear()
    {
        lock (_syncRoot)
        {
            _clearedEntries += _index.Count;
            _clearOperations++;

            _index.Clear();
            _frequencies.Clear();
        }
    }


    public (TKey Key, long Frequency)[] GetEvictionOrder()
    {
        lock (_syncRoot)
        {
            return _frequencies
                .SelectMany(bucket => bucket.Entries
                    .Reverse()
                    .Select(entry => (
                        Key: entry.Key,
                        Frequency: bucket.Frequency)))
                .ToArray();
        }
    }


    public CacheStatistics GetStatistics()
    {
        lock (_syncRoot)
        {
            return new CacheStatistics(
                Hits: _hits,
                Misses: _misses,
                Insertions: _insertions,
                Updates: _updates,
                Evictions: _evictions,
                Removals: _removals,
                RemovalMisses: _removalMisses,
                ClearOperations: _clearOperations,
                ClearedEntries: _clearedEntries,
                FrequencyPromotions: _frequencyPromotions,
                FrequencyBucketCount: _frequencies.Count,
                MinimumFrequency: _frequencies.First?.Value.Frequency,
                MaximumFrequency: _frequencies.Last?.Value.Frequency,
                Count: _index.Count,
                Capacity: Capacity);
        }
    }

    private LinkedListNode<FrequencyBucket>
        GetInitialFrequencyBucket()
    {
        if (_frequencies.First is { Value.Frequency: 1 } first)
        {
            return first;
        }

        return _frequencies.AddFirst(new FrequencyBucket(1));
    }


    private void Promote(LinkedListNode<CacheEntry> entryNode)
    {
        var currentBucket = entryNode.Value.Bucket;

        long currentFrequency = currentBucket.Value.Frequency;

        if (currentFrequency == long.MaxValue)
        {
            currentBucket.Value.Entries.Remove(entryNode);
            currentBucket.Value.Entries.AddFirst(entryNode);
            return;
        }

        long nextFrequency = currentFrequency + 1;

        var nextBucket = currentBucket.Next;

        if (nextBucket is null ||
            nextBucket.Value.Frequency != nextFrequency)
        {
            nextBucket = _frequencies.AddAfter(
                currentBucket,
                new FrequencyBucket(nextFrequency));
        }

        currentBucket.Value.Entries.Remove(entryNode);

        nextBucket.Value.Entries.AddFirst(entryNode);

        entryNode.Value.Bucket = nextBucket;

        if (currentBucket.Value.Entries.Count == 0)
        {
            _frequencies.Remove(currentBucket);
        }

        _frequencyPromotions++;
    }



    private void EvictLeastFrequentlyUsed()
    {
        var lowestBucket = _frequencies.First!;

        var leastRecentlyUsedEntry =
            lowestBucket.Value.Entries.Last!;

        RemoveEntry(leastRecentlyUsedEntry);

        _evictions++;
    }


    private void RemoveEntry(
        LinkedListNode<CacheEntry> entryNode)
    {
        var entry = entryNode.Value;
        var bucket = entry.Bucket;

        _index.Remove(entry.Key);

        bucket.Value.Entries.Remove(entryNode);

        if (bucket.Value.Entries.Count == 0)
        {
            _frequencies.Remove(bucket);
        }
    }
}
