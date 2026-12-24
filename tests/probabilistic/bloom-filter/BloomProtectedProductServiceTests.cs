using BloomFilterDemo;
using Xunit;

namespace BloomFilterDemo.Tests;

public sealed class BloomProtectedProductServiceTests
{
    private readonly InMemoryProductRepository _repository =
        new();

    private readonly Product _product =
        new("product-101", "Mechanical Keyboard");

    // Service behaviour and consistency

    [Fact]
    public void ServiceShouldLoadExistingDatabaseMembership()
    {
        _repository.Upsert(_product);

        var service = new BloomProtectedProductService(
            _repository, 1000);

        Assert.Equal(
            1L,
            service.GetFilterStatistics().InsertionAttempts);

        Assert.Equal(
            _product,
            service.GetProduct(_product.Id));
    }

    [Fact]
    public void DefinitelyAbsentKeyShouldAvoidRepositoryAccess()
    {
        var service = new BloomProtectedProductService(
            _repository, 1000);

        Assert.Null(service.GetProduct("missing"));

        Assert.Equal(0L, _repository.ReadCount);

        Assert.Equal(
            1L,
            service.GetLookupStatistics().RejectedRequests);
    }

    [Fact]
    public void ExistingKeyShouldReachRepository()
    {
        _repository.Upsert(_product);

        var service = new BloomProtectedProductService(
            _repository, 1000);

        Assert.Equal(
            _product,
            service.GetProduct(_product.Id));

        Assert.Equal(1L, _repository.ReadCount);
    }

    [Fact]
    public void FalsePositiveShouldBeResolvedByRepository()
    {
        _repository.Upsert(_product);

        // A saturated one-bit filter guarantees
        // that every candidate passes membership checking.

        var service = new BloomProtectedProductService(
            _repository, 1, 0.99);

        Assert.Null(service.GetProduct("missing"));

        var statistics = service.GetLookupStatistics();

        Assert.Equal(1L, _repository.ReadCount);
        Assert.Equal(1L, statistics.ForwardedRequests);
        Assert.Equal(1L, statistics.ForwardedMisses);
        Assert.Equal(0L, statistics.RejectedRequests);
    }

    [Fact]
    public void NewProductShouldBecomeRecognizable()
    {
        var service = new BloomProtectedProductService(
            _repository, 1000);

        Assert.Null(service.GetProduct(_product.Id));

        service.SaveProduct(_product);

        Assert.Equal(
            _product,
            service.GetProduct(_product.Id));
    }

    [Fact]
    public void UpdatedProductShouldReturnLatestValue()
    {
        var service = new BloomProtectedProductService(
            _repository, 1000);

        service.SaveProduct(_product);

        var updated = _product with
        {
            Name = "Wireless Mechanical Keyboard"
        };

        service.SaveProduct(updated);

        Assert.Equal(
            updated,
            service.GetProduct(updated.Id));
    }

    [Fact]
    public void RestartedServiceShouldReconstructMembership()
    {
        var firstService =
            new BloomProtectedProductService(
                _repository, 1000);

        firstService.SaveProduct(_product);

        var restartedService =
            new BloomProtectedProductService(
                _repository, 1000);

        Assert.Equal(
            _product,
            restartedService.GetProduct(_product.Id));

        Assert.Equal(
            1L,
            restartedService
                .GetFilterStatistics()
                .InsertionAttempts);
    }

    // Failure handling

    [Fact]
    public void FailedWriteShouldNotReturnNonexistentProduct()
    {
        var service = new BloomProtectedProductService(
            _repository, 1, 0.99);

        _repository.FailWrites = true;

        Assert.Throws<InvalidOperationException>(
            () => service.SaveProduct(_product));

        // Membership was updated before the failed write.

        Assert.Equal(
            1L,
            service.GetFilterStatistics().InsertionAttempts);

        Assert.Null(
            service.GetProduct(_product.Id));

        Assert.Equal(1L, _repository.ReadCount);

        Assert.Equal(
            1L,
            service.GetLookupStatistics().ForwardedMisses);
    }

    [Fact]
    public void RepositoryReadFailureShouldNotBeTreatedAsMissing()
    {
        _repository.Upsert(_product);

        var service = new BloomProtectedProductService(
            _repository, 1000);

        _repository.FailReads = true;

        Assert.Throws<InvalidOperationException>(
            () => service.GetProduct(_product.Id));

        var statistics = service.GetLookupStatistics();

        Assert.Equal(1L, statistics.ForwardedRequests);
        Assert.Equal(0L, statistics.ForwardedMisses);

        _repository.FailReads = false;

        Assert.Equal(
            _product,
            service.GetProduct(_product.Id));
    }

    // Observability and concurrency

    [Fact]
    public void LookupStatisticsShouldRepresentRequestOutcomes()
    {
        var service = new BloomProtectedProductService(
            _repository, 1, 0.99);

        // Definitive rejection from an empty filter.
        service.GetProduct("missing-before");

        // Saturate the one-bit filter.
        service.SaveProduct(_product);

        // Successful database lookup.
        service.GetProduct(_product.Id);

        // False-positive membership lookup.
        service.GetProduct("missing-after");

        var statistics = service.GetLookupStatistics();

        Assert.Equal(3L, statistics.TotalRequests);
        Assert.Equal(1L, statistics.RejectedRequests);
        Assert.Equal(2L, statistics.ForwardedRequests);
        Assert.Equal(1L, statistics.ForwardedMisses);

        Assert.Equal(
            1.0 / 3.0,
            statistics.DatabaseAvoidanceRatio,
            6);

        Assert.Equal(
            0.5,
            statistics.ObservedFalsePositiveRate,
            6);
    }

    [Fact]
    public void ConcurrentCreationAndLookupShouldPreserveRecords()
    {
        const int itemCount = 2000;

        var service = new BloomProtectedProductService(
            _repository, itemCount);

        var incorrectResults = 0;

        Parallel.For(0, itemCount, i =>
        {
            var product = new Product(
                $"product-{i}",
                $"Product {i}");

            service.SaveProduct(product);

            if (service.GetProduct(product.Id) != product)
            {
                Interlocked.Increment(
                    ref incorrectResults);
            }
        });

        var statistics = service.GetLookupStatistics();

        Assert.Equal(0, incorrectResults);

        Assert.Equal(
            (long)itemCount,
            statistics.ForwardedRequests);

        Assert.Equal(0L, statistics.RejectedRequests);
        Assert.Equal(0L, statistics.ForwardedMisses);
    }
}