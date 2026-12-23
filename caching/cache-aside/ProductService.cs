using System.Collections.Concurrent;

namespace CacheAsidePattern;

internal sealed class ProductService
{
    private readonly IProductRepository _repository;

    private readonly ConcurrentDictionary<string, CacheEntry> _cache =
        new(StringComparer.Ordinal);

    private readonly StripedLock _stripedLock;
    private readonly TimeProvider _timeProvider;
    private readonly TimeSpan _positiveTtl;
    private readonly TimeSpan _negativeTtl;

    public int CachedEntryCount => _cache.Count;

    public int CachedProductCount =>
        _cache.Values.Count(entry => entry.Product is not null);

    private readonly CacheMetrics _metrics = new();

    public CacheStatistics GetStatistics() =>
        _metrics.GetSnapshot();

    public ProductService(
        IProductRepository repository,
        TimeSpan? positiveTtl = null,
        TimeSpan? negativeTtl = null,
        TimeProvider? timeProvider = null,
        int lockStripeCount = 64)
    {
        ArgumentNullException.ThrowIfNull(repository);

        _repository = repository;
        _timeProvider = timeProvider ?? TimeProvider.System;

        _positiveTtl = positiveTtl ?? TimeSpan.FromMinutes(5);
        _negativeTtl = negativeTtl ?? TimeSpan.FromSeconds(30);

        if (_positiveTtl <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(positiveTtl));
        }

        if (_negativeTtl <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(negativeTtl));
        }

        _stripedLock = new StripedLock(lockStripeCount);
    }

    public Product? GetProduct(string id)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);

        lock (_stripedLock.GetLock(id))
        {
            if (_cache.TryGetValue(id, out var entry))
            {
                var elapsed =
                    _timeProvider.GetElapsedTime(entry.Timestamp);

                if (elapsed < entry.Ttl)
                {
                    if (entry.Product is null)
                    {
                        _metrics.RecordNegativeHit();
                    }
                    else
                    {
                        _metrics.RecordHit();
                    }

                    return entry.Product;
                }

                _cache.TryRemove(id, out _);
                _metrics.RecordExpiration();
            }

            _metrics.RecordMiss();
            _metrics.RecordDatabaseRead();

            var product = _repository.GetById(id);

            var ttl = product is null
                ? _negativeTtl
                : _positiveTtl;

            _cache[id] = new CacheEntry(
                product,
                _timeProvider.GetTimestamp(),
                ttl);

            return product;
        }
    }

    public void SaveProduct(Product product)
    {
        ArgumentNullException.ThrowIfNull(product);
        ArgumentException.ThrowIfNullOrWhiteSpace(product.Id);

        lock (_stripedLock.GetLock(product.Id))
        {
            _repository.Upsert(product);

            if (_cache.TryRemove(product.Id, out _))
            {
                _metrics.RecordInvalidation();
            }
        }
    }

    public bool Invalidate(string id)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);

        lock (_stripedLock.GetLock(id))
        {
            var removed = _cache.TryRemove(id, out _);

            if (removed)
            {
                _metrics.RecordInvalidation();
            }

            return removed;
        }
    }

    public void ClearCache()
    {
        _stripedLock.ExecuteWithAllLocks(() =>
        {
            var count = _cache.Count;

            _cache.Clear();

            _metrics.RecordInvalidations(count);
        });
    }
}