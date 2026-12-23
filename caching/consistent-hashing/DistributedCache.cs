
using System.Threading;

namespace ConsistentHashingCache;

internal class DistributedCache : IDisposable
{
    private readonly ConsistentHashRing<CacheNode> _hashRing;

    private readonly Dictionary<string, CacheNode> _nodes =
        new(StringComparer.Ordinal);

    private readonly ReaderWriterLockSlim _topologyLock =
        new(LockRecursionPolicy.NoRecursion);

    public int NodeCount => Read(() => _nodes.Count);

    public int TotalKeys =>
        Write(() => _nodes.Values.Sum(node => node.Count));

    public DistributedCache(List<CacheNode> nodes)
    {
        ArgumentNullException.ThrowIfNull(nodes);

        if (nodes.Count == 0)
        {
            throw new ArgumentException(
                "At least one cache node is required.",
                nameof(nodes));
        }

        _hashRing = new ConsistentHashRing<CacheNode>(
            node => node.Name,
            replicas: 100);

        foreach (var node in nodes)
        {
            if (node.Count != 0)
            {
                throw new ArgumentException(
                    "Initial cache nodes must be empty.");
            }

            // The cache owns its internal node instances.
            var ownedNode = new CacheNode(node.Name);

            _hashRing.AddNode(ownedNode);
            _nodes.Add(ownedNode.Name, ownedNode);
        }
    }

    public void Put(string key, string value)
    {
        _topologyLock.EnterReadLock();

        try
        {
            _hashRing.GetNode(key).Put(key, value);
        }
        finally
        {
            _topologyLock.ExitReadLock();
        }
    }

    public string? Get(string key)
    {
        return Read(() => _hashRing.GetNode(key).Get(key));
    }

    public bool Delete(string key)
    {
        return Read(() => _hashRing.GetNode(key).Delete(key));
    }

    public int AddNode(string name)
    {
        return Write(() => AddNodeCore(name));
    }

    private int AddNodeCore(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        if (_nodes.ContainsKey(name))
        {
            throw new InvalidOperationException(
                $"Node '{name}' already exists.");
        }

        var newNode = new CacheNode(name);

        _hashRing.AddNode(newNode);
        _nodes.Add(name, newNode);

        int movedKeys = 0;

        foreach (var source in _nodes.Values)
        {
            if (ReferenceEquals(source, newNode))
                continue;

            foreach (var entry in source.Snapshot())
            {
                var destination = _hashRing.GetNode(entry.Key);

                if (!ReferenceEquals(destination, source))
                {
                    destination.Put(entry.Key, entry.Value);
                    source.Delete(entry.Key);
                    movedKeys++;
                }
            }
        }

        return movedKeys;
    }

    public int RemoveNode(string name)
    {
        return Write(() => RemoveNodeCore(name));
    }

    private int RemoveNodeCore(string name)
    {
        if (!_nodes.TryGetValue(name, out var node))
        {
            throw new KeyNotFoundException(
                $"Node '{name}' does not exist.");
        }

        if (_nodes.Count == 1)
        {
            throw new InvalidOperationException(
                "Cannot remove the last cache node.");
        }

        var entries = node.Snapshot();

        _hashRing.RemoveNode(node);

        foreach (var entry in entries)
        {
            var destination = _hashRing.GetNode(entry.Key);

            destination.Put(entry.Key, entry.Value);
            node.Delete(entry.Key);
        }

        _nodes.Remove(name);

        return entries.Length;
    }

    public string GetNodeName(string key)
    {
        return Read(() => _hashRing.GetNode(key).Name);
    }

    public Dictionary<string, int> GetDistribution()
    {
        return Write(() => _nodes.ToDictionary(
            entry => entry.Key,
            entry => entry.Value.Count,
            StringComparer.Ordinal));
    }

    private TResult Read<TResult>(Func<TResult> action)
    {
        _topologyLock.EnterReadLock();

        try
        {
            return action();
        }
        finally
        {
            _topologyLock.ExitReadLock();
        }
    }

    private TResult Write<TResult>(Func<TResult> action)
    {
        _topologyLock.EnterWriteLock();

        try
        {
            return action();
        }
        finally
        {
            _topologyLock.ExitWriteLock();
        }
    }

    public void Dispose()
    {
        _topologyLock.Dispose();
    }
}
