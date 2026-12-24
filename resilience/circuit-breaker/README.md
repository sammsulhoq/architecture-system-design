# Circuit Breaker Pattern in C# and .NET

**SD-007 — Resilience and Fault Tolerance**

A practical Circuit Breaker implementation that protects an application from
repeatedly invoking an unhealthy downstream dependency. It demonstrates
configurable failure detection, controlled recovery, thread safety, asynchronous
execution, HTTP integration, operational metrics and failure-simulation benchmarks.

## 1. Problem Statement

A slow or unavailable dependency can consume application resources and propagate
failures across a distributed system. Instead of repeatedly invoking an unhealthy
dependency, a Circuit Breaker temporarily rejects calls locally and permits
controlled recovery trials after a cooldown.

The pattern is useful for HTTP integrations, microservice dependencies and
other remote operations with transient failure modes. It is not a retry policy,
timeout policy or substitute for dependency-specific health monitoring.

## 2. Architecture

```mermaid
flowchart LR
    Caller[Application caller] --> Adapter[HTTP client adapter]
    Adapter --> Breaker[Circuit Breaker]
    Breaker --> Gate{Admission}
    Gate -->|Accepted| Dependency[Downstream HTTP service]
    Gate -->|Rejected| Open[CircuitOpenException]
    Dependency --> Classifier[Outcome classification]
    Classifier --> Breaker
    Breaker --> Metrics[Statistics snapshot]
    Breaker --> Clock[TimeProvider]
```

The generic circuit breaker also supports non-HTTP synchronous and asynchronous
operations. The HTTP adapter translates retryable HTTP outcomes into exceptions
and delegates admission and recovery to the same breaker.

| Component | Responsibility |
|---|---|
| CircuitBreaker | Admission, state transitions, completion accounting and recovery |
| CircuitBreakerOptions | Failure and recovery policy configuration |
| CircuitState | Closed, Open and Half-Open states |
| CircuitOpenException | Local rejection with state and retry information |
| FailureDetectionMode | Consecutive or rolling failure detection |
| FailureWindowSnapshot | Current rolling sample volume and failure ratio |
| CircuitBreakerStatistics | Consistent in-process metrics snapshot |
| CircuitBreakingHttpClient | HTTP status and timeout handling |
| ManualTimeProvider | Deterministic elapsed-time control |
| Downstream simulator | Local HTTP failure and recovery demonstration |

## 3. State Machine

```mermaid
stateDiagram-v2
    [*] --> Closed
    Closed --> Open: Configured failure threshold reached
    Open --> HalfOpen: Cooldown elapsed and request admitted
    HalfOpen --> Open: Classified recovery failure
    HalfOpen --> Closed: Required recovery successes reached
    HalfOpen --> HalfOpen: More successful probes required
```

- **Closed:** normal operations are admitted. Classified outcomes update failure
  detection.
- **Open:** operations are rejected without invoking the dependency while the
  cooldown remains active.
- **Half-Open:** at most one recovery probe is in flight. Additional concurrent
  requests are rejected; successive successful probes are required to close.
  A classified failure restarts the cooldown. An ignored outcome releases the
  probe slot without counting as recovery success or failure.

Transition from Open to Half-Open occurs lazily when an operation attempts
admission after the cooldown. Reading the State property does not trigger
a transition.

## 4. Failure Detection Policies

### Consecutive Failures

The breaker opens when the configured number of consecutive classified
failures is reached. A successful operation resets the consecutive count.
Ignored outcomes do not change it.

### Rolling Failure Rate

The breaker retains classified completed outcomes within a configurable
sampling window, using monotonic elapsed time.

```text
Failure ratio = classified failures / classified outcomes in sampling window

Open when:
    sampled outcomes >= minimum throughput
    AND failure ratio >= configured ratio threshold
```

Successes and failures contribute to the sample; ignored outcomes and locally
rejected requests do not. Samples expire at the exact sampling-window boundary
and are pruned lazily on classified completion or snapshot access.

The ratio is evaluated after every classified closed-state completion,
including a success, because expiry can change the composition of the sample.

Opening or closing the circuit clears the previous sample. Recovery probes
are not added to the closed-state failure sample.

### Example

For a minimum throughput of six and a failure threshold of 50%, the sequence
failure, success, failure, success, failure, success opens the rolling-rate
breaker after six outcomes. A consecutive-failure policy with a threshold
of three remains closed under the same sequence.

