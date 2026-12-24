# Rate Limiting Algorithms in C# and ASP.NET Core

A practical implementation and comparative evaluation of four
rate-limiting algorithms using .NET 10 and ASP.NET Core.

The project demonstrates API traffic management, independent
client quotas, concurrent request handling, partition lifecycle
management, observability and HTTP-level rate-limit enforcement.

## 1. Problem Statement

APIs must protect their underlying resources from excessive
traffic while maintaining predictable service availability.

Without appropriate rate limiting, excessive requests from
individual consumers can negatively affect application
performance and other users.

Rate limiting provides a mechanism for controlling incoming
traffic according to configured quotas and usage policies.

## 2. Implemented Algorithms

| Algorithm              | Approach                                 | Memory per Client |
| ---------------------- | ---------------------------------------- | ----------------- |
| Fixed Window Counter   | Request counting within discrete windows | O(1)              |
| Sliding Window Log     | Individual request timestamp tracking    | O(L)              |
| Sliding Window Counter | Weighted adjacent-window counters        | O(1)              |
| Token Bucket           | Continuous permit replenishment          | O(1)              |

L represents the configured permit limit.

## 3. High-Level Architecture

```mermaid
flowchart TD
    Client[API Consumer] --> API[ASP.NET Core Web API]
    API --> Identity[Client Identity Validation]
    Identity --> Registry[Rate Limit Policy Registry]

    Registry --> FW[Fixed Window]
    Registry --> SWL[Sliding Window Log]
    Registry --> SWC[Sliding Window Counter]
    Registry --> TB[Token Bucket]

    FW --> Coordinator[Rate Limiter Coordinator]
    SWL --> Coordinator
    SWC --> Coordinator
    TB --> Coordinator

    Coordinator --> Decision{Rate Limit Decision}
    Decision -->|Allowed| Product[Product Endpoint]
    Decision -->|Rejected| Rejection[HTTP 429]

    Cleanup[Background Cleanup Service] --> Registry
    Admin[Administrative Statistics] --> Registry
```

Each algorithm has its own coordinator instance and
independent client partition state.

## 4. Component Responsibilities

| Component               | Responsibility                                 |
| ----------------------- | ---------------------------------------------- |
| IRateLimiter            | Common rate-limiting contract                  |
| RateLimitDecision       | Admission result and retry information         |
| RateLimiterCoordinator  | Synchronization, activity tracking and cleanup |
| RateLimiterStatistics   | Operational statistics                         |
| ManualTimeProvider      | Deterministic time-based validation            |
| RateLimitPolicyRegistry | Configured algorithm instances                 |
| DemoClientIdentity      | Demonstration client authentication            |
| RateLimitEndpoints      | HTTP-level quota enforcement                   |
| PartitionCleanupService | Periodic removal of inactive partitions        |

## 5. Fixed Window Counter

Maintains a request counter for each client within
a discrete time window.

Windows are aligned to the limiter's initialization time.

When a window expires, its counter is reset on the next
request.

### Advantages

- Simple implementation.
- Constant-sized state per client.
- Predictable window reset behaviour.
- Straightforward retry calculations.

### Limitations

Fixed Window does not provide strict rolling-window
enforcement.

A consumer can exhaust its quota immediately before a window
boundary and consume another complete quota immediately after it.

This can produce short traffic bursts of up to twice the
configured window limit.

## 6. Sliding Window Log

Maintains a queue of accepted request timestamps for
each client partition.

Before processing a request, timestamps outside the rolling
window are removed.

The algorithm calculates retry information from the
expiration time of the oldest accepted request.

### Advantages

- Exact rolling-window enforcement.
- Prevents fixed-window boundary bursts.
- Accurate request expiration information.

### Limitations

- Memory consumption increases with the configured quota.
- A request may need to remove multiple expired timestamps.
- High client cardinality can increase memory requirements.

Queue operations have amortized O(1) processing complexity.
An individual expiration operation may require O(L) work.

## 7. Sliding Window Counter

Maintains two request counters:

- Previous window count.
- Current window count.

