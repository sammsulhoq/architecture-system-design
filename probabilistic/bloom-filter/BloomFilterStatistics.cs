namespace BloomFilterDemo;

internal sealed record BloomFilterStatistics(
    int ExpectedItemCount,
    int BitCount,
    int HashFunctionCount,
    int SetBitCount,
    long InsertionAttempts,
    double TargetFalsePositiveProbability)
{
    public int UnsetBitCount =>
        BitCount - SetBitCount;

    public double BitOccupancy =>
        (double)SetBitCount / BitCount;

    public double EstimatedFalsePositiveProbability =>
        Math.Pow(BitOccupancy, HashFunctionCount);

    public double EstimatedDistinctItemCount =>
        IsFullySaturated
            ? double.PositiveInfinity
            : -((double)BitCount / HashFunctionCount) *
              Math.Log(1 - BitOccupancy);

    public double EstimatedCapacityUtilization =>
        EstimatedDistinctItemCount / ExpectedItemCount;

    public bool IsAboveTargetProbability =>
        EstimatedFalsePositiveProbability >
        TargetFalsePositiveProbability;

    public bool IsFullySaturated =>
        SetBitCount == BitCount;
}