An exact rolling sample retains one entry per classified completion still
within the sampling window. Memory therefore grows with completion throughput.

## 5. Configuration

| Option | Default | Meaning |
|---|---|---|
| FailureDetectionMode | ConsecutiveFailures | Failure policy |
| FailureThreshold | 3 | Consecutive failures required to open |
| OpenDuration | 10 seconds | Cooldown before a recovery attempt |
| RecoverySuccessThreshold | 1 | Successful probes required to close |
| SamplingWindow | 30 seconds | Rolling failure sample duration |
| MinimumThroughput | 10 | Minimum classified samples for rolling policy |
| FailureRatioThreshold | 0.5 | Rolling ratio threshold, inclusive |
| ShouldHandleException | All exceptions except OperationCanceledException | Exception classification predicate |

Invalid non-positive durations, thresholds or throughput values, out-of-range
ratios, unknown modes and null classification predicates are rejected.

The original constructor taking a failure threshold and cooldown is retained
for straightforward consecutive-failure usage.

Example from within the demonstration assembly:

```csharp
var breaker = new CircuitBreaker(new CircuitBreakerOptions
{
    FailureDetectionMode = FailureDetectionMode.RollingFailureRate,
    SamplingWindow = TimeSpan.FromSeconds(30),
    MinimumThroughput = 10,
    FailureRatioThreshold = 0.5m,
    OpenDuration = TimeSpan.FromSeconds(10),
    RecoverySuccessThreshold = 2,
    ShouldHandleException = ex =>
        ex is HttpRequestException or TimeoutException
});
```

## 6. Concurrency and Controlled Recovery

State changes, admission and completion accounting are serialized under a
private synchronization lock. External operations and the exception classifier
execute outside the lock.

Closed-state operations can execute concurrently. Half-Open permits at most
one probe at a time.

```mermaid
sequenceDiagram
    participant A as Request A
    participant B as Request B
    participant CB as Circuit Breaker
    participant D as Dependency

    A->>CB: Acquire after cooldown
    CB->>CB: Open to Half-Open
    CB->>D: Execute recovery probe
    B->>CB: Acquire concurrently
    CB-->>B: Reject locally
    D-->>CB: Successful probe
    CB->>CB: Release probe slot and update recovery
    CB-->>A: Return result
```

### Stale Completion Protection

Each state transition creates a new generation. Admission captures the current
generation and state. If a previously admitted operation completes after the
circuit has transitioned, its outcome contributes to overall metrics but
does not mutate the current state.

This prevents a late success from closing a newly opened circuit and a late
failure from reopening a recovered circuit.

The classification order within a generation is completion order, not
request-arrival order. The breaker does not cancel operations already
admitted when it opens.

## 7. Asynchronous Execution and Cancellation

The breaker exposes synchronous Execute and asynchronous ExecuteAsync methods.

- A successfully completed operation returns its result unchanged.
- A classified downstream exception is counted as a failure and propagated.
- An ignored exception is propagated without affecting the failure policy.
- A pre-cancelled async operation is rejected before admission and excluded
  from breaker request statistics.
- An OperationCanceledException associated with a cancelled caller token is
  neutral, even under a broad exception classifier.
- If a custom classifier throws, the original downstream exception is
  preserved, the outcome is treated as ignored, and the classifier error
  is counted. Any Half-Open probe slot is released.

The Circuit Breaker itself does not impose a timeout. Cancellation is
cooperative and the operation must observe its supplied token. A hung
recovery probe can prevent subsequent Half-Open requests from being admitted.

## 8. HTTP Integration

The HttpClient adapter uses response-content buffering and handles the
following cases:

| HTTP or transport outcome | Behaviour |
|---|---|
| HTTP 408, 429 or 500–599 | Dispose response and throw HttpRequestException with status |
| Other HTTP response | Return response to caller |
| HttpRequestException | Propagate transport failure |
| Non-caller OperationCanceledException | Convert to TimeoutException |
| Caller cancellation | Propagate without classifying as dependency failure |
| Open / Half-Open busy circuit | Reject locally without invoking HttpClient |

The example HTTP configuration classifies HttpRequestException and
TimeoutException as failures. Other returned HTTP responses, including
non-transient client errors such as HTTP 400 and 404, count as successful
dependency completions; this does not imply business-operation success.

