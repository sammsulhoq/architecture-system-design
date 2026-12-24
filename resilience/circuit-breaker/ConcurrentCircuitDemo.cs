namespace CircuitBreakerDemo;

internal static class ConcurrentCircuitDemo
{
    public static async Task RunAsync()
    {
        Console.WriteLine("\n--- Concurrent Half-Open recovery and metrics ---");

        var clock = new ManualTimeProvider();
        var breaker = new CircuitBreaker(1, TimeSpan.FromSeconds(5), clock);
        try { breaker.Execute<int>(() => throw new TimeoutException()); }
        catch (TimeoutException) { }

        clock.Advance(TimeSpan.FromSeconds(5));

        var entered = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

        var probe = breaker.ExecuteAsync(async _ =>
        {
            entered.SetResult(true);
            await release.Task;
            return 42;
        });

        await entered.Task;
        try
        {
            var rejected = 0;
            var contenders = Enumerable.Range(0, 50).Select(async index =>
            {
                try
                {
                    await breaker.ExecuteAsync(_ => Task.FromResult(1));
                }
                catch (CircuitOpenException ex) when (ex.RejectedState == CircuitState.HalfOpen)
                {
                    Interlocked.Increment(ref rejected);
                }
            });

            await Task.WhenAll(contenders);
            Require(rejected == 50, "Only one Half-Open probe is admitted");
        }
        finally
        {
            release.TrySetResult(true);
            await probe;
        }

        var stats = breaker.GetStatistics();
        Require(breaker.State == CircuitState.Closed, "Successful probe closes circuit");
        Require(stats.StartedOperations == 2 && stats.RejectedHalfOpen == 50,
            "Admission and rejection metrics are accurate");
        Require(stats.CompletedOperations == stats.StartedOperations && stats.InFlight == 0,
            "All admitted operations have completed");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
        Console.WriteLine($"PASS: {message}");
    }
}
