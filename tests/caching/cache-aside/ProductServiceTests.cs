using CacheAsidePattern;
using Xunit;

namespace CacheAside.Tests;

public sealed class ProductServiceTests
{
    private readonly InMemoryProductRepository _repository = new();

    private readonly TestTimeProvider _clock = new();

    private readonly ProductService _service;

    private readonly Product _product =
        new("p-101", "Mechanical Keyboard", 5999);

    public ProductServiceTests()
    {
        _service = new ProductService(
            _repository,
            positiveTtl: TimeSpan.FromMinutes(5),
            negativeTtl: TimeSpan.FromSeconds(30),
            timeProvider: _clock);
    }

    // Basic cache behaviour

    [Fact]
    public void FirstRequestShouldReadFromRepository()
    {
        _repository.Upsert(_product);

        var result = _service.GetProduct(_product.Id);

        Assert.Equal(_product, result);
        Assert.Equal(1L, _repository.ReadCount);
        Assert.Equal(1, _service.CachedEntryCount);
    }

    [Fact]
    public void RepeatedRequestsShouldUseCache()
    {
        _repository.Upsert(_product);

        _service.GetProduct(_product.Id);
        _service.GetProduct(_product.Id);
        _service.GetProduct(_product.Id);

        Assert.Equal(1L, _repository.ReadCount);
    }

    [Fact]
    public void DifferentKeysShouldBeCachedIndependently()
    {
        var second = new Product("p-102", "Mouse", 1999);

        _repository.Upsert(_product);
        _repository.Upsert(second);

        Assert.Equal(_product,
            _service.GetProduct(_product.Id));

        Assert.Equal(second,
            _service.GetProduct(second.Id));

        Assert.Equal(2, _service.CachedEntryCount);
        Assert.Equal(2L, _repository.ReadCount);
    }

    // TTL behaviour

    [Fact]
    public void EntryShouldRemainValidBeforeExpiration()
    {
        _repository.Upsert(_product);

        _service.GetProduct(_product.Id);

        _clock.Advance(TimeSpan.FromSeconds(299));

        Assert.Equal(_product,
            _service.GetProduct(_product.Id));

        Assert.Equal(1L, _repository.ReadCount);
    }

    [Fact]
    public void EntryShouldExpireAtExactTtlBoundary()
    {
        _repository.Upsert(_product);

        _service.GetProduct(_product.Id);

        _clock.Advance(TimeSpan.FromMinutes(5));

        _service.GetProduct(_product.Id);

        Assert.Equal(2L, _repository.ReadCount);
        Assert.Equal(
            1L, _service.GetStatistics().Expirations);
    }

    [Fact]
    public void ExpiredEntryShouldReturnLatestData()
    {
        _repository.Upsert(_product);

        _service.GetProduct(_product.Id);

        var updated = _product with
        {
            Name = "Updated Keyboard"
        };

        _repository.Upsert(updated);

        _clock.Advance(TimeSpan.FromMinutes(5));

        Assert.Equal(updated,
            _service.GetProduct(_product.Id));
    }

    [Fact]
    public void CacheHitShouldNotExtendAbsoluteTtl()
    {
        _repository.Upsert(_product);

        _service.GetProduct(_product.Id);

        _clock.Advance(TimeSpan.FromMinutes(4));

        _service.GetProduct(_product.Id);

        _clock.Advance(TimeSpan.FromMinutes(1));

        _service.GetProduct(_product.Id);

        Assert.Equal(2L, _repository.ReadCount);
    }

    // Negative caching

    [Fact]
    public void MissingProductShouldReturnNull()
    {
        Assert.Null(_service.GetProduct("missing"));

        Assert.Equal(1L, _repository.ReadCount);
    }

    [Fact]
    public void RepeatedMissingRequestsShouldUseNegativeCache()
    {
        Assert.Null(_service.GetProduct("missing"));
        Assert.Null(_service.GetProduct("missing"));
        Assert.Null(_service.GetProduct("missing"));

        Assert.Equal(1L, _repository.ReadCount);

        Assert.Equal(
            2L, _service.GetStatistics().NegativeHits);
    }

    [Fact]
    public void NegativeCacheShouldExpireIndependently()
    {
        _service.GetProduct("missing");

        _clock.Advance(TimeSpan.FromSeconds(30));

        _service.GetProduct("missing");

        Assert.Equal(2L, _repository.ReadCount);

        Assert.Equal(
            1L, _service.GetStatistics().Expirations);
    }

    [Fact]
    public void CreatingProductShouldInvalidateNegativeCache()
    {
        Assert.Null(_service.GetProduct(_product.Id));

        _service.SaveProduct(_product);

        Assert.Equal(_product,
            _service.GetProduct(_product.Id));

        Assert.Equal(2L, _repository.ReadCount);
    }

    // Data consistency

    [Fact]
    public void SavingProductShouldInvalidateExistingEntry()
    {
        _service.SaveProduct(_product);

        _service.GetProduct(_product.Id);

        var updated = _product with
        {
            PriceInMinorUnits = 6999
        };

        _service.SaveProduct(updated);

        Assert.Equal(0, _service.CachedEntryCount);

        Assert.Equal(updated,
            _service.GetProduct(_product.Id));
    }

