
using System.Collections.Concurrent;

namespace ConsistentHashingCache;

internal class CacheNode
{
    private readonly ConcurrentDictionary<string, string> _store =
        new(StringComparer.Ordinal);

    public string Name { get; }

    public int Count => _store.Count;

    public CacheNode(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        Name = name;
    }

    public void Put(string key, string value)
    {
        _store[key] = value;
    }

    public string? Get(string key)
    {
        return _store.TryGetValue(key, out var value)
            ? value
            : null;
    }

    public bool Delete(string key)
    {
        return _store.TryRemove(key, out _);
    }

    public KeyValuePair<string, string>[] Snapshot()
    {
        return _store.ToArray();
    }
}
