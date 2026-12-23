
using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;

namespace ConsistentHashingCache;

internal class ModuloHashRouter
{
    private readonly string[] _nodes;

    public ModuloHashRouter(IEnumerable<string> nodes)
    {
        ArgumentNullException.ThrowIfNull(nodes);

        _nodes = nodes.ToArray();

        if (_nodes.Length == 0)
        {
            throw new ArgumentException(
                "At least one node is required.",
                nameof(nodes));
        }
    }

    public string GetNode(string key)
    {
        ArgumentNullException.ThrowIfNull(key);

        byte[] bytes = Encoding.UTF8.GetBytes($"key:{key}");
        byte[] hash = SHA256.HashData(bytes);

        ulong value = BinaryPrimitives.ReadUInt64BigEndian(hash);

        int index = (int)(value % (ulong)_nodes.Length);

        return _nodes[index];
    }
}
