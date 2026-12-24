using CircuitBreakerDemo;

if (args.Contains("--http", StringComparer.Ordinal))
{
    await HttpCircuitDemo.RunAsync();
    return;
}

Console.WriteLine("CIRCUIT BREAKER — RESILIENCE POLICIES");
Console.WriteLine(new string('=', 60));

ValidateCoreStateMachine();
ValidateMultipleRecoveryProbes();
ValidateRollingFailureRate();
ValidateRollingWindowExpiration();
ValidatePolicyOptions();
await ConcurrentCircuitDemo.RunAsync();

Console.WriteLine("\nAll validations passed.");

static void ValidateCoreStateMachine()
{
    Console.WriteLine("\n--- CB-001: Core state machine regression ---");

    var clock = new ManualTimeProvider();
    var breaker = new CircuitBreaker(3, TimeSpan.FromSeconds(10), clock);

    var calls = 0;

    Fail(breaker);
    Check(breaker.ConsecutiveFailures == 1, "First failure is recorded");

    breaker.Execute(() => "success");
    Check(breaker.ConsecutiveFailures == 0, "Success resets consecutive failures");

    for (var i = 1; i <= 3; i++)
    {
        Fail(breaker);
        Check(
            breaker.State == (i < 3 ? CircuitState.Closed : CircuitState.Open),
            $"Expected state after consecutive failure {i}");
    }

    var rejected = ExpectOpen(breaker, () => ++calls);
    Check(rejected.RetryAfter == TimeSpan.FromSeconds(10), "Full cooldown reported");
    Check(calls == 0, "Blocked request never invokes dependency");

    clock.Advance(TimeSpan.FromMilliseconds(9999));
    rejected = ExpectOpen(breaker, () => ++calls);
    Check(rejected.RetryAfter == TimeSpan.FromMilliseconds(1), "Cooldown boundary");

    clock.Advance(TimeSpan.FromMilliseconds(1));
    Fail(breaker, CircuitState.HalfOpen);
    Check(breaker.State == CircuitState.Open, "Failed trial reopens circuit");
    Check(
        ExpectOpen(breaker, () => ++calls).RetryAfter == TimeSpan.FromSeconds(10),
        "Failed trial restarts cooldown");

    clock.Advance(TimeSpan.FromSeconds(10));
    var value = breaker.Execute(() =>
    {
        Check(breaker.State == CircuitState.HalfOpen, "Recovery executes in Half-Open");
        return 123;
    });

    Check(value == 123 && breaker.State == CircuitState.Closed, "Single recovery success closes circuit");
    Check(breaker.ConsecutiveFailures == 0, "Recovery resets failure counter");
}

static void ValidateMultipleRecoveryProbes()
{
    Console.WriteLine("\n--- Multiple successful recovery probes ---");

    var clock = new ManualTimeProvider();

    var breaker = new CircuitBreaker(new CircuitBreakerOptions
    {
        FailureThreshold = 2,
        OpenDuration = TimeSpan.FromSeconds(5),
        RecoverySuccessThreshold = 3
    }, clock);

    Fail(breaker);
    Fail(breaker);
    Check(breaker.State == CircuitState.Open, "Threshold of two failures opens circuit");

    clock.Advance(TimeSpan.FromSeconds(5));

    breaker.Execute(() => true);
    Check(breaker.State == CircuitState.HalfOpen && breaker.RecoverySuccesses == 1,
        "First successful probe does not close circuit");

    breaker.Execute(() => true);
    Check(breaker.State == CircuitState.HalfOpen && breaker.RecoverySuccesses == 2,
        "Second successful probe does not close circuit");

    Fail(breaker, CircuitState.HalfOpen);

    Check(breaker.State == CircuitState.Open && breaker.RecoverySuccesses == 0,
        "Failed probe discards recovery progress");

    clock.Advance(TimeSpan.FromSeconds(5));

    for (var i = 1; i <= 3; i++)
    {
        breaker.Execute(() => true);
        Check(breaker.State == (i < 3 ? CircuitState.HalfOpen : CircuitState.Closed),
            $"Expected state after recovery success {i}");
    }

    Check(breaker.RecoverySuccesses == 0, "Closing clears recovery progress");
}

