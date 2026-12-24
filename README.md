# Architecture & System Design

A practical software architecture and system design engineering portfolio
demonstrating scalable backend systems, distributed system concepts, API traffic
management, resilience, architectural trade-offs and performance optimization.

Each implementation combines architectural concepts with working C# and .NET
applications, automated testing, comparative benchmarks and technical documentation.

Built and maintained by **Sammsul Hoque Choudhary**.

![C#](https://img.shields.io/badge/C%23-Language-512BD4)
![.NET](https://img.shields.io/badge/.NET-10-512BD4)
![System Design](https://img.shields.io/badge/System_Design-Architecture-0369A1)
![Automated Tests](https://img.shields.io/badge/Automated_Tests-215-success)
![Implementations](https://img.shields.io/badge/Implementations-7-success)

## Overview

This repository explores practical approaches to designing reliable, maintainable
and scalable software systems. Its purpose is to evaluate not only how a
design pattern works, but also its operational behaviour, limitations and
engineering trade-offs.

The implementations focus on:

- Distributed systems and backend architecture.
- Caching strategies and memory optimization.
- Probabilistic data structures.
- API traffic management and resource protection.
- Resilience and fault tolerance.
- Concurrent processing and operational observability.
- Reproducible testing and comparative performance measurement.

Each concept is independently runnable. Related supporting projects and
benchmarks complement the primary implementation.

## Portfolio at a Glance

| Category | Implementations | Automated Tests |
|---|---:|---:|
| Caching and Distributed Systems | 4 | 88 |
| Probabilistic Data Structures | 1 | 28 |
| API Traffic Management | 1 | 58 |
| Resilience and Fault Tolerance | 1 | 41 |
| **Total** | **7** | **215** |

## System Design Implementations

### Caching and Distributed Systems

| ID | Implementation | Key Concepts | Tests |
|---|---|---|---:|
| SD-001 | [Consistent Hashing](caching/consistent-hashing/) | Hash rings, virtual nodes, node rebalancing and key distribution | 18 |
| SD-002 | [LRU Cache](caching/lru-cache/) | Recency-based eviction and constant-time average cache operations | 22 |
| SD-003 | [LFU Cache](caching/lfu-cache/) | Frequency-based eviction, frequency buckets and LRU tie-breaking | 23 |
| SD-004 | [Cache-Aside](caching/cache-aside/) | TTL, negative caching, invalidation, stampede prevention and observability | 25 |

### Probabilistic Data Structures

| ID | Implementation | Key Concepts | Tests |
|---|---|---|---:|
| SD-005 | [Bloom Filter](probabilistic/bloom-filter/) | Probabilistic membership, saturation monitoring and cache penetration prevention | 28 |

### API Traffic Management

| ID | Implementation | Key Concepts | Tests |
|---|---|---|---:|
| SD-006 | [Rate Limiting](rate-limiting/) | Fixed Window, Sliding Window Log, Sliding Window Counter and Token Bucket | 58 |

### Resilience and Fault Tolerance

| ID | Implementation | Key Concepts | Tests |
|---|---|---|---:|
| SD-007 | [Circuit Breaker](resilience/circuit-breaker/) | State machine, failure policies, concurrent recovery, async execution, HTTP failure classification and observability | 41 |

## Implementation Highlights

### SD-001 — Consistent Hashing

A distributed caching simulation demonstrating predictable key distribution
across multiple cache nodes.

- Deterministic hashing and virtual nodes.
- Efficient hash-ring lookup.
- Dynamic node addition and removal.
- Controlled key redistribution and concurrent access.
- Comparative key redistribution benchmarks.

[Implementation](caching/consistent-hashing/) ·
[Benchmark results](caching/consistent-hashing/benchmarks/results.txt)

### SD-002 — LRU Cache

A generic Least Recently Used cache using a dictionary and doubly linked list.

- Constant-time average cache operations.
- Recency-based eviction and configurable capacity.
- Thread-safe access and operational statistics.
- Behavioural and concurrency tests.

[Implementation](caching/lru-cache/) ·
[Benchmark results](caching/lru-cache/benchmarks/results.txt)

### SD-003 — LFU Cache

A generic Least Frequently Used cache using frequency-based eviction.

- Frequency tracking and ordered frequency buckets.
- LRU tie-breaking.
- Thread-safe operations and cache statistics.
- Comparative FIFO, LRU and LFU eviction benchmarks.

[Implementation](caching/lfu-cache/) ·
[Comparative benchmark results](benchmarks/caching/eviction-policies/results.txt)

### SD-004 — Cache-Aside

A practical application of the Cache-Aside pattern with SQLite persistence.

- On-demand cache population, absolute TTL and negative caching.
- Write invalidation and cache stampede prevention.
- Lock striping, database load measurement and observability.

[Implementation](caching/cache-aside/) ·
[Benchmark results](benchmarks/caching/cache-aside/results.txt)

### SD-005 — Bloom Filter

A probabilistic data structure demonstrating compact membership testing and
database load reduction.

- Deterministic double hashing.
- Configurable capacity and target false-positive probability.
- Thread-safe membership operations.
- Saturation monitoring and estimated cardinality.
- Cache penetration prevention and memory benchmarking.

[Implementation](probabilistic/bloom-filter/) ·
[Benchmark results](benchmarks/probabilistic/bloom-filter/results.txt)

### SD-006 — Rate Limiting

Four rate-limiting algorithms with practical ASP.NET Core API integration.

- Fixed Window Counter, Sliding Window Log, Sliding Window Counter and Token Bucket.
- Independent client quotas, concurrent enforcement and safe partition cleanup.
- HTTP 429 responses, retry information and remaining quota headers.
- Operational statistics and HTTP integration tests.

[Implementation](rate-limiting/) ·
[Algorithm source](rate-limiting/algorithms/) ·
[ASP.NET Core API](rate-limiting/api/) ·
[Benchmark results](benchmarks/rate-limiting/results.txt)

### SD-007 — Circuit Breaker

A resilience pattern implementation with configurable failure detection,
controlled recovery and a practical HTTP dependency integration.

- Closed, Open and Half-Open state machine.
- Consecutive failures and rolling failure-rate policies.
- Single in-flight recovery probe and configurable recovery success threshold.
- Generation-based protection against stale concurrent completions.
- Synchronous and asynchronous execution, exception classification and caller cancellation.
- HTTP client adapter, runnable ASP.NET Core downstream simulator and operational statistics.
- Comparative outage, recovery and intermittent-failure simulations.

[Implementation](resilience/circuit-breaker/) ·
[Downstream HTTP simulator](resilience/circuit-breaker-downstream/) ·
[Automated tests](tests/resilience/circuit-breaker/) ·
[Benchmark results](benchmarks/resilience/circuit-breaker/results.txt)

## Performance Benchmarking

The benchmarks evaluate architectural trade-offs rather than establish a
universally superior implementation. Actual execution results are linked below.

| Benchmark | Evaluation | Results |
|---|---|---|
| Consistent Hashing | Key distribution and redistribution | [Results](caching/consistent-hashing/benchmarks/results.txt) |
| LRU Cache | Cache eviction and lookup behaviour | [Results](caching/lru-cache/benchmarks/results.txt) |
| Eviction Policies | FIFO, LRU and LFU across access patterns | [Results](benchmarks/caching/eviction-policies/results.txt) |
| Cache-Aside | Database read reduction and cache effectiveness | [Results](benchmarks/caching/cache-aside/results.txt) |
| Bloom Filter | Membership throughput, memory and false-positive probability | [Results](benchmarks/probabilistic/bloom-filter/results.txt) |
| Rate Limiting | Traffic enforcement, concurrency and memory | [Results](benchmarks/rate-limiting/results.txt) |
| Circuit Breaker | Dependency calls, failures, local rejections, recovery and execution time | [Results](benchmarks/resilience/circuit-breaker/results.txt) |

Metrics vary by workload and include execution duration, throughput, memory,
cache hit ratios, key redistribution, database call reduction, rejected
requests and downstream failure outcomes.

Measurements depend on hardware, runtime and operating conditions.
Theoretical expectations are distinguished from measured results.

## Automated Testing

| Implementation | Test Cases |
|---|---:|
| Consistent Hashing | 18 |
| LRU Cache | 22 |
| LFU Cache | 23 |
| Cache-Aside | 25 |
| Bloom Filter | 28 |
| Rate Limiting | 58 |
| Circuit Breaker | 41 |
| **Total** | **215** |

Tests cover functional correctness, input validation, boundary conditions,
data consistency, concurrency, failure scenarios, time-dependent behaviour,
persistent storage integration and HTTP integration.

Deterministic time providers are used where appropriate to validate
time-dependent behaviour without real-time delays.

[Explore automated tests](tests/)

## Engineering Approach

```mermaid
flowchart TD
    A[Problem Definition] --> B[Architecture Design]
    B --> C[Core Implementation]
    C --> D[Concurrency and Reliability]
    D --> E[Observability]
    E --> F[Automated Testing]
    F --> G[Performance Benchmarking]
    G --> H[Documentation]
```

| Principle | Application |
|---|---|
| Separation of concerns | Independent components with clear responsibilities |
| Deterministic behaviour | Reproducible algorithms and test scenarios |
| Concurrency correctness | Synchronized mutable state and explicit admission rules |
| Observability | Meaningful counters and operational statistics |
| Resource efficiency | Memory and computational trade-offs |
| Testability | Repeatable unit and integration tests |
| Architectural trade-offs | Explicit decision rationale and known limitations |

## Repository Structure

```text
architecture-system-design/
├── caching/
│   ├── consistent-hashing/
│   │   ├── benchmarks/
│   │   │   └── results.txt
│   │   └── ConsistentHashingCache.csproj
│   ├── lru-cache/
│   │   ├── benchmarks/
│   │   │   └── results.txt
│   │   └── LruCache.csproj
│   ├── lfu-cache/
│   │   └── LfuCache.csproj
│   └── cache-aside/
│       └── CacheAside.csproj
├── probabilistic/
│   └── bloom-filter/
│       └── BloomFilterDemo.csproj
├── rate-limiting/
│   ├── algorithms/
│   │   └── RateLimitingDemo.csproj
│   └── api/
│       └── RateLimitingDemo.Api.csproj
├── resilience/
│   ├── circuit-breaker/
│   │   ├── CircuitBreakerDemo.csproj
│   │   └── validate.sh
│   └── circuit-breaker-downstream/
│       └── CircuitBreakerDemo.Downstream.csproj
├── tests/
│   ├── caching/
│   ├── probabilistic/
│   ├── rate-limiting/
│   └── resilience/
│       └── circuit-breaker/
├── benchmarks/
│   ├── caching/
│   │   ├── eviction-policies/
│   │   └── cache-aside/
│   ├── probabilistic/
│   │   └── bloom-filter/
│   ├── rate-limiting/
│   └── resilience/
│       └── circuit-breaker/
├── .gitignore
└── README.md
```

Primary projects and benchmark locations are shown; individual source files,
test files and generated build artifacts are omitted for readability.

## Getting Started

### Prerequisites

- .NET 10 SDK.
- Git.
- Bash for the optional validation scripts.

```bash
git clone https://github.com/sammsulhoq/architecture-system-design.git
cd architecture-system-design
```

### Run Console Demonstrations

```bash
dotnet run --project caching/consistent-hashing/ConsistentHashingCache.csproj
dotnet run --project caching/lru-cache/LruCache.csproj
dotnet run --project caching/lfu-cache/LfuCache.csproj
dotnet run --project caching/cache-aside/CacheAside.csproj
dotnet run --project probabilistic/bloom-filter/BloomFilterDemo.csproj
dotnet run --project rate-limiting/algorithms/RateLimitingDemo.csproj
dotnet run --project resilience/circuit-breaker/CircuitBreakerDemo.csproj
```

### Run the Rate Limiting API

```bash
dotnet run --no-launch-profile \
  --project rate-limiting/api/RateLimitingDemo.Api.csproj \
  --urls http://127.0.0.1:5080
```

### Run the Circuit Breaker HTTP Demonstration

In the first terminal:

```bash
dotnet run --project resilience/circuit-breaker-downstream/CircuitBreakerDemo.Downstream.csproj
```

In a second terminal:

```bash
dotnet run --project resilience/circuit-breaker/CircuitBreakerDemo.csproj -- --http
```

Both API examples are intended for local demonstration, not exposure to public traffic.

### Execute Automated Tests

```bash
dotnet test tests/rate-limiting/RateLimitingDemo.Tests.csproj
dotnet test tests/resilience/circuit-breaker/CircuitBreakerDemo.Tests.csproj
```

### Execute Performance Benchmarks

```bash
dotnet run --configuration Release \
  --project benchmarks/resilience/circuit-breaker/CircuitBreakerDemo.Benchmarks.csproj
```

To build, run, test and capture the Circuit Breaker benchmark in one command:

```bash
bash resilience/circuit-breaker/validate.sh
```

Additional execution instructions are available in each implementation README.

## Technology Stack

| Area | Technologies |
|---|---|
| Programming language | C# |
| Application runtime | .NET 10 |
| Web APIs | ASP.NET Core |
| HTTP integrations | HttpClient and HttpMessageHandler |
| Persistent storage | SQLite |
| Unit and integration testing | xUnit, ASP.NET Core Test Host and controlled HTTP handlers |
| Concurrency | Thread synchronization, concurrent collections and asynchronous tasks |
| Performance analysis | Stopwatch and managed-memory measurements |
| Technical documentation | Markdown and Mermaid |
| Version control | Git and GitHub |

## Development Roadmap

### Caching and Distributed Systems

- [x] Consistent Hashing
- [x] LRU Cache
- [x] LFU Cache
- [x] Cache-Aside
- [ ] Cache Replication
- [ ] Distributed Cache Coordination

### Probabilistic Data Structures

- [x] Bloom Filter
- [ ] Counting Bloom Filter
- [ ] Count-Min Sketch
- [ ] HyperLogLog

### API Traffic Management

- [x] Fixed Window Counter
- [x] Sliding Window Log
- [x] Sliding Window Counter
- [x] Token Bucket
- [ ] Distributed Rate Limiting
- [ ] Load Balancing

### Resilience and Fault Tolerance

- [x] Circuit Breaker
- [ ] Retry with Exponential Backoff
- [ ] Bulkhead Isolation
- [ ] Timeout Pattern
- [ ] Fallback Pattern

### Distributed Messaging

- [ ] Message Queue
- [ ] Publish-Subscribe
- [ ] Dead Letter Queue
- [ ] Idempotent Consumer
- [ ] Transactional Outbox

### Distributed Data Management

- [ ] Saga Pattern
- [ ] CQRS
- [ ] Event Sourcing
- [ ] Distributed Locking
- [ ] Optimistic Concurrency Control

### Multi-Tenant SaaS Architecture

- [ ] Tenant Isolation
- [ ] Tenant-Aware Data Access
- [ ] Tenant-Specific Resource Quotas
- [ ] Configuration-Driven Workflows

## Architectural Scope

These implementations are practical architecture demonstrations and
educational engineering references, not production-ready infrastructure.

Production adoption requires additional consideration of business requirements,
distributed coordination, security, scalability, failure recovery, monitoring
and resource constraints.

## About the Author

**Sammsul Hoque Choudhary**

Senior Software Engineer | Software & Cloud Architecture |
AWS Certified Solutions Architect – Associate

Professional interests: backend engineering, distributed systems, cloud-native
architecture, enterprise SaaS modernization, technical leadership, software
reliability and performance.

[GitHub Profile](https://github.com/sammsulhoq)

## Project Status

Actively maintained and expanded with new implementations, automated tests,
benchmarks and architecture documentation.
