
namespace LruCaching;

internal sealed class FifoCache<TKey, TValue>
    where TKey : notnull
{
    private readonly Dictionary<TKey, TValue> _store = new();

    private readonly Queue<TKey> _insertionOrder = new();

    private readonly object _syncRoot = new();

    private long _evictions;

    public int Capacity { get; }

    public long Evictions
    {
        get
        {
            lock (_syncRoot)
            {
                return _evictions;
            }
        }
    }

    public FifoCache(int capacity)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(capacity);

        Capacity = capacity;
    }

    public bool TryGet(TKey key)
    {
        lock (_syncRoot)
        {
            return _store.ContainsKey(key);
        }
    }

    public void Put(TKey key, TValue value)
    {
        lock (_syncRoot)
        {
            if (_store.ContainsKey(key))
            {
                _store[key] = value;
                return;
            }

            _store.Add(key, value);
            _insertionOrder.Enqueue(key);

            if (_store.Count > Capacity)
            {
                TKey oldestKey = _insertionOrder.Dequeue();

                _store.Remove(oldestKey);
                _evictions++;
            }
        }
    }
}
