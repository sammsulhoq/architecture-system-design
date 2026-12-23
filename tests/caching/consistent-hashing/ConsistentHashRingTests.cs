
using ConsistentHashingCache;
using Xunit;

namespace ConsistentHashingCache.Tests;

public class ConsistentHashRingTests
{
    [Fact]
    public void EmptyRing_ThrowsException()
    {
        var ring = new ConsistentHashRing<CacheNode>(
            node => node.Name);

        Assert.Throws<InvalidOperationException>(() =>
        {
            ring.GetNode("test-key");
        });
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void InvalidReplicaCount_ThrowsException(int replicas)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
        {
            new ConsistentHashRing<CacheNode>(
                node => node.Name, replicas);
        });
    }

    [Fact]
    public void SameConfiguration_ProducesDeterministicRouting()
    {
        var first = CreateRing("Node-A", "Node-B", "Node-C");
        var second = CreateRing("Node-C", "Node-B", "Node-A");

        for (int i = 0; i < 1_000; i++)
        {
            string key = $"key-{i}";

            Assert.Equal(
                first.GetNode(key).Name,
                second.GetNode(key).Name);
        }
    }

    [Fact]
    public void DuplicateNode_ThrowsException()
    {
        var ring = CreateRing("Node-A");

        Assert.Throws<InvalidOperationException>(() =>
        {
            ring.AddNode(new CacheNode("Node-A"));
        });
    }

    [Fact]
    public void Keys_AreDistributedAcrossAllNodes()
    {
        var ring = CreateRing("Node-A", "Node-B", "Node-C");

        var distribution = Enumerable.Range(0, 10_000)
            .Select(i => ring.GetNode($"key-{i}").Name)
            .GroupBy(name => name)
            .ToDictionary(group => group.Key, group => group.Count());

        Assert.Equal(3, distribution.Keys.Count());

        foreach (int count in distribution.Values)
        {
            Assert.InRange(count, 1_000, 6_000);
        }
    }

    [Fact]
    public void AddNode_OnlyTransfersKeysToNewNode()
    {
        var ring = CreateRing("Node-A", "Node-B", "Node-C");
        var before = CaptureRouting(ring);

        ring.AddNode(new CacheNode("Node-D"));

        var changedKeys = before
            .Where(entry =>
                ring.GetNode(entry.Key).Name != entry.Value)
            .ToArray();

        Assert.NotEmpty(changedKeys);

        foreach (var entry in changedKeys)
        {
            Assert.Equal("Node-D", ring.GetNode(entry.Key).Name);
        }
    }

    [Fact]
    public void RemoveNode_OnlyRemapsKeysFromRemovedNode()
    {
        var ring = CreateRing("Node-A", "Node-B", "Node-C");
        var before = CaptureRouting(ring);

        ring.RemoveNode(new CacheNode("Node-B"));

        foreach (var entry in before)
        {
            string current = ring.GetNode(entry.Key).Name;

            Assert.NotEqual("Node-B", current);

            if (entry.Value != "Node-B")
            {
                Assert.Equal(entry.Value, current);
            }
        }
    }

    private static ConsistentHashRing<CacheNode> CreateRing(
        params string[] names)
    {
        var ring = new ConsistentHashRing<CacheNode>(
            node => node.Name);

        foreach (string name in names)
        {
            ring.AddNode(new CacheNode(name));
        }

        return ring;
    }

    private static Dictionary<string, string> CaptureRouting(
        ConsistentHashRing<CacheNode> ring)
    {
        return Enumerable.Range(0, 10_000)
            .ToDictionary(
                i => $"key-{i}",
                i => ring.GetNode($"key-{i}").Name);
    }
}
