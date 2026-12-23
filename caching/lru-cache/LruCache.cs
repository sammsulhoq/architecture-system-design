
using System.Diagnostics.CodeAnalysis;

namespace LruCaching;

internal sealed class LruCache<TKey, TValue>
    where TKey : notnull
{
    private readonly Dictionary<TKey, LinkedListNode<CacheEntry>> _index;

    private readonly LinkedList<CacheEntry> _recency = new();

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

    private readonly record struct CacheEntry(
        TKey Key,
        TValue Value);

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

    public LruCache(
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

            MoveToFront(node);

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
                existingNode.Value = existingNode.Value with
                {
                    Value = value
                };

                MoveToFront(existingNode);

                _updates++;
                return;
            }

            var newNode = new LinkedListNode<CacheEntry>(
                new CacheEntry(key, value));

            _index.Add(key, newNode);
            _recency.AddFirst(newNode);

            _insertions++;

            if (_index.Count > Capacity)
            {
                EvictLeastRecentlyUsed();
            }
        }
    }

    public bool Remove(TKey key)
    {
        lock (_syncRoot)
        {
            if (!_index.Remove(key, out var node))
            {
                _removalMisses++;
                return false;
            }

            _recency.Remove(node);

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
            _recency.Clear();
        }
    }

    public TKey[] GetRecencyOrder()
    {
        lock (_syncRoot)
        {
            return _recency
                .Select(entry => entry.Key)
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
                Count: _index.Count,
                Capacity: Capacity);
        }
    }

    private void MoveToFront(
        LinkedListNode<CacheEntry> node)
    {
        if (ReferenceEquals(_recency.First, node))
        {
            return;
        }

        _recency.Remove(node);
        _recency.AddFirst(node);
    }

    private void EvictLeastRecentlyUsed()
    {
        var last = _recency.Last!;

        _index.Remove(last.Value.Key);
        _recency.RemoveLast();

        _evictions++;
    }
}
