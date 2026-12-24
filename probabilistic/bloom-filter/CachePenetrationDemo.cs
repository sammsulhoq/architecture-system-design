namespace BloomFilterDemo;

internal static class CachePenetrationDemo
{
    public static void Run()
    {
        const int existingProductCount = 1000;
        const int missingProductCount = 10000;

        var directory = Path.Combine(
            Path.GetTempPath(),
            "bloom-filter-demo",
            Guid.NewGuid().ToString("N"));

        Directory.CreateDirectory(directory);

        var databasePath = Path.Combine(
            directory, "products.db");

        try
        {
            Console.WriteLine(
                "\n--- Cache Penetration Prevention ---");

            var repository =
                new SqliteProductRepository(databasePath);

            // Populate the persistent data source.

            for (var i = 0; i < existingProductCount; i++)
            {
                repository.Upsert(new Product(
                    $"product-{i}",
                    $"Product {i}"));
            }

            var service =
                new BloomProtectedProductService(
                    repository,
                    existingProductCount,
                    falsePositiveProbability: 0.01);

            var filterStatistics =
                service.GetFilterStatistics();

            Check(
                filterStatistics.InsertionAttempts
                    == existingProductCount,
                "Filter initialized from database");

            // Baseline: direct database lookups.

            var readsBefore = repository.ReadCount;

            var baselineFound = 0;

            for (var i = 0; i < existingProductCount; i++)
            {
                if (repository.GetById(
                        $"product-{i}") is not null)
                {
                    baselineFound++;
                }
            }

            for (var i = 0; i < missingProductCount; i++)
            {
                if (repository.GetById(
                        $"missing-{i}") is not null)
                {
                    baselineFound++;
                }
            }

            var baselineReads =
                repository.ReadCount - readsBefore;

            // Repeat using Bloom Filter protection.

            readsBefore = repository.ReadCount;

            var protectedFound = 0;

            for (var i = 0; i < existingProductCount; i++)
            {
                var expected = new Product(
                    $"product-{i}",
                    $"Product {i}");

                var actual =
                    service.GetProduct(expected.Id);

                if (actual != expected)
                {
                    throw new InvalidOperationException(
                        $"Existing product was not returned: " +
                        expected.Id);
                }

                protectedFound++;
            }

            for (var i = 0; i < missingProductCount; i++)
            {
                if (service.GetProduct(
                        $"missing-{i}") is not null)
                {
                    throw new InvalidOperationException(
                        "Unexpected product returned.");
                }
            }

            var protectedReads =
                repository.ReadCount - readsBefore;

            var statistics =
                service.GetLookupStatistics();

            Check(
                baselineFound == protectedFound,
                "Both approaches return identical product counts");

            Check(
                protectedFound == existingProductCount,
                "No existing products were incorrectly rejected");

            Check(
                protectedReads < baselineReads,
                "Bloom Filter reduces database reads");

            Check(
                statistics.ForwardedRequests == protectedReads,
                "Forwarded requests agree with database reads");

            Console.WriteLine(
                $"\nExisting products   : {existingProductCount:N0}");

            Console.WriteLine(
                $"Missing-key requests: {missingProductCount:N0}");

            Console.WriteLine(
                $"Total requests      : {statistics.TotalRequests:N0}");

            Console.WriteLine(
                $"Direct DB reads     : {baselineReads:N0}");

            Console.WriteLine(
                $"Protected DB reads  : {protectedReads:N0}");

            Console.WriteLine(
                $"Rejected requests   : {statistics.RejectedRequests:N0}");

            Console.WriteLine(
                $"Forwarded misses    : {statistics.ForwardedMisses:N0}");

            Console.WriteLine(
                $"DB avoidance ratio  : {statistics.DatabaseAvoidanceRatio:P2}");

            Console.WriteLine(
                $"Observed FPR        : " +
                $"{statistics.ObservedFalsePositiveRate:P2}");

            // Validate new product creation.

            Console.WriteLine(
                "\n--- Membership Synchronization ---");

            const string newProductId = "new-product";

            Check(
                service.GetProduct(newProductId) is null,
                "New product does not exist initially");

            var newProduct = new Product(
                newProductId,
                "Newly Created Product");

            service.SaveProduct(newProduct);

            Check(
                service.GetProduct(newProductId) == newProduct,
                "New product is recognized after creation");

            // Validate reconstruction after service restart.

            var restartedService =
                new BloomProtectedProductService(
                    repository,
                    expectedItemCount: 2000);

            Check(
                restartedService.GetProduct(newProductId)
                    == newProduct,
                "Filter reconstructed correctly after restart");
        }
        finally
        {
            if (Directory.Exists(directory))
            {
                Directory.Delete(
                    directory, recursive: true);
            }
        }
    }

    private static void Check(
        bool condition,
        string message)
    {
        if (!condition)
        {
            throw new InvalidOperationException(message);
        }

        Console.WriteLine($"PASS: {message}");
    }
}