The adapter neither retries requests nor owns the supplied HttpClient.
Callers own their HttpRequestMessage and returned response. In production,
HTTP status classification should be tailored to dependency semantics,
particularly service-specific throttling and client errors.

## 9. Observability

Statistics are captured atomically within the same lock used for admission
and state transitions.

| Metric | Meaning |
|---|---|
| StartedOperations | Operations admitted for execution |
| SuccessfulOperations | Operations completed without exception |
| FailedOperations | Classified failures |
| IgnoredOperations | Exceptions excluded from failure detection |
| RejectedOpen | Local rejections during the cooldown |
| RejectedHalfOpen | Local rejections while a recovery probe is in flight |
| InFlight | Admitted operations not yet completed |
| OpenTransitions | Actual transitions into Open |
| HalfOpenTransitions | Actual transitions into Half-Open |
| CloseTransitions | Recovery transitions into Closed |
| StaleCompletions | Completions from retired state generations |
| ClassifierErrors | Failures in the exception classification predicate |
| TotalRequests | Admitted operations plus local rejections |
| RejectionRatio | Local rejections divided by counted requests |

At any consistent snapshot, started operations equal completed operations
plus in-flight operations. The initial Closed state is not counted as a
transition. Historical metrics are retained during state transitions.

These metrics are in-process counters, not an external telemetry exporter.

## 10. Architectural Decisions and Trade-offs

| Decision | Rationale | Trade-off |
|---|---|---|
| Monotonic TimeProvider | Deterministic cooldown and expiry | Lazy rather than timer-driven transitions |
| Consecutive threshold | Simple outage detection | Intermittent success may mask failure patterns |
| Rolling failure rate | Detects non-consecutive failures | Retains per-outcome timestamps |
| One recovery probe | Limits pressure on recovering dependency | Slower detection of full recovery |
| Configurable recovery successes | Avoids closing after a single success | Additional recovery delay |
| State generation | Prevents stale completion state corruption | Older outcomes affect metrics only |
| Shared state lock | Clear concurrency invariants | Serialized short state operations |
| Async operations outside lock | Avoid locking during remote I/O | In-flight operations continue after opening |
| HTTP adapter | Explicit status and timeout interpretation | Classification depends on application semantics |

Unlike a Retry pattern, this implementation does not issue repeated attempts on
behalf of callers. Unlike a bulkhead or rate limiter, it does not limit normal
Closed-state concurrency. These patterns may be composed to meet distinct
resilience objectives.

## 11. Project Structure

```text
resilience/
├── circuit-breaker/
│   ├── CircuitBreaker.cs
│   ├── CircuitBreakerOptions.cs
│   ├── CircuitBreakerStatistics.cs
│   ├── CircuitBreakingHttpClient.cs
│   ├── CircuitOpenException.cs
│   ├── CircuitState.cs
│   ├── FailureDetectionMode.cs
│   ├── FailureWindowSnapshot.cs
│   ├── ManualTimeProvider.cs
│   ├── ConcurrentCircuitDemo.cs
│   ├── HttpCircuitDemo.cs
│   ├── AssemblyInfo.cs
│   ├── CircuitBreakerDemo.csproj
│   ├── Program.cs
│   └── validate.sh
└── circuit-breaker-downstream/
    ├── CircuitBreakerDemo.Downstream.csproj
    └── Program.cs
```

Related projects:

- [Downstream HTTP simulator](../circuit-breaker-downstream/)
- [Automated tests](../../tests/resilience/circuit-breaker/)
- [Benchmark project](../../benchmarks/resilience/circuit-breaker/)
- [Benchmark results](../../benchmarks/resilience/circuit-breaker/results.txt)

## 12. Running the Demonstrations

Requirements: .NET 10 SDK. Run commands from the repository root.

```bash
dotnet run --project resilience/circuit-breaker/CircuitBreakerDemo.csproj
```

The console demonstrates consecutive-failure detection, recovery probes,
rolling-rate calculations, sampling-window expiry, invalid configuration and
concurrent Half-Open admission.

### Run the Real HTTP Demonstration

Terminal 1:

```bash
dotnet run --project resilience/circuit-breaker-downstream/CircuitBreakerDemo.Downstream.csproj
```

Terminal 2:

```bash
dotnet run --project resilience/circuit-breaker/CircuitBreakerDemo.csproj -- --http
```

