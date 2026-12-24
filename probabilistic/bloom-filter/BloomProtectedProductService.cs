namespace BloomFilterDemo;

internal sealed class BloomProtectedProductService
{
    private readonly IProductRepository _repository;

    private readonly BloomFilter _filter;

    private long _rejectedRequests;

    private long _forwardedRequests;

    private long _forwardedMisses;

    public BloomProtectedProductService(
        IProductRepository repository,
        int expectedItemCount,
        double falsePositiveProbability = 0.01)
    {
        ArgumentNullException.ThrowIfNull(repository);

        _repository = repository;

        _filter = new BloomFilter(
            expectedItemCount,
            falsePositiveProbability);

        InitializeFilter();
    }

    private void InitializeFilter()
    {
        var existingIds = _repository.GetAllIds();

        foreach (var id in existingIds)
        {
            _filter.Add(id);
        }
    }

    public Product? GetProduct(string id)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);

        if (!_filter.MightContain(id))
        {
            Interlocked.Increment(
                ref _rejectedRequests);

            return null;
        }

        Interlocked.Increment(
            ref _forwardedRequests);

        var product = _repository.GetById(id);

        if (product is null)
        {
            Interlocked.Increment(
                ref _forwardedMisses);
        }

        return product;
    }

    public void SaveProduct(Product product)
    {
        ArgumentNullException.ThrowIfNull(product);

        ArgumentException.ThrowIfNullOrWhiteSpace(
            product.Id);

        ArgumentException.ThrowIfNullOrWhiteSpace(
            product.Name);

        // Update membership before persisting the record.
        _filter.Add(product.Id);

        _repository.Upsert(product);
    }

    public BloomLookupStatistics GetLookupStatistics()
    {
        return new BloomLookupStatistics(
            Interlocked.Read(ref _rejectedRequests),
            Interlocked.Read(ref _forwardedRequests),
            Interlocked.Read(ref _forwardedMisses));
    }

    public BloomFilterStatistics GetFilterStatistics()
    {
        return _filter.GetStatistics();
    }
}