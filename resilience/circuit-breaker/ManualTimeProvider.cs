namespace CircuitBreakerDemo;

internal sealed class ManualTimeProvider : TimeProvider
{
    private long _timestamp;

    public override long TimestampFrequency => TimeSpan.TicksPerSecond;

    public override long GetTimestamp() => Interlocked.Read(ref _timestamp);

    public void Advance(TimeSpan duration)
    {
        if (duration < TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(duration));
        }

        // Prevent the test clock from wrapping and moving backwards.
        while (true)
        {
            var previous = Interlocked.Read(ref _timestamp);
            var next = checked(previous + duration.Ticks);

            if (Interlocked.CompareExchange(ref _timestamp, next, previous) == previous)
            {
                return;
            }
        }
    }
}
