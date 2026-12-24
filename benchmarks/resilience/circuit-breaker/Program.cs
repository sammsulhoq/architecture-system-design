using System.Diagnostics;
using System.Runtime.InteropServices;
using CircuitBreakerDemo;

const int requestCount = 600;
const int iterations = 3;

var scenarios = new[]
{
    new Scenario("Healthy", _ => false),
    new Scenario("Sustained outage and recovery", i => i >= 100 && i < 400),
    new Scenario("Intermittent failures", i => i % 3 == 0),
    new Scenario("Repeated outages", i => (i >= 100 && i < 200) || (i >= 350 && i < 450))
};

var modes = new[] { "Direct", "Consecutive", "Rolling ratio" };

Console.WriteLine("CIRCUIT BREAKER FAILURE-SIMULATION BENCHMARK");
Console.WriteLine($"Runtime: {RuntimeInformation.FrameworkDescription}");
Console.WriteLine($"OS: {RuntimeInformation.OSDescription}");
Console.WriteLine($"Architecture: {RuntimeInformation.ProcessArchitecture}");
Console.WriteLine($"Logical processors: {Environment.ProcessorCount}");
Console.WriteLine($"Timestamp UTC: {DateTime.UtcNow:O}");
Console.WriteLine($"Workload: {requestCount} requests, 100 ms simulated spacing, {iterations} iterations");
Console.WriteLine("Consecutive threshold: 3; rolling threshold: 50% / min 10 / 2s window");
Console.WriteLine("Cooldown: 2s; recovery: 2 sequential successful probes");
Console.WriteLine("Timing includes clock advancement and exception handling, not network latency.");

// Warm each code path, outside measurement.
foreach (var mode in modes) Run(scenarios[1], mode);

foreach (var scenario in scenarios)
{
    Console.WriteLine($"\n--- {scenario.Name} ---");

    var measurements = modes.ToDictionary(mode => mode, _ => new List<Result>());

    for (var iteration = 0; iteration < iterations; iteration++)
    {
        for (var i = 0; i < modes.Length; i++)
        {
            var mode = modes[(i + iteration) % modes.Length];
            measurements[mode].Add(Run(scenario, mode));
        }
    }

    Console.WriteLine($"{"Mode",-17}{"Calls",8}{"Success",9}{"Failures",10}{"Rejected",10}{"Opens",8}{"Median ms",13}{"Avoided",10}");

    foreach (var mode in modes)
    {
        var runs = measurements[mode];
        var reference = runs[0];
        if (runs.Any(r => r.Calls != reference.Calls || r.Success != reference.Success ||
            r.Failures != reference.Failures || r.Rejected != reference.Rejected ||
            r.Opens != reference.Opens))
            throw new InvalidOperationException("Deterministic simulation results differ.");

        var median = runs.OrderBy(r => r.Elapsed).ElementAt(iterations / 2);
        Console.WriteLine($"{mode,-17}{median.Calls,8}{median.Success,9}{median.Failures,10}{median.Rejected,10}{median.Opens,8}{median.Elapsed.TotalMilliseconds,13:N3}{1.0 - (double)median.Calls / requestCount,10:P1}");
    }
}

Console.WriteLine("\nAll benchmark accounting checks passed.");

Result Run(Scenario scenario, string mode)
{
    var clock = new ManualTimeProvider();
    CircuitBreaker? breaker = mode == "Direct" ? null :
        new CircuitBreaker(new CircuitBreakerOptions
        {
            FailureDetectionMode = mode == "Rolling ratio"
                ? FailureDetectionMode.RollingFailureRate
                : FailureDetectionMode.ConsecutiveFailures,
            FailureThreshold = 3,
            FailureRatioThreshold = 0.5m,
            MinimumThroughput = 10,
            SamplingWindow = TimeSpan.FromSeconds(2),
            OpenDuration = TimeSpan.FromSeconds(2),
            RecoverySuccessThreshold = 2
        }, clock);

    var calls = 0;
    var success = 0;
    var failures = 0;
    var rejected = 0;
    var current = 0;

    int Downstream()
    {
        calls++;
        if (scenario.IsUnavailable(current)) throw new TimeoutException("Simulated failure");
        return 1;
    }

    var stopwatch = Stopwatch.StartNew();

    for (current = 0; current < requestCount; current++)
    {
        if (current > 0) clock.Advance(TimeSpan.FromMilliseconds(100));

        try
        {
            _ = breaker is null ? Downstream() : breaker.Execute(Downstream);
            success++;
        }
        catch (CircuitOpenException) { rejected++; }
        catch (TimeoutException) { failures++; }
    }

    stopwatch.Stop();

    if (calls != success + failures || calls + rejected != requestCount)
        throw new InvalidOperationException("Request accounting mismatch.");

    var stats = breaker?.GetStatistics();

    if (stats is not null &&
        (stats.TotalRequests != requestCount || stats.StartedOperations != calls ||
         stats.SuccessfulOperations != success || stats.FailedOperations != failures ||
         stats.RejectedOperations != rejected || stats.InFlight != 0))
        throw new InvalidOperationException("Circuit metrics mismatch.");

    return new Result(calls, success, failures, rejected,
        stats?.OpenTransitions ?? 0, stopwatch.Elapsed);
}

internal sealed record Scenario(string Name, Func<int, bool> IsUnavailable);
internal sealed record Result(int Calls, int Success, int Failures, int Rejected, long Opens, TimeSpan Elapsed);
