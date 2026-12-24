using RateLimitingDemo;

Console.WriteLine("RATE LIMITING DEMONSTRATION");
Console.WriteLine(new string('=', 60));

var clock = new ManualTimeProvider();

var limiter = new FixedWindowRateLimiter(
    permitLimit: 5,
    window: TimeSpan.FromSeconds(10),
    timeProvider: clock);

Console.WriteLine("\n--- Fixed Window Counter ---");

Console.WriteLine(
    $"Permit limit: {limiter.PermitLimit}");

Console.WriteLine(
    $"Window      : {limiter.Window.TotalSeconds} seconds");

Console.WriteLine("\n--- Quota Enforcement ---");

for (var i = 1; i <= 7; i++)
{
    var decision = limiter.TryAcquire("client-a");

    PrintDecision(
        $"Client A - Request {i}",
        decision);

    AssertCondition(
        decision.IsAllowed == (i <= 5),
        $"Request {i} has expected decision");
}

Console.WriteLine("\n--- Independent Client Quotas ---");

var secondClient =
    limiter.TryAcquire("client-b");

AssertCondition(
    secondClient.IsAllowed,
    "Client B has an independent quota");

AssertCondition(
    secondClient.RemainingPermits == 4,
    "Client B has four remaining permits");

Console.WriteLine("\n--- Retry Information ---");

clock.Advance(TimeSpan.FromSeconds(4));

var rejected =
    limiter.TryAcquire("client-a");

AssertCondition(
    !rejected.IsAllowed,
    "Client A remains rate limited");

AssertCondition(
    rejected.RetryAfter == TimeSpan.FromSeconds(6),
    "Retry duration is six seconds");

PrintDecision("Client A", rejected);

Console.WriteLine("\n--- Window Boundary ---");

clock.Advance(TimeSpan.FromSeconds(6));

var resetDecision =
    limiter.TryAcquire("client-a");

AssertCondition(
    resetDecision.IsAllowed,
    "Client A can access the next window");

AssertCondition(
    resetDecision.RemainingPermits == 4,
    "Quota reset at the exact window boundary");

PrintDecision("Client A", resetDecision);

Console.WriteLine(
    $"Tracked partitions: {limiter.PartitionCount}");

Console.WriteLine("\n--- Boundary Burst Demonstration ---");

var burstClock = new ManualTimeProvider();

var burstLimiter = new FixedWindowRateLimiter(
    permitLimit: 5,
    window: TimeSpan.FromSeconds(10),
    timeProvider: burstClock);

// Move close to the end of the first window.

burstClock.Advance(
    TimeSpan.FromMilliseconds(9900));

var allowedRequests = 0;

for (var i = 0; i < 5; i++)
{
    if (burstLimiter.TryAcquire("burst-client").IsAllowed)
    {
        allowedRequests++;
    }
}

// Move into the next window.

burstClock.Advance(
    TimeSpan.FromMilliseconds(100));

for (var i = 0; i < 5; i++)
{
    if (burstLimiter.TryAcquire("burst-client").IsAllowed)
    {
        allowedRequests++;
    }
}

AssertCondition(
    allowedRequests == 10,
    "Fixed Window permits bursts across boundaries");

Console.WriteLine(
    $"Requests allowed across boundary: {allowedRequests}");

Console.WriteLine(
    "Elapsed time between request batches: 100 ms");

SlidingWindowLogDemo.Run();
SlidingWindowCounterDemo.Run();
TokenBucketDemo.Run();

Console.WriteLine("\nAll validations passed.");

static void PrintDecision(
    string label,
    RateLimitDecision decision)
{
    var status = decision.IsAllowed
        ? "ALLOWED"
        : "REJECTED";

    Console.WriteLine(
        $"{label,-25} | {status,-8} | " +
        $"Remaining: {decision.RemainingPermits}");

    if (decision.RetryAfter is { } retryAfter)
    {
        Console.WriteLine(
            $"Retry after: {retryAfter.TotalSeconds:N2} seconds");
    }
}

static void AssertCondition(
    bool condition,
    string message)
{
    if (!condition)
    {
        throw new InvalidOperationException(message);
    }

    Console.WriteLine($"PASS: {message}");
}