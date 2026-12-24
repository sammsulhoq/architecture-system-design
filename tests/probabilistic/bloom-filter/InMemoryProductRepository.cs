using System.Collections.Concurrent;
using BloomFilterDemo;

namespace BloomFilterDemo.Tests;

internal sealed class InMemoryProductRepository
    : IProductRepository
{
    private readonly ConcurrentDictionary<string, Product> _products =
        new(StringComparer.Ordinal);

    private long _readCount;

    public long ReadCount =>
        Interlocked.Read(ref _readCount);

    public bool FailReads { get; set; }

    public bool FailWrites { get; set; }

    public Product? GetById(string id)
    {
        Interlocked.Increment(ref _readCount);

        if (FailReads)
        {
            throw new InvalidOperationException(
                "Simulated repository read failure");
        }

        return _products.TryGetValue(id, out var product)
            ? product
            : null;
    }

    public void Upsert(Product product)
    {
        if (FailWrites)
        {
            throw new InvalidOperationException(
                "Simulated repository write failure");
        }

        _products[product.Id] = product;
    }

    public IReadOnlyList<string> GetAllIds()
    {
        return _products.Keys.ToArray();
    }
}