static void ValidateRollingFailureRate()
{
    Console.WriteLine("\n--- Rolling failure rate ---");

    var clock = new ManualTimeProvider();

    var breaker = new CircuitBreaker(new CircuitBreakerOptions
    {
        FailureDetectionMode = FailureDetectionMode.RollingFailureRate,
        SamplingWindow = TimeSpan.FromSeconds(30),
        MinimumThroughput = 6,
        FailureRatioThreshold = 0.5m,
        OpenDuration = TimeSpan.FromSeconds(10),
        RecoverySuccessThreshold = 2
    }, clock);

    // Interleave failures and successes. No consecutive failure
    // threshold is required for this policy.
    for (var i = 0; i < 2; i++)
    {
        Fail(breaker);
        breaker.Execute(() => true);
    }

    Fail(breaker);

    var snapshot = breaker.GetFailureWindowSnapshot();

    Check(snapshot.TotalRequests == 5 && snapshot.FailedRequests == 3,
        "Five outcomes include three failures");

    Check(snapshot.FailureRatio == 0.6m, "Observed rolling failure ratio is 60%");
    Check(breaker.State == CircuitState.Closed, "Minimum throughput prevents premature opening");

    breaker.Execute(() => true);

    Check(breaker.State == CircuitState.Open,
        "Three failures out of six outcomes meet the 50% threshold");

    Check(breaker.GetFailureWindowSnapshot().TotalRequests == 0,
        "Opening discards the previous failure sample");

    clock.Advance(TimeSpan.FromSeconds(10));

    breaker.Execute(() => true);
    Check(breaker.State == CircuitState.HalfOpen, "First recovery success retains Half-Open");

    breaker.Execute(() => true);
    Check(breaker.State == CircuitState.Closed, "Second recovery success closes circuit");

    breaker.Execute(() => true);
    snapshot = breaker.GetFailureWindowSnapshot();

    Check(snapshot.TotalRequests == 1 && snapshot.FailedRequests == 0,
        "New closed period starts with a fresh sample");
}

static void ValidateRollingWindowExpiration()
{
    Console.WriteLine("\n--- Rolling window expiration ---");

    var clock = new ManualTimeProvider();

    var breaker = new CircuitBreaker(new CircuitBreakerOptions
    {
        FailureDetectionMode = FailureDetectionMode.RollingFailureRate,
        SamplingWindow = TimeSpan.FromSeconds(10),
        MinimumThroughput = 4,
        FailureRatioThreshold = 0.5m
    }, clock);

    Fail(breaker);
    Fail(breaker);

    clock.Advance(TimeSpan.FromSeconds(9));

    breaker.Execute(() => true);

    Check(breaker.GetFailureWindowSnapshot().TotalRequests == 3,
        "Outcomes remain within the sampling window");

    clock.Advance(TimeSpan.FromSeconds(1));

    var snapshot = breaker.GetFailureWindowSnapshot();

    Check(snapshot.TotalRequests == 1 && snapshot.FailedRequests == 0,
        "Old failures expire exactly at the ten-second boundary");

    breaker.Execute(() => true);
    breaker.Execute(() => true);
    Fail(breaker);

    snapshot = breaker.GetFailureWindowSnapshot();

    Check(snapshot.TotalRequests == 4 && snapshot.FailedRequests == 1,
        "Expired failures do not contribute to current throughput");

    Check(snapshot.FailureRatio == 0.25m && breaker.State == CircuitState.Closed,
        "25% current failure rate remains below threshold");
}

static void ValidatePolicyOptions()
{
    Console.WriteLine("\n--- Configuration validation ---");

    ExpectArgumentError(() => new CircuitBreaker(new CircuitBreakerOptions
    {
        FailureThreshold = 0
    }));

    ExpectArgumentError(() => new CircuitBreaker(new CircuitBreakerOptions
    {
        RecoverySuccessThreshold = 0
    }));

    ExpectArgumentError(() => new CircuitBreaker(new CircuitBreakerOptions
    {
        SamplingWindow = TimeSpan.Zero
    }));

    ExpectArgumentError(() => new CircuitBreaker(new CircuitBreakerOptions
    {
        MinimumThroughput = 0
    }));

    ExpectArgumentError(() => new CircuitBreaker(new CircuitBreakerOptions
    {
        FailureRatioThreshold = 1.1m
    }));

    Check(true, "Invalid policy configurations are rejected");
}

static void Fail(CircuitBreaker breaker, CircuitState? expectedState = null)
{
    const string message = "Simulated downstream failure";

    try
    {
        breaker.Execute<string>(() =>
        {
            if (expectedState.HasValue)
            {
                Check(breaker.State == expectedState.Value, "Failed trial executes in expected state");
            }

            throw new InvalidOperationException(message);
        });
    }
    catch (InvalidOperationException exception) when (exception.Message == message)
    {
        return;
    }

    throw new InvalidOperationException("Expected downstream failure was not received.");
}

static CircuitOpenException ExpectOpen<T>(CircuitBreaker breaker, Func<T> operation)
{
    try
    {
        breaker.Execute(operation);
    }
    catch (CircuitOpenException exception)
    {
        return exception;
    }

    throw new InvalidOperationException("Expected open-circuit rejection was not received.");
}

static void ExpectArgumentError(Func<CircuitBreaker> create)
{
    try
    {
        create();
    }
    catch (ArgumentOutOfRangeException)
    {
        return;
    }

    throw new InvalidOperationException("Expected configuration error was not received.");
}

static void Check(bool condition, string message)
{
    if (!condition)
    {
        throw new InvalidOperationException(message);
    }

    Console.WriteLine($"PASS: {message}");
}
