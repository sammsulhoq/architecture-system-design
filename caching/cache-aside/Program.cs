
using CacheAsidePattern;

string databasePath = args.Length > 0
    ? args[0]
    : Path.Combine(
        Path.GetTempPath(),
        "cache-aside-demo",
        "products.db");

var repository = new SqliteProductRepository(databasePath);

var service = new ProductService(repository);

const string productId = "product-101";

Console.WriteLine("CACHE-ASIDE SIMULATION");
Console.WriteLine("======================");
Console.WriteLine(
    $"Database: {Path.GetFullPath(databasePath)}");

// Persist initial product data.
service.SaveProduct(
    new Product(productId, "Mechanical Keyboard", 5_000));

Console.WriteLine("\n1. FIRST READ — CACHE MISS");

var first = service.GetProduct(productId);

AssertCondition(
    first?.Name == "Mechanical Keyboard",
    "Product retrieved from persistent storage");

AssertCondition(
    repository.ReadCount == 1,
    "One database read performed");

Console.WriteLine("\n2. SECOND READ — CACHE HIT");

var second = service.GetProduct(productId);

AssertCondition(
    second == first,
    "Cached product returned");

AssertCondition(
    repository.ReadCount == 1,
    "No additional database read");

Console.WriteLine("\n3. PRODUCT UPDATE — INVALIDATION");

service.SaveProduct(
    new Product(productId, "Wireless Keyboard", 6_000));

AssertCondition(
    service.CachedProductCount == 0,
    "Outdated cache entry invalidated");

Console.WriteLine("\n4. READ AFTER UPDATE — CACHE MISS");

var updated = service.GetProduct(productId);

AssertCondition(
    updated?.Name == "Wireless Keyboard",
    "Latest persisted value returned");

AssertCondition(
    updated?.PriceInMinorUnits == 6_000,
    "Updated price returned");

AssertCondition(
    repository.ReadCount == 2,
    "Updated value loaded from database");

Console.WriteLine("\n5. REPEATED READ — CACHE HIT");

service.GetProduct(productId);

AssertCondition(
    repository.ReadCount == 2,
    "Updated value served from cache");

Console.WriteLine("\n6. PERSISTENCE VALIDATION");

var freshRepository =
    new SqliteProductRepository(databasePath);

var freshService =
    new ProductService(freshRepository);

var persisted = freshService.GetProduct(productId);

AssertCondition(
    persisted == updated,
    "Product survives creation of a new cache instance");

Console.WriteLine("\n--- Cache Stampede Prevention ---");

var concurrentRepository = new SqliteProductRepository(databasePath);
var concurrentService = new ProductService(concurrentRepository);

var concurrentProduct = new Product(
    "product-concurrent",
    "USB-C Docking Station",
    12999);

concurrentService.SaveProduct(concurrentProduct);

const int requestCount = 100;

var readsBefore = concurrentRepository.ReadCount;
var results = new Product?[requestCount];

Parallel.For(0, requestCount, index =>
{
    results[index] =
        concurrentService.GetProduct(concurrentProduct.Id);
});

var databaseReads =
    concurrentRepository.ReadCount - readsBefore;

AssertCondition(
    results.All(product => product == concurrentProduct),
    "All concurrent requests returned the correct product");

AssertCondition(
    databaseReads == 1,
    "Concurrent requests resulted in only one database read");

Console.WriteLine($"Total requests : {requestCount}");
Console.WriteLine($"Database reads : {databaseReads}");

concurrentService.ClearCache();

AssertCondition(
    concurrentService.CachedEntryCount == 0,
    "Cache clearing completed successfully");

Console.WriteLine("\n--- Cache Statistics ---");

var metricsRepository =
    new SqliteProductRepository(databasePath);

var metricsService =
    new ProductService(metricsRepository);

var metricsProduct = new Product(
    "product-metrics",
    "Mechanical Keyboard",
    5999);

metricsService.SaveProduct(metricsProduct);

// One cache miss followed by 99 cache hits.
for (var i = 0; i < 100; i++)
{
    metricsService.GetProduct(metricsProduct.Id);
}

var statistics = metricsService.GetStatistics();

Console.WriteLine(
    $"Total requests          : {statistics.TotalRequests}");

Console.WriteLine(
    $"Cache hits              : {statistics.Hits}");

Console.WriteLine(
    $"Cache misses            : {statistics.Misses}");

Console.WriteLine(
    $"Negative hits           : {statistics.NegativeHits}");

Console.WriteLine(
    $"Expirations             : {statistics.Expirations}");

Console.WriteLine(
    $"Database reads          : {statistics.DatabaseReads}");

Console.WriteLine(
    $"Invalidations           : {statistics.Invalidations}");

Console.WriteLine(
    $"Hit ratio               : {statistics.HitRatio:P2}");

Console.WriteLine(
    $"Database avoidance ratio: {statistics.DatabaseAvoidanceRatio:P2}");

AssertCondition(
    statistics.TotalRequests == 100,
    "Total request count is correct");

AssertCondition(
    statistics.Hits == 99,
    "Cache hit count is correct");

AssertCondition(
    statistics.Misses == 1,
    "Cache miss count is correct");

AssertCondition(
    statistics.DatabaseReads == 1,
    "Database read count is correct");

AssertCondition(
    Math.Abs(statistics.HitRatio - 0.99) < 0.000001,
    "Cache hit ratio is correct");

AssertCondition(
    metricsRepository.ReadCount == statistics.DatabaseReads,
    "Cache metrics agree with repository metrics");

Console.WriteLine("\nAll validations passed.");

static void AssertCondition(
    bool condition,
    string message)
{
    if (!condition)
    {
        throw new InvalidOperationException(message);
    }

    Console.WriteLine($"PASS: {message}");
}
