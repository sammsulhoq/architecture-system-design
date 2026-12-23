namespace CacheAsidePattern;

internal sealed class StripedLock
{
    private readonly object[] _locks;

    public StripedLock(int stripeCount = 64)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(stripeCount);

        _locks = new object[stripeCount];

        for (var i = 0; i < stripeCount; i++)
        {
            _locks[i] = new object();
        }
    }

    public object GetLock(string key)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);

        var hash = unchecked((uint)StringComparer.Ordinal.GetHashCode(key));
        var index = (int)(hash % (uint)_locks.Length);

        return _locks[index];
    }

    public void ExecuteWithAllLocks(Action action)
    {
        ArgumentNullException.ThrowIfNull(action);

        var acquired = 0;

        try
        {
            for (; acquired < _locks.Length; acquired++)
            {
                Monitor.Enter(_locks[acquired]);
            }

            action();
        }
        finally
        {
            while (acquired > 0)
            {
                Monitor.Exit(_locks[--acquired]);
            }
        }
    }
}