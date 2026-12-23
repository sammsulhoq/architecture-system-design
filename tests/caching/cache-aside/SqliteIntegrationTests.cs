using CacheAsidePattern;
using Xunit;

namespace CacheAside.Tests;

public sealed class SqliteIntegrationTests : IDisposable
{
    private readonly string _directory = Path.Combine(
        Path.GetTempPath(),
        "cache-aside-tests",
        Guid.NewGuid().ToString("N"));

    private string DatabasePath =>
        Path.Combine(_directory, "products.db");

    [Fact]
    public void ProductShouldPersistAcrossServiceInstances()
    {
        var repository = new SqliteProductRepository(
            DatabasePath);

        var service = new ProductService(repository);

        var product = new Product(
            "p-201", "USB-C Hub", 4999);

        service.SaveProduct(product);

        var newRepository = new SqliteProductRepository(
            DatabasePath);

        var newService = new ProductService(newRepository);

        Assert.Equal(product,
            newService.GetProduct(product.Id));

        Assert.Equal(1L, newRepository.ReadCount);
    }

    [Fact]
    public void UpdatedProductShouldBePersistedAndReloaded()
    {
        var repository = new SqliteProductRepository(
            DatabasePath);

        var service = new ProductService(repository);

        var product = new Product(
            "p-202", "Monitor", 29999);

        service.SaveProduct(product);
        service.GetProduct(product.Id);

        var updated = product with
        {
            PriceInMinorUnits = 31999
        };

        service.SaveProduct(updated);

        Assert.Equal(updated,
            service.GetProduct(product.Id));

        var newRepository = new SqliteProductRepository(
            DatabasePath);

        Assert.Equal(updated,
            newRepository.GetById(product.Id));
    }

    public void Dispose()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }
}