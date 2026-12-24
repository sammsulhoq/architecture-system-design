using BloomFilterDemo;
using Xunit;

namespace BloomFilterDemo.Tests;

public sealed class BloomFilterTests
{
    // Configuration and input validation

    [Fact]
    public void FilterShouldCalculateExpectedParameters()
    {
        var filter = new BloomFilter(1000, 0.01);

        Assert.Equal(1000, filter.ExpectedItemCount);
        Assert.Equal(9586, filter.BitCount);
        Assert.Equal(7, filter.HashFunctionCount);
        Assert.Equal(1199L, filter.EstimatedStorageBytes);
    }

    [Fact]
    public void InvalidCapacityShouldBeRejected()
    {
        foreach (var capacity in new[] { 0, -1, -100 })
        {
            Assert.Throws<ArgumentOutOfRangeException>(
                () => new BloomFilter(capacity));
        }
    }

    [Fact]
    public void InvalidProbabilityShouldBeRejected()
    {
        var probabilities = new[]
        {
            0.0,
            -0.01,
            1.0,
            1.5,
            double.NaN,
            double.PositiveInfinity,
            double.NegativeInfinity
        };

        foreach (var probability in probabilities)
        {
            Assert.Throws<ArgumentOutOfRangeException>(
                () => new BloomFilter(1000, probability));
        }
    }