Estimated rolling usage is calculated using:

    Estimated usage = Current count
        + Previous count * (1 - Elapsed time / Window duration)

A request is accepted when adding one permit does not exceed
the estimated quota.

The implementation uses scaled Int128 arithmetic to avoid
floating-point boundary errors.

### Advantages

- Constant-sized state per client.
- Improved handling of fixed-window boundary bursts.
- Reduced memory requirements compared with timestamp logs.

### Limitations

The algorithm approximates the distribution of previous-window
requests.

Consequently, it may either overestimate or underestimate
actual rolling-window traffic.

Exact arithmetic does not eliminate this inherent approximation.

## 8. Token Bucket

Maintains a bucket of available request permits.

Each accepted request consumes one token.

Tokens are replenished according to a configured rate,
subject to maximum bucket capacity.

    Available tokens =
        min(Capacity, Previous tokens + Refill rate * Elapsed time)

The implementation uses scaled integer units to preserve
fractional token replenishment.

Replenishment is calculated lazily when requests arrive.

### Advantages

- Configurable burst capacity.
- Sustained throughput control.
- Constant-sized state per client.
- No per-client background replenishment timer.

### Limitations

Token Bucket does not enforce an exact rolling-window quota.

Its traffic admission behaviour depends on initial capacity,
refill rate and elapsed time.

## 9. Common Rate-Limiting Contract

All algorithms return a RateLimitDecision containing:

- IsAllowed
- RemainingPermits
- RetryAfter

RemainingPermits represents currently available whole permits,
as determined by the selected algorithm.

RetryAfter provides a suggested waiting duration when a
request is rejected, assuming no additional competing requests.

## 10. HTTP Request Processing

```mermaid
sequenceDiagram
    participant Client
    participant API
    participant Identity
    participant Limiter
    participant Business as Product Endpoint

    Client->>API: GET /api/{policy}/products
    API->>Identity: Validate client credentials

    alt Invalid credentials
        Identity-->>API: Unauthorized
        API-->>Client: HTTP 401
    else Valid credentials
        Identity-->>API: Client identity
        API->>Limiter: TryAcquire(clientId)

        alt Quota available
            Limiter-->>API: Allowed
            API->>Business: Return product data
            Business-->>API: Result
            API-->>Client: HTTP 200 + remaining quota
        else Quota exhausted
            Limiter-->>API: Rejected + retry duration
            API-->>Client: HTTP 429 + Retry-After
        end
    end
```

## 11. Thread Safety

Each limiter uses a shared synchronization coordinator.

The coordinator protects:

- Client partition state.
- Quota calculations.
- Request statistics.
- Partition activity timestamps.
- Inactive partition removal.

Statistics snapshots are captured within the same
synchronization lock.

The current design uses one lock per limiter instance.
This simplifies concurrency correctness but serializes
requests across client partitions.

Per-partition synchronization or lock striping could improve
throughput for high-cardinality workloads.

## 12. Partition Lifecycle Management

Inactive partitions must not be removed prematurely because
removal resets the client's stored quota state.

The implementation applies conservative safe inactivity
horizons.

| Algorithm              | Safe Inactivity Horizon     |
| ---------------------- | --------------------------- |
| Fixed Window           | One complete window         |
| Sliding Window Log     | One complete window         |
| Sliding Window Counter | Two complete windows        |
| Token Bucket           | Full replenishment duration |

Cleanup requires the configured minimum idle duration
to have elapsed and the safe inactivity horizon to be exceeded.

Accepted and rejected requests update partition activity.

Historical request counters remain available after eviction.

A background service periodically invokes the cleanup
operation for each configured policy.

## 13. Observability

The implementation exposes:

- Total requests.
- Allowed requests.
- Rejected requests.
- Acceptance ratio.
- Rejection ratio.
- Active client partitions.
- Evicted client partitions.

Metrics are process-local and maintained independently
for each algorithm.

An administrative HTTP endpoint exposes statistics
without exposing individual client partition identifiers.

## 14. ASP.NET Core API

### Endpoint Reference