    [Fact]
    public void ExplicitInvalidationShouldForceRepositoryRead()
    {
        _repository.Upsert(_product);

        _service.GetProduct(_product.Id);

        Assert.True(_service.Invalidate(_product.Id));

        _service.GetProduct(_product.Id);

        Assert.Equal(2L, _repository.ReadCount);
    }

    [Fact]
    public void InvalidatingUnknownKeyShouldReturnFalse()
    {
        Assert.False(_service.Invalidate("unknown"));

        Assert.Equal(
            0L, _service.GetStatistics().Invalidations);
    }

    [Fact]
    public void ClearCacheShouldRemovePositiveAndNegativeEntries()
    {
        _repository.Upsert(_product);

        _service.GetProduct(_product.Id);
        _service.GetProduct("missing");

        Assert.Equal(2, _service.CachedEntryCount);

        _service.ClearCache();

        Assert.Equal(0, _service.CachedEntryCount);

        Assert.Equal(
            2L, _service.GetStatistics().Invalidations);
    }

    // Failure scenarios

    [Fact]
    public void RepositoryFailureShouldNotBeCached()
    {
        _repository.Upsert(_product);

        _repository.FailReads = true;

        Assert.Throws<InvalidOperationException>(() =>
            _service.GetProduct(_product.Id));

        Assert.Equal(0, _service.CachedEntryCount);

        _repository.FailReads = false;

        Assert.Equal(_product,
            _service.GetProduct(_product.Id));

        Assert.Equal(2L, _repository.ReadCount);
    }

    [Fact]
    public void FailedWriteShouldPreserveExistingCache()
    {
        _repository.Upsert(_product);

        _service.GetProduct(_product.Id);

        _repository.FailWrites = true;

        var updated = _product with
        {
            PriceInMinorUnits = 7999
        };

        Assert.Throws<InvalidOperationException>(() =>
            _service.SaveProduct(updated));

        Assert.Equal(_product,
            _service.GetProduct(_product.Id));

        Assert.Equal(1L, _repository.ReadCount);
    }

    [Fact]
    public void ExpiredEntryShouldNotBeReturnedOnReadFailure()
    {
        _repository.Upsert(_product);

        _service.GetProduct(_product.Id);

        _clock.Advance(TimeSpan.FromMinutes(5));

        _repository.FailReads = true;

        Assert.Throws<InvalidOperationException>(() =>
            _service.GetProduct(_product.Id));

        Assert.Equal(0, _service.CachedEntryCount);
    }

    // Concurrency

    [Fact]
    public void ConcurrentRequestsShouldTriggerSingleDatabaseRead()
    {
        _repository.Upsert(_product);

        const int requestCount = 1000;

        var results = new Product?[requestCount];

        Parallel.For(0, requestCount, index =>
        {
            results[index] =
                _service.GetProduct(_product.Id);
        });

        Assert.All(results, result =>
            Assert.Equal(_product, result));

        Assert.Equal(1L, _repository.ReadCount);

        Assert.Equal(
            999L, _service.GetStatistics().Hits);
    }

    [Fact]
    public void ConcurrentMissingRequestsShouldUseNegativeCache()
    {
        const int requestCount = 1000;

        var results = new Product?[requestCount];

        Parallel.For(0, requestCount, index =>
        {
            results[index] =
                _service.GetProduct("missing");
        });

        Assert.All(results, result => Assert.Null(result));

        Assert.Equal(1L, _repository.ReadCount);

        Assert.Equal(
            999L, _service.GetStatistics().NegativeHits);
    }

    [Fact]
    public void ConcurrentRequestsForExpiredEntryShouldRefreshOnce()
    {
        _repository.Upsert(_product);

        _service.GetProduct(_product.Id);

        _clock.Advance(TimeSpan.FromMinutes(5));

        Parallel.For(0, 1000, _ =>
        {
            _service.GetProduct(_product.Id);
        });

        Assert.Equal(2L, _repository.ReadCount);

        Assert.Equal(
            1L, _service.GetStatistics().Expirations);
    }

    // Observability

    [Fact]
    public void StatisticsShouldAccuratelyRepresentRequests()
    {
        _repository.Upsert(_product);

        _service.GetProduct(_product.Id);
        _service.GetProduct(_product.Id);

        _service.GetProduct("missing");
        _service.GetProduct("missing");

        var statistics = _service.GetStatistics();

        Assert.Equal(4L, statistics.TotalRequests);
        Assert.Equal(1L, statistics.Hits);
        Assert.Equal(2L, statistics.Misses);
        Assert.Equal(1L, statistics.NegativeHits);
        Assert.Equal(2L, statistics.DatabaseReads);
        Assert.Equal(0.5, statistics.HitRatio, 6);
        Assert.Equal(0.5,
            statistics.DatabaseAvoidanceRatio, 6);
    }

    [Fact]
    public void EmptyStatisticsShouldNotDivideByZero()
    {
        var statistics = _service.GetStatistics();

        Assert.Equal(0L, statistics.TotalRequests);
        Assert.Equal(0.0, statistics.HitRatio);
        Assert.Equal(0.0, statistics.DatabaseAvoidanceRatio);
    }
}