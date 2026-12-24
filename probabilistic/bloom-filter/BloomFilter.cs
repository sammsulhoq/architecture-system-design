using System.Buffers.Binary;
using System.Collections;
using System.Security.Cryptography;
using System.Text;

namespace BloomFilterDemo;

internal sealed class BloomFilter
{
    private readonly BitArray _bits;

    public int ExpectedItemCount { get; }

    public double TargetFalsePositiveProbability { get; }

    public int BitCount { get; }

    public int HashFunctionCount { get; }

    private readonly object _syncRoot = new();

    private int _setBitCount;

    private long _insertionAttempts;

    public long EstimatedStorageBytes =>
        ((long)BitCount + 7) / 8;

    public BloomFilter(
        int expectedItemCount,
        double falsePositiveProbability = 0.01)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(
            expectedItemCount);

        if (!(falsePositiveProbability > 0 &&
              falsePositiveProbability < 1))
        {
            throw new ArgumentOutOfRangeException(
                nameof(falsePositiveProbability),
                "Probability must be between zero and one.");
        }

        ExpectedItemCount = expectedItemCount;

        TargetFalsePositiveProbability =
            falsePositiveProbability;

        var log2 = Math.Log(2);

        var requiredBits = Math.Ceiling(
            -expectedItemCount *
            Math.Log(falsePositiveProbability) /
            (log2 * log2));

        if (requiredBits > int.MaxValue)
        {
            throw new ArgumentOutOfRangeException(
                nameof(expectedItemCount),
                "Required bit-array size exceeds supported capacity.");
        }

        BitCount = Math.Max(1, (int)requiredBits);

        HashFunctionCount = Math.Max(
            1,
            (int)Math.Round(
                (double)BitCount / expectedItemCount * log2));

        _bits = new BitArray(BitCount);
    }

    public void Add(string value)
    {
        ArgumentNullException.ThrowIfNull(value);

        var (hash1, hash2) = ComputeHashes(value);

        lock (_syncRoot)
        {
            for (var i = 0; i < HashFunctionCount; i++)
            {
                var index = GetIndex(hash1, hash2, i);

                if (!_bits[index])
                {
                    _bits[index] = true;

                    _setBitCount++;
                }
            }

            _insertionAttempts++;
        }
    }

    public bool MightContain(string value)
    {
        ArgumentNullException.ThrowIfNull(value);

        var (hash1, hash2) = ComputeHashes(value);

        lock (_syncRoot)
        {
            for (var i = 0; i < HashFunctionCount; i++)
            {
                var index = GetIndex(hash1, hash2, i);

                if (!_bits[index])
                {
                    return false;
                }
            }

            return true;
        }
    }

    public BloomFilterStatistics GetStatistics()
    {
        lock (_syncRoot)
        {
            return new BloomFilterStatistics(
                ExpectedItemCount,
                BitCount,
                HashFunctionCount,
                _setBitCount,
                _insertionAttempts,
                TargetFalsePositiveProbability);
        }
    }

    private int GetIndex(
        ulong hash1,
        ulong hash2,
        int iteration)
    {
        var bitCount = (ulong)BitCount;

        var start = hash1 % bitCount;

        var step = hash2 % bitCount;

        if (step == 0)
        {
            step = 1;
        }

        return (int)(
            (start + (ulong)iteration * step) % bitCount);
    }

    private static (ulong Hash1, ulong Hash2) ComputeHashes(
        string value)
    {
        var bytes = Encoding.UTF8.GetBytes(value);

        var hash = SHA256.HashData(bytes);

        var hash1 =
            BinaryPrimitives.ReadUInt64LittleEndian(
                hash.AsSpan(0, 8));

        var hash2 =
            BinaryPrimitives.ReadUInt64LittleEndian(
                hash.AsSpan(8, 8));

        return (hash1, hash2);
    }
}