The downstream service is bound to loopback port 5091. The HTTP demonstration
changes its state from healthy to unhealthy, observes HTTP 503 outcomes,
verifies local rejection, restores health and performs two successful recovery
probes using simulated cooldown time.

The simulator's administrative control is unauthenticated and intended for
local use only.

## 13. Automated Tests

| Category | Cases |
|---|---:|
| Circuit breaker behaviour and configuration | 21 |
| Asynchronous execution and concurrency | 9 |
| HTTP client integration | 11 |
| **Total** | **41** |

The suite covers state transitions, exact cooldown boundaries, multiple
recovery successes, rolling sample expiry, cancellation, exception
classification, generation protection, consistent statistics and HTTP status
handling.

HTTP integration tests use HttpClient with a controlled HttpMessageHandler
rather than a real network server. The independent loopback demonstration
provides a complementary real HTTP integration check.

```bash
dotnet test tests/resilience/circuit-breaker/CircuitBreakerDemo.Tests.csproj
```

## 14. Comparative Failure-Simulation Benchmarks

The benchmark compares three execution modes:

- Direct dependency invocation.
- Circuit Breaker with a consecutive failure threshold.
- Circuit Breaker with a rolling failure-rate threshold.

Each scenario uses 600 requests, spaced by 100 milliseconds of simulated time.

| Scenario | Dependency behaviour |
|---|---|
| Healthy | All operations succeed |
| Sustained outage and recovery | Requests indexed 100–399 fail |
| Intermittent failures | Every third request fails, beginning at index zero |
| Repeated outages | Requests indexed 100–199 and 350–449 fail |

Four scenarios, three execution modes and three iterations produce 21,600
measured simulated requests, excluding warmup.

Configuration:

- Consecutive failure threshold: 3.
- Rolling ratio threshold: 50%, minimum 10 samples, 2-second window.
- Open duration: 2 seconds.
- Recovery threshold: 2 sequential successful probes.

The benchmark records dependency calls, successes, classified failures,
local rejections, opening transitions, median execution duration and
avoided downstream call ratio. It verifies request accounting and repeatability
of deterministic outcome counts across runs.

In a healthy workload the breaker introduces overhead and should not reject
requests. During sustained failure, local rejection can reduce downstream
calls. Recovery delay and false rejection of otherwise healthy calls are
important costs to consider.

Actual measurements:

[Benchmark execution results](../../benchmarks/resilience/circuit-breaker/results.txt)

### Reproduce the Benchmark

```bash
set -o pipefail

dotnet run --configuration Release \
  --project benchmarks/resilience/circuit-breaker/CircuitBreakerDemo.Benchmarks.csproj \
  | tee benchmarks/resilience/circuit-breaker/results.txt
```

The benchmark uses deterministic simulated time and local exceptions. It does not
measure real HTTP latency or production throughput. Timing includes manual-clock
advancement, local computation and exception handling, and excludes warmup and
real network costs.

### Validate All Local Projects

```bash
bash resilience/circuit-breaker/validate.sh
```

This builds, runs the console validations, builds the downstream API, executes
the automated tests and captures benchmark results. The real HTTP demonstration
is run separately in two terminals as described above.

## 15. Production Considerations

This implementation is an educational architectural reference, not a
production-ready distributed resilience framework.

For production use, evaluate:

- Established resilience libraries and dependency-specific strategies.
- Separate breakers per dependency or failure domain.
- Explicit timeout budgets and cooperative cancellation.
- Retry ordering, exponential backoff, jitter and retry amplification.
- Bulkhead isolation, rate limits and concurrency protection.
- Bounded or aggregated rolling failure sampling for high-throughput traffic.
- OpenTelemetry metrics, tracing, alerts and health dashboards.
- Secure configuration and authenticated operational endpoints.
- Process restart, deployment topology and multi-instance recovery coordination.

Circuit state is process-local and lost on restart. The example has no
cross-instance coordination or forced timeout for hung operations. Local
rejections are not automatically transformed into an HTTP status by the core
breaker; callers can map them to their application-specific error contract.

## Related Concepts

- [Rate Limiting](../../rate-limiting/)
- [Cache-Aside](../../caching/cache-aside/)

## Technology Stack

C#, .NET 10, ASP.NET Core, HttpClient, xUnit, TimeProvider,
asynchronous tasks, synchronization, performance benchmarking and Mermaid.
