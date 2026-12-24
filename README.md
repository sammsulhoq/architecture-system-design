# Architecture & System Design

A practical software architecture and system design engineering
portfolio demonstrating scalable backend systems, distributed
system concepts, API traffic management, architectural trade-offs
and performance optimization.

Each implementation combines architectural concepts with working
C# and .NET applications, automated testing, performance benchmarking
and technical documentation.

Built and maintained by **Sammsul Hoque Choudhary**.

![C#](https://img.shields.io/badge/C%23-Language-512BD4)
![.NET](https://img.shields.io/badge/.NET-10-512BD4)
![System Design](https://img.shields.io/badge/System_Design-Architecture-0369A1)
![Automated Tests](https://img.shields.io/badge/Automated_Tests-174-success)
![Implementations](https://img.shields.io/badge/Implementations-6-success)

---

## Overview

This repository explores practical approaches to designing reliable,
maintainable and scalable software systems.

The objective is not only to implement individual system design
concepts, but also to evaluate their behaviour, engineering
trade-offs and applicability to real-world software architecture.

The implementations focus on:

- Distributed systems and backend architecture.
- Caching strategies and memory optimization.
- Probabilistic data structures.
- API traffic management.
- Concurrent request processing.
- Software reliability and fault tolerance.
- Performance measurement.
- Architectural decision-making.
- Automated software testing.

Each implementation is independently runnable.

---

## Portfolio at a Glance

| Category                        | Implementations | Automated Tests |
| ------------------------------- | --------------: | --------------: |
| Caching and Distributed Systems |               4 |              88 |
| Probabilistic Data Structures   |               1 |              28 |
| API Traffic Management          |               1 |              58 |
| **Total**                       |           **6** |         **174** |

---

## System Design Implementations

### Caching and Distributed Systems

| ID     | Implementation                                    | Key Concepts                                                         | Tests |
| ------ | ------------------------------------------------- | -------------------------------------------------------------------- | ----: |
| SD-001 | [Consistent Hashing](caching/consistent-hashing/) | Hash rings, virtual nodes, key distribution, node rebalancing        |    18 |
| SD-002 | [LRU Cache](caching/lru-cache/)                   | Least Recently Used eviction, constant-time cache operations         |    22 |
| SD-003 | [LFU Cache](caching/lfu-cache/)                   | Least Frequently Used eviction, frequency tracking, LRU tie-breaking |    23 |
| SD-004 | [Cache-Aside](caching/cache-aside/)               | TTL, negative caching, invalidation, cache stampede prevention       |    25 |

### Probabilistic Data Structures

| ID     | Implementation                              | Key Concepts                                                                  | Tests |
| ------ | ------------------------------------------- | ----------------------------------------------------------------------------- | ----: |
| SD-005 | [Bloom Filter](probabilistic/bloom-filter/) | Probabilistic membership, saturation monitoring, cache penetration prevention |    28 |

### API Traffic Management

| ID     | Implementation                  | Key Concepts                                                           | Tests |
| ------ | ------------------------------- | ---------------------------------------------------------------------- | ----: |
| SD-006 | [Rate Limiting](rate-limiting/) | Fixed Window, Sliding Window Log, Sliding Window Counter, Token Bucket |    58 |

---

## Implementation Highlights

### SD-001 — Consistent Hashing

A distributed caching simulation demonstrating predictable key
distribution across multiple cache nodes.

Key capabilities:

- Deterministic hashing.
- Virtual nodes.
- Efficient hash-ring lookup.
- Dynamic node addition and removal.
- Controlled key redistribution.
- Concurrent access.
- Comparative key redistribution benchmarks.

[Implementation](caching/consistent-hashing/) |
[Benchmark Results](caching/consistent-hashing/benchmarks/results.txt)

### SD-002 — LRU Cache

A generic Least Recently Used cache implementation combining a
dictionary with a doubly linked list.

Key capabilities:

- Constant-time average cache operations.
- Recency-based eviction.
- Configurable capacity.
- Thread-safe cache access.
- Operational statistics.
- Automated behavioural and concurrency tests.

[Implementation](caching/lru-cache/) |
[Benchmark Results](caching/lru-cache/benchmarks/results.txt)

### SD-003 — LFU Cache

A generic Least Frequently Used cache implementation using
frequency-based eviction.

Key capabilities:

- Frequency tracking.
- Frequency bucket management.
- LRU tie-breaking.
- Thread-safe cache operations.
- Cache statistics.
- Comparative eviction-policy benchmarks.

[Implementation](caching/lfu-cache/) |
[Comparative Benchmark](benchmarks/caching/eviction-policies/results.txt)

### SD-004 — Cache-Aside

A practical application of the Cache-Aside pattern using SQLite
as a persistent data source.

Key capabilities:

- On-demand cache population.
- Absolute TTL.
- Negative caching.
- Write invalidation.
- Cache stampede prevention.
- Lock striping.
- Database load measurement.
- Cache observability.

[Implementation](caching/cache-aside/) |
[Benchmark Results](benchmarks/caching/cache-aside/results.txt)

### SD-005 — Bloom Filter

A probabilistic data structure demonstrating compact membership
testing and database load reduction.

Key capabilities:

- Deterministic double hashing.
- Configurable capacity and false-positive probability.
- Thread-safe membership operations.
- Saturation monitoring.
- Estimated cardinality.
- Cache penetration prevention.
- Memory and throughput benchmarking.

[Implementation](probabilistic/bloom-filter/) |
[Benchmark Results](benchmarks/probabilistic/bloom-filter/results.txt)

### SD-006 — Rate Limiting

A comparative implementation of four rate-limiting algorithms
with practical ASP.NET Core API integration.

Implemented algorithms:

- Fixed Window Counter.
- Sliding Window Log.
- Sliding Window Counter.
- Token Bucket.

Key capabilities:

- Independent client quotas.
- Configurable traffic policies.
- Concurrent request enforcement.
- Safe inactive partition cleanup.
- HTTP 429 responses.
- Retry-After response headers.
- Operational statistics.
- ASP.NET Core integration testing.
- Comparative performance and memory benchmarks.

[Implementation](rate-limiting/) |
[Algorithm Source](rate-limiting/algorithms/) |
[ASP.NET Core API](rate-limiting/api/) |
[Benchmark Results](benchmarks/rate-limiting/results.txt)

---

## Performance Benchmarking

Performance benchmarks are designed to evaluate relevant
architectural trade-offs rather than establish a single
universally superior implementation.

| Benchmark          | Evaluation                                                              | Results                                                      |
| ------------------ | ----------------------------------------------------------------------- | ------------------------------------------------------------ |
| Consistent Hashing | Key distribution and redistribution                                     | [Results](caching/consistent-hashing/benchmarks/results.txt) |
| LRU Cache          | Cache eviction and lookup behaviour                                     | [Results](caching/lru-cache/benchmarks/results.txt)          |
| Eviction Policies  | FIFO, LRU and LFU across access patterns                                | [Results](benchmarks/caching/eviction-policies/results.txt)  |
| Cache-Aside        | Database read reduction and cache effectiveness                         | [Results](benchmarks/caching/cache-aside/results.txt)        |
| Bloom Filter       | Membership throughput, memory efficiency and false-positive probability | [Results](benchmarks/probabilistic/bloom-filter/results.txt) |
| Rate Limiting      | Traffic enforcement, concurrent processing and memory consumption       | [Results](benchmarks/rate-limiting/results.txt)              |

### Benchmark Methodology

Depending on the implementation, benchmarks evaluate:

- Execution duration.
- Operation throughput.
- Memory consumption.
- Cache hit and miss ratios.
- Database read reduction.
- Key redistribution.
- False-positive probability.
- Concurrent request behaviour.
- Accepted and rejected requests.

Benchmark results depend on hardware, runtime configuration,
workload characteristics and operating conditions.

Where applicable, theoretical expectations are distinguished
from measured execution results.

---

## Automated Testing

The repository contains automated tests covering:

- Functional correctness.
- Boundary conditions.
- Invalid input handling.
- Data consistency.
- Concurrent operations.
- Failure scenarios.
- Time-dependent behaviour.
- Persistent storage integration.
- HTTP API integration.

### Test Coverage

| Implementation     | Test Cases |
| ------------------ | ---------: |
| Consistent Hashing |         18 |
| LRU Cache          |         22 |
| LFU Cache          |         23 |
| Cache-Aside        |         25 |
| Bloom Filter       |         28 |
| Rate Limiting      |         58 |
| **Total**          |    **174** |

Tests use deterministic time providers where appropriate,
allowing time-dependent behaviour to be validated without
unnecessary execution delays.

[Explore automated tests](tests/)

---

## Engineering Approach

Each implementation follows a consistent engineering process.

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

The objective is to establish a complete understanding of
each architectural concept, including its implementation,
operational behaviour and limitations.

### Architectural Principles

| Principle                | Application                                                |
| ------------------------ | ---------------------------------------------------------- |
| Separation of Concerns   | Independent components with clear responsibilities         |
| Deterministic Behaviour  | Reproducible algorithms and test scenarios                 |
| Concurrency Correctness  | Appropriate synchronization of mutable state               |
| Observability            | Meaningful statistics and operational metrics              |
| Resource Efficiency      | Consideration of memory and computational overhead         |
| Testability              | Repeatable unit and integration tests                      |
| Architectural Trade-offs | Explicit documentation of design decisions and limitations |

---

## Repository Structure

```text
architecture-system-design/
├── caching/
│   ├── consistent-hashing/
│   │   ├── benchmarks/
│   │   │   └── results.txt
│   │   └── ConsistentHashingCache.csproj
│   │
│   ├── lru-cache/
│   │   ├── benchmarks/
│   │   │   └── results.txt
│   │   └── LruCache.csproj
│   │
│   ├── lfu-cache/
│   │   └── LfuCache.csproj
│   │
│   └── cache-aside/
│       └── CacheAside.csproj
│
├── probabilistic/
│   └── bloom-filter/
│       └── BloomFilterDemo.csproj
│
├── rate-limiting/
│   ├── algorithms/
│   │   └── RateLimitingDemo.csproj
│   └── api/
│       └── RateLimitingDemo.Api.csproj
│
├── tests/
│   ├── caching/
│   ├── probabilistic/
│   └── rate-limiting/
│
├── benchmarks/
│   ├── caching/
│   │   ├── eviction-policies/
│   │   └── cache-aside/
│   │
│   ├── probabilistic/
│   │   └── bloom-filter/
│   │
│   └── rate-limiting/
│
├── .gitignore
└── README.md
```

The structure above highlights the primary project and
benchmark locations. Implementation source files and
build artifacts are omitted for readability.

Each implementation contains its own source code,
execution instructions and technical documentation.

---

## Getting Started

### Prerequisites

- .NET 10 SDK.
- Git.

### Clone the Repository

```bash
git clone https://github.com/sammsulhoq/architecture-system-design.git
```

```bash
cd architecture-system-design
```

### Run Consistent Hashing

```bash
dotnet run \
  --project caching/consistent-hashing/ConsistentHashingCache.csproj
```

### Run LRU Cache

```bash
dotnet run \
  --project caching/lru-cache/LruCache.csproj
```

### Run LFU Cache

```bash
dotnet run \
  --project caching/lfu-cache/LfuCache.csproj
```

### Run Cache-Aside

```bash
dotnet run \
  --project caching/cache-aside/CacheAside.csproj
```

### Run Bloom Filter

```bash
dotnet run \
  --project probabilistic/bloom-filter/BloomFilterDemo.csproj
```

### Run Rate Limiting Algorithms

```bash
dotnet run \
  --project rate-limiting/algorithms/RateLimitingDemo.csproj
```

### Run the Rate Limiting API

```bash
dotnet run \
  --no-launch-profile \
  --project rate-limiting/api/RateLimitingDemo.Api.csproj \
  --urls http://127.0.0.1:5080
```

The API uses public demonstration credentials and is
intended for local execution.

### Execute Automated Tests

Example:

```bash
dotnet test \
  tests/rate-limiting/RateLimitingDemo.Tests.csproj
```

### Execute Performance Benchmarks

Example:

```bash
dotnet run --configuration Release \
  --project benchmarks/rate-limiting/RateLimitingDemo.Benchmarks.csproj
```

Additional instructions are available in the README
associated with each implementation.

---

## Technology Stack

| Area                       | Technologies                                      |
| -------------------------- | ------------------------------------------------- |
| Programming Language       | C#                                                |
| Application Runtime        | .NET 10                                           |
| Web APIs                   | ASP.NET Core                                      |
| Persistent Storage         | SQLite                                            |
| Unit Testing               | xUnit                                             |
| Integration Testing        | ASP.NET Core Test Host                            |
| Concurrency                | Thread synchronization and concurrent collections |
| Performance Analysis       | Stopwatch and managed-memory measurements         |
| Architecture Documentation | Markdown and Mermaid                              |
| Version Control            | Git and GitHub                                    |

---

## Development Roadmap

The repository is continuously expanded to cover additional
software architecture and distributed systems concepts.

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

- [ ] Circuit Breaker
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

---

## Architectural Scope

The implementations in this repository are educational
engineering references and practical architecture demonstrations.

They illustrate system design principles, implementation
strategies and operational trade-offs.

Production adoption requires additional consideration of:

- Business-specific requirements.
- Distributed coordination.
- Security and authorization.
- Infrastructure scalability.
- Failure recovery.
- Operational monitoring.
- Resource constraints.

---

## About the Author

**Sammsul Hoque Choudhary**

Senior Software Engineer | Software & Cloud Architecture |
AWS Certified Solutions Architect – Associate

Professional interests include:

- Backend software engineering.
- Distributed systems.
- Cloud-native application architecture.
- Enterprise SaaS modernization.
- Technical leadership.
- Software reliability and performance.

[GitHub Profile](https://github.com/sammsulhoq)

---

## Project Status

Actively maintained and expanded with new system design
implementations, automated tests, performance benchmarks
and architectural documentation.