    [Fact]
    public void ExcessiveBitArraySizeShouldBeRejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => new BloomFilter(
                int.MaxValue, 0.0001));
    }

    [Fact]
    public void NullInputShouldBeRejected()
    {
        var filter = new BloomFilter(1000);

        Assert.Throws<ArgumentNullException>(
            () => filter.Add(null!));

        Assert.Throws<ArgumentNullException>(
            () => filter.MightContain(null!));
    }

    // Membership and hashing

    [Fact]
    public void EmptyFilterShouldRejectMembership()
    {
        var filter = new BloomFilter(1000);

        Assert.False(filter.MightContain("product-1"));
        Assert.False(filter.MightContain("product-2"));
    }

    [Fact]
    public void InsertedElementsShouldAlwaysBeRecognized()
    {
        var filter = new BloomFilter(1000);

        var keys = Enumerable.Range(0, 1000)
            .Select(i => $"product-{i}")
            .ToArray();

        foreach (var key in keys)
        {
            filter.Add(key);
        }

        Assert.All(keys, key =>
            Assert.True(filter.MightContain(key)));
    }

    [Fact]
    public void DuplicateInsertionShouldNotChangeOccupiedBits()
    {
        var filter = new BloomFilter(1000);

        filter.Add("product-1");

        var before = filter.GetStatistics();

        for (var i = 0; i < 100; i++)
        {
            filter.Add("product-1");
        }

        var after = filter.GetStatistics();

        Assert.Equal(
            before.SetBitCount,
            after.SetBitCount);

        Assert.Equal(101L, after.InsertionAttempts);

        Assert.True(
            filter.MightContain("product-1"));
    }

    [Fact]
    public void IdenticalInputsShouldProduceDeterministicResults()
    {
        var first = new BloomFilter(1000);
        var second = new BloomFilter(1000);

        for (var i = 0; i < 1000; i++)
        {
            first.Add($"product-{i}");
            second.Add($"product-{i}");
        }

        Assert.Equal(
            first.GetStatistics().SetBitCount,
            second.GetStatistics().SetBitCount);

        for (var i = 0; i < 10000; i++)
        {
            var key = $"candidate-{i}";

            Assert.Equal(
                first.MightContain(key),
                second.MightContain(key));
        }
    }

    [Fact]
    public void ObservedFalsePositiveRateShouldBeReasonable()
    {
        var filter = new BloomFilter(1000, 0.01);

        for (var i = 0; i < 1000; i++)
        {
            filter.Add($"existing-{i}");
        }

        const int absentCount = 20000;

        var falsePositives = 0;

        for (var i = 0; i < absentCount; i++)
        {
            if (filter.MightContain($"absent-{i}"))
            {
                falsePositives++;
            }
        }

        var observedRate =
            (double)falsePositives / absentCount;

        Assert.InRange(observedRate, 0.0, 0.03);
    }

    // Saturation and statistics

    [Fact]
    public void EmptyFilterShouldHaveZeroStatistics()
    {
        var filter = new BloomFilter(1000);

        var statistics = filter.GetStatistics();

        Assert.Equal(0, statistics.SetBitCount);
        Assert.Equal(filter.BitCount, statistics.UnsetBitCount);
        Assert.Equal(0L, statistics.InsertionAttempts);
        Assert.Equal(0.0, statistics.BitOccupancy);
        Assert.Equal(0.0, statistics.EstimatedDistinctItemCount);
        Assert.Equal(
            0.0,
            statistics.EstimatedFalsePositiveProbability);

        Assert.False(statistics.IsFullySaturated);
        Assert.False(statistics.IsAboveTargetProbability);
    }

    [Fact]
    public void FullySaturatedFilterShouldAcceptEveryKey()
    {
        // These parameters produce a one-bit filter.
        var filter = new BloomFilter(1, 0.99);

        Assert.Equal(1, filter.BitCount);

        filter.Add("existing");

        var statistics = filter.GetStatistics();

        Assert.True(statistics.IsFullySaturated);

        Assert.Equal(1.0, statistics.BitOccupancy);

        Assert.Equal(
            1.0,
            statistics.EstimatedFalsePositiveProbability);

        Assert.True(double.IsPositiveInfinity(
            statistics.EstimatedDistinctItemCount));

        Assert.True(filter.MightContain("unknown"));
    }

    [Fact]
    public void CapacityOverflowShouldIncreaseFalsePositiveRate()
    {
        var filter = new BloomFilter(1000, 0.01);

        for (var i = 0; i < 1000; i++)
        {
            filter.Add($"product-{i}");
        }

        var before = filter.GetStatistics();

        for (var i = 1000; i < 5000; i++)
        {
            filter.Add($"product-{i}");
        }

        var after = filter.GetStatistics();

        Assert.True(
            after.BitOccupancy > before.BitOccupancy);

        Assert.True(
            after.EstimatedFalsePositiveProbability >
            before.EstimatedFalsePositiveProbability);

        Assert.True(after.IsAboveTargetProbability);

        Assert.Equal(5000L, after.InsertionAttempts);
    }

    // Concurrency

    [Fact]
    public void ConcurrentInsertionShouldNotLoseMembership()
    {
        const int itemCount = 10000;

        var filter = new BloomFilter(itemCount);

        Parallel.For(0, itemCount, i =>
        {
            filter.Add($"product-{i}");
        });

        var falseNegatives = 0;

        Parallel.For(0, itemCount, i =>
        {
            if (!filter.MightContain($"product-{i}"))
            {
                Interlocked.Increment(
                    ref falseNegatives);
            }
        });

        Assert.Equal(0, falseNegatives);

        Assert.Equal(
            (long)itemCount,
            filter.GetStatistics().InsertionAttempts);
    }

    [Fact]
    public void ConcurrentReadsAndWritesShouldPreserveMembership()
    {
        const int itemCount = 10000;

        var filter = new BloomFilter(itemCount);

        var falseNegatives = 0;

        Parallel.For(0, itemCount, i =>
        {
            var key = $"product-{i}";

            filter.Add(key);

            if (!filter.MightContain(key))
            {
                Interlocked.Increment(
                    ref falseNegatives);
            }
        });

        var statistics = filter.GetStatistics();

        Assert.Equal(0, falseNegatives);

        Assert.Equal(
            (long)itemCount,
            statistics.InsertionAttempts);

        Assert.Equal(
            filter.BitCount,
            statistics.SetBitCount +
            statistics.UnsetBitCount);
    }
}