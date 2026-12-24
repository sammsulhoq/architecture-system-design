using BloomFilterDemo;
using Xunit;

namespace BloomFilterDemo.Tests;

public sealed class SqliteIntegrationTests : IDisposable
{
    private readonly string _directory = Path.Combine(
        Path.GetTempPath(),
        "bloom-filter-tests",
        Guid.NewGuid().ToString("N"));

    private string DatabasePath =>
        Path.Combine(_directory, "products.db");

    [Fact]
    public void ExistingDatabaseShouldInitializeFilterCorrectly()
    {
        var repository = new SqliteProductRepository(
            DatabasePath);

        for (var i = 0; i < 100; i++)
        {
            repository.Upsert(new Product(
                $"product-{i}",
                $"Product {i}"));
        }

        var service = new BloomProtectedProductService(
            repository, 100);

        for (var i = 0; i < 100; i++)
        {
            var expected = new Product(
                $"product-{i}",
                $"Product {i}");

            Assert.Equal(
                expected,
                service.GetProduct(expected.Id));
        }

        Assert.Equal(
            100L,
            service.GetFilterStatistics().InsertionAttempts);

        Assert.Equal(
            0L,
            service.GetLookupStatistics().RejectedRequests);
    }

    [Fact]
    public void PersistedProductShouldSurviveServiceRestart()
    {
        var repository = new SqliteProductRepository(
            DatabasePath);

        var firstService =
            new BloomProtectedProductService(
                repository, 1000);

        var product = new Product(
            "product-201",
            "USB-C Docking Station");

        firstService.SaveProduct(product);

        var restartedRepository =
            new SqliteProductRepository(DatabasePath);

        var restartedService =
            new BloomProtectedProductService(
                restartedRepository, 1000);

        Assert.Equal(
            product,
            restartedService.GetProduct(product.Id));

        Assert.Equal(
            1L,
            restartedRepository.ReadCount);
    }

    public void Dispose()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(
                _directory,
                recursive: true);
        }
    }
}