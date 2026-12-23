
using System.Buffers.Binary;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace ConsistentHashingCache;

internal class ConsistentHashRing<T> where T : notnull
{
    private readonly SortedList<ulong, T> _circle = new();

    private readonly Dictionary<string, List<ulong>> _positions =
        new(StringComparer.Ordinal);

    private readonly Func<T, string> _nodeIdentity;
    private readonly int _replicas;

    public ConsistentHashRing(
        Func<T, string> nodeIdentity,
        int replicas = 100)
    {
        ArgumentNullException.ThrowIfNull(nodeIdentity);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(replicas);

        _nodeIdentity = nodeIdentity;
        _replicas = replicas;
    }

    public void AddNode(T node)
    {
        ArgumentNullException.ThrowIfNull(node);

        string nodeId = _nodeIdentity(node);
        ArgumentException.ThrowIfNullOrWhiteSpace(nodeId);

        if (_positions.ContainsKey(nodeId))
        {
            throw new InvalidOperationException(
                $"Node '{nodeId}' already exists.");
        }

        var positions = new List<ulong>(_replicas);
        var uniquePositions = new HashSet<ulong>();

        for (int i = 0; i < _replicas; i++)
        {
            string virtualNodeId =
                $"node:{nodeId}:{i.ToString(CultureInfo.InvariantCulture)}";

            ulong hash = GetHash(virtualNodeId);

            if (_circle.ContainsKey(hash) ||
                !uniquePositions.Add(hash))
            {
                throw new InvalidOperationException(
                    $"Hash collision for virtual node '{virtualNodeId}'.");
            }

            positions.Add(hash);
        }

        foreach (ulong position in positions)
        {
            _circle.Add(position, node);
        }

        _positions.Add(nodeId, positions);
    }

    public void RemoveNode(T node)
    {
        ArgumentNullException.ThrowIfNull(node);

        string nodeId = _nodeIdentity(node);

        if (!_positions.Remove(nodeId, out var positions))
            return;

        foreach (ulong position in positions)
        {
            _circle.Remove(position);
        }
    }

    public T GetNode(string key)
    {
        ArgumentNullException.ThrowIfNull(key);

        if (_circle.Count == 0)
        {
            throw new InvalidOperationException(
                "Hash ring is empty.");
        }

        ulong hash = GetHash($"key:{key}");

        int left = 0;
        int right = _circle.Count;

        while (left < right)
        {
            int middle = left + (right - left) / 2;

            if (_circle.Keys[middle] < hash)
                left = middle + 1;
            else
                right = middle;
        }

        // Wrap around when the key exceeds the final position.
        return _circle.Values[
            left == _circle.Count ? 0 : left];
    }

    private static ulong GetHash(string input)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(input);
        byte[] hash = SHA256.HashData(bytes);

        return BinaryPrimitives.ReadUInt64BigEndian(hash);
    }
}