| HTTP Method | Endpoint                             | Access             |
| ----------- | ------------------------------------ | ------------------ |
| GET         | /                                    | Public             |
| GET         | /health                              | Public             |
| GET         | /api/fixed-window/products           | Demo client        |
| GET         | /api/sliding-window-log/products     | Demo client        |
| GET         | /api/sliding-window-counter/products | Demo client        |
| GET         | /api/token-bucket/products           | Demo client        |
| GET         | /admin/statistics                    | Demo administrator |

### Response Headers

- X-RateLimit-Remaining
- X-RateLimit-Policy
- Retry-After, when rejected

The X-RateLimit headers are application-specific
demonstration headers.

### HTTP Outcomes

| Status | Meaning                        |
| ------ | ------------------------------ |
| 200    | Request accepted               |
| 401    | Invalid or missing credentials |
| 404    | Unknown policy                 |
| 429    | Request quota exhausted        |

## 15. Configuration

Rate-limiting policies are configured through appsettings.json.

Default demonstration settings:

| Parameter             |      Value |
| --------------------- | ---------: |
| Window permit limit   |          5 |
| Window duration       | 10 seconds |
| Token capacity        |          5 |
| Refill tokens         |          1 |
| Refill period         |  2 seconds |
| Cleanup interval      | 15 seconds |
| Minimum idle duration | 60 seconds |

Policy instances are constructed at startup.
Configuration changes require an application restart.

## 16. Running the Applications

Requirements:

- .NET 10 SDK.

Execute from the repository root.

### Console Demonstrations

```bash
dotnet run \
  --project rate-limiting/algorithms/RateLimitingDemo.csproj
```

### ASP.NET Core API

```bash
dotnet run \
  --no-launch-profile \
  --project rate-limiting/api/RateLimitingDemo.Api.csproj \
  --urls http://127.0.0.1:5080
```

The API is intended to run locally.

The predefined API keys are public demonstration values,
not production credentials.

### Example Request

```bash
curl -i \
  -H "X-Api-Key: demo-client-a-key" \
  http://127.0.0.1:5080/api/token-bucket/products
```

### Quota Exhaustion Demonstration

```bash
for i in $(seq 1 7); do
  curl -s \
    -o /dev/null \
    -w "HTTP %{http_code}\n" \
    -H "X-Api-Key: demo-client-a-key" \
    http://127.0.0.1:5080/api/token-bucket/products
done
```

Results depend on existing quota state and elapsed time.

### Administrative Statistics

```bash
curl -s \
  -H "X-Api-Key: demo-admin-key" \
  http://127.0.0.1:5080/admin/statistics
```

## 17. Project Structure

    rate-limiting/
        algorithms/
            RateLimitingDemo.csproj
            IRateLimiter.cs
            RateLimitDecision.cs
            RateLimiterCoordinator.cs
            RateLimiterStatistics.cs
            FixedWindowRateLimiter.cs
            SlidingWindowLogRateLimiter.cs
            SlidingWindowCounterRateLimiter.cs
            TokenBucketRateLimiter.cs
            ManualTimeProvider.cs
            ConcurrencyLifecycleDemo.cs
            Program.cs

        api/
            RateLimitingDemo.Api.csproj
            RateLimitingOptions.cs
            RateLimitPolicyRegistry.cs
            RateLimitEndpoints.cs
            DemoClientIdentity.cs
            PartitionCleanupService.cs
            ApiAssemblyMarker.cs
            appsettings.json
            Program.cs

        README.md

Each algorithm is also accompanied by console-based
behavioural demonstrations.

Related projects:

- [Automated tests](../tests/rate-limiting/)
- [Performance benchmarks](../benchmarks/rate-limiting/)
- [Benchmark results](../benchmarks/rate-limiting/results.txt)

## 18. Automated Testing

The test suite contains 58 automated test cases.

| Category                     | Test Cases |
| ---------------------------- | ---------: |
| Shared algorithm contract    |         32 |
| Algorithm-specific behaviour |          8 |
| ASP.NET Core integration     |         18 |
| Total                        |         58 |

Coverage includes:

- Quota enforcement.
- Independent client partitions.
- Exact window boundaries.
- Rolling-window expiration.
- Weighted counter decay.
- Token replenishment.
- Fractional token precision.
- Concurrent request handling.
- Partition lifecycle management.
- Operational statistics.
- HTTP authentication outcomes.
- HTTP 429 responses.
- Retry-After information.
- Concurrent HTTP requests.

A controllable TimeProvider enables deterministic
time-based tests without real-time delays.

Execute:

```bash
dotnet test \
  tests/rate-limiting/RateLimitingDemo.Tests.csproj
```

## 19. Comparative Performance Benchmarks

The benchmark suite evaluates six traffic workloads
and approximate retained managed memory.

| Workload                         | Requests per Iteration |
| -------------------------------- | ---------------------: |
| Steady traffic                   |                  1,000 |
| Sudden burst                     |                    700 |
| Boundary burst                   |                    200 |
| High client cardinality          |                100,000 |
| Concurrent single-client traffic |                100,000 |
| Concurrent multi-client traffic  |                200,000 |
| Total                            |                401,900 |

Four algorithms and three measured iterations produce
4,822,800 measured traffic requests, excluding warmup
and memory measurements.

### Boundary Burst Comparison

For a quota of 100 requests per 10 seconds, the workload
submits 100 requests at 9.9 seconds and 100 at 10 seconds.

| Algorithm              | Expected Accepted | Expected Rejected |
| ---------------------- | ----------------: | ----------------: |
| Fixed Window           |               200 |                 0 |
| Sliding Window Log     |               100 |               100 |
| Sliding Window Counter |               100 |               100 |
| Token Bucket           |               101 |                99 |

The Token Bucket configuration uses a burst capacity of 100
and replenishes 10 tokens per second.

These expected results illustrate different enforcement
semantics rather than establishing a universally superior
algorithm.

### Benchmark Metrics

- Median execution duration.
- Request processing throughput.
- Accepted and rejected requests.
- Acceptance ratio.
- Active client partitions.
- Estimated retained managed memory.

Actual measurements are available in:

[Benchmark execution results](../benchmarks/rate-limiting/results.txt)

Run the benchmark:

```bash
dotnet run --configuration Release \
  --project benchmarks/rate-limiting/RateLimitingDemo.Benchmarks.csproj
```

### Benchmark Limitations

- Synthetic traffic patterns.
- Deterministic simulated time.
- No HTTP or network processing in algorithm benchmarks.
- Approximate managed memory measurements.
- Shared synchronization influences throughput.
- Results depend on hardware, runtime and operating conditions.

## 20. Algorithm Selection Guide

| Scenario                            | Recommended Starting Point |
| ----------------------------------- | -------------------------- |
| Simple periodic quotas              | Fixed Window               |
| Exact rolling-window enforcement    | Sliding Window Log         |
| High-cardinality approximate quotas | Sliding Window Counter     |
| Burst-friendly API traffic          | Token Bucket               |

Algorithm selection should be based on traffic patterns,
memory constraints, quota accuracy and business requirements.

A higher request acceptance ratio does not necessarily mean
that an algorithm provides better rate-limit enforcement.

## 21. Production Considerations

This project is an educational architectural reference.

A production implementation may require:

- Distributed quota state using Redis or equivalent.
- Atomic distributed permit acquisition.
- Independent partition synchronization.
- Bounded partition cardinality.
- Trusted identity and tenant resolution.
- Production authentication and authorization.
- Server-controlled policy selection.
- Global and operation-specific quotas.
- Weighted request costs.
- OpenTelemetry metrics and alerting.
- Explicit fail-open or fail-closed strategies.
- Multi-region quota coordination.
- API gateway or framework-provided rate limiting.

The implemented quotas are process-local and are reset
when the application restarts.

The policy name in the demonstration URL is intended for
algorithm comparison. Production consumers should not be
able to select a less restrictive enforcement policy.

## Technology Stack

- C#
- .NET 10
- ASP.NET Core Minimal APIs
- xUnit
- ASP.NET Core integration testing
- Dependency injection
- Background services
- Thread synchronization
- Performance benchmarking
- Mermaid architecture diagrams
