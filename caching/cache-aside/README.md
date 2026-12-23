# Cache-Aside Pattern in C# and .NET

A practical implementation of the Cache-Aside architectural
pattern using .NET 10, an in-memory cache and SQLite as a
persistent data source.

The implementation demonstrates cache lifecycle management,
absolute TTL, negative caching, concurrent access, cache
stampede prevention, observability and data consistency
considerations.

## 1. Problem Statement

Repeated access to a persistent data source can increase
database load, request latency and infrastructure costs.

Cache-Aside addresses this challenge by loading data into
a cache on demand and reusing cached results for subsequent
requests.

The application explicitly manages the relationship between
the cache and the underlying data source.

## 2. High-Level Architecture

```mermaid
flowchart LR
    Client[Client Application] --> Service[Product Service]

    Service --> Cache[In-Memory Cache]
    Service --> Locks[Striped Synchronization]
    Service --> Repository[Product Repository]
    Service --> Metrics[Cache Metrics]

    Repository --> DB[(SQLite)]
```

### Component Responsibilities

| Component               | Responsibility                              |
| ----------------------- | ------------------------------------------- |
| ProductService          | Coordinates cache and repository operations |
| CacheEntry              | Stores a product, timestamp and TTL         |
| IProductRepository      | Abstracts persistent data access            |
| SqliteProductRepository | Implements SQLite persistence               |
| StripedLock             | Coordinates concurrent operations           |
| CacheMetrics            | Maintains thread-safe counters              |
| CacheStatistics         | Provides immutable metrics snapshots        |

## 3. Read Operation

```mermaid
sequenceDiagram
    participant Client
    participant Service as ProductService
    participant Cache
    participant Repository
    participant DB as SQLite

    Client->>Service: GetProduct(id)
    Note over Service: Acquire lock stripe
    Service->>Cache: Lookup key

    alt Valid cache entry
        Cache-->>Service: Product or cached null
        Service-->>Client: Cached result
    else Missing or expired entry
        Service->>Repository: GetById(id)
        Repository->>DB: SELECT product
        DB-->>Repository: Query result
        Repository-->>Service: Product or null
        Service->>Cache: Store result with TTL
        Service-->>Client: Query result
    end
```

## 4. Write Operation and Cache Invalidation

The implementation uses a write-to-database followed by
cache invalidation strategy.

```mermaid
sequenceDiagram
    participant Client
    participant Service as ProductService
    participant Repository
    participant DB as SQLite
    participant Cache

    Client->>Service: SaveProduct(product)
    Note over Service: Acquire lock stripe
    Service->>Repository: Upsert(product)
    Repository->>DB: Persist product

    alt Successful write
        DB-->>Repository: Success
        Repository-->>Service: Success
        Service->>Cache: Remove cached entry
        Service-->>Client: Success
    else Database failure
        DB-->>Repository: Failure
        Repository-->>Service: Exception
        Service-->>Client: Exception
    end
```

Cache invalidation occurs only after a successful repository
write.

The same synchronization stripe is used for reads, writes
and invalidations involving the same key.

## 5. Cache Lifecycle Management

### Absolute TTL

Cached products expire after a configurable duration.

- Default positive TTL: 5 minutes.
- Default negative TTL: 30 seconds.
- Cache hits do not extend the expiration period.
- Expired entries are removed when accessed.
- TimeProvider enables deterministic expiration testing.

Expiration uses elapsed time rather than wall-clock timestamps.

### Negative Caching

Missing records are cached for a shorter duration to prevent
repeated database queries for nonexistent records.

Creating a previously missing product through ProductService
invalidates its negative cache entry.

Repository exceptions are not cached as missing records.

## 6. Cache Stampede Prevention

Multiple requests for the same uncached or expired key can
cause redundant database reads.

The implementation uses:

- ConcurrentDictionary for concurrent cache storage.
- Lock striping for bounded synchronization overhead.
- A shared synchronization stripe for operations on the same key.
- Cache lookup after acquiring the corresponding lock.

```mermaid
sequenceDiagram
    participant A as Request A
    participant B as Request B
    participant Service as ProductService
    participant DB as SQLite

    A->>Service: GetProduct(id)
    Note over Service: Acquire lock

    B->>Service: GetProduct(id)
    Note over B,Service: Wait for corresponding lock

    Service->>DB: Load product
    DB-->>Service: Product

    Note over Service: Populate cache
    Service-->>A: Product
    Note over Service: Release lock

    Note over Service: Request B acquires lock
    Note over Service: Read populated cache
    Service-->>B: Product
```

The default configuration uses 64 lock stripes.

Different keys can execute concurrently when they map to
different stripes. Keys mapped to the same stripe are
serialized.

Synchronization is limited to a single ProductService instance.

## 7. Observability

The implementation maintains counters for:

- Positive cache hits.
- Negative cache hits.
- Cache misses.
- Cache expirations.
- Database read attempts.
- Explicit cache invalidations.
- Total classified read requests.

### Cache Hit Ratio

    Hit Ratio = (Positive Hits + Negative Hits) / Total Requests

### Database Avoidance Ratio

    Database Avoidance Ratio = 1 - (Database Reads / Total Requests)

Thread-safe counters are maintained using Interlocked.

Statistics snapshots are immutable, but individual counters
are not captured atomically as a single transaction during
concurrent activity.

## 8. Failure Handling

| Scenario                      | Behaviour                                        |
| ----------------------------- | ------------------------------------------------ |
| Product does not exist        | Cache null using negative TTL                    |
| Repository read fails         | Propagate exception without caching failure      |
| Repository write fails        | Do not explicitly invalidate existing entry      |
| Cache entry expires           | Reload from the repository                       |
| Reload of expired entry fails | Propagate exception without serving expired data |
| Concurrent cache misses       | Coordinate cache population using lock striping  |
| Explicit cache invalidation   | Reload on the next request                       |

## 9. Architectural Decisions

| Decision             | Rationale                              | Trade-off                                     |
| -------------------- | -------------------------------------- | --------------------------------------------- |
| Cache-Aside          | Application-controlled cache lifecycle | Additional application complexity             |
| In-memory cache      | Simplicity and low lookup overhead     | Process-local storage                         |
| Absolute TTL         | Predictable entry freshness window     | Additional database reads after expiration    |
| Negative caching     | Reduce repeated missing-record queries | Temporarily cached absence                    |
| Lock striping        | Bounded synchronization resources      | Potential contention between unrelated keys   |
| SQLite               | Reproducible persistent data source    | Not representative of remote database latency |
| Interlocked counters | Lightweight observability              | Non-atomic multi-counter snapshots            |

## 10. Project Structure

    caching/cache-aside/
        AssemblyInfo.cs
        CacheAside.csproj
        CacheEntry.cs
        CacheMetrics.cs
        CacheStatistics.cs
        IProductRepository.cs
        Product.cs
        ProductService.cs
        Program.cs
        SqliteProductRepository.cs
        StripedLock.cs
        README.md

Related projects:

- [Automated tests](../../tests/caching/cache-aside/)
- [Performance benchmarks](../../benchmarks/caching/cache-aside/)
- [Benchmark execution results](../../benchmarks/caching/cache-aside/results.txt)

## 11. Running the Application

Requirements:

- .NET 10 SDK.

From the repository root:

```bash
dotnet run --project caching/cache-aside/CacheAside.csproj
```

## 12. Automated Testing

The test suite contains 25 test cases:

| Category              | Test Cases |
| --------------------- | ---------: |
| Basic cache behaviour |          3 |
| TTL behaviour         |          4 |
| Negative caching      |          4 |
| Data consistency      |          4 |
| Failure scenarios     |          3 |
| Concurrency           |          3 |
| Observability         |          2 |
| SQLite integration    |          2 |
| Total                 |         25 |

The unit tests use an in-memory repository and a controllable
time provider. The integration tests use isolated temporary
SQLite databases.

Execute the tests:

```bash
dotnet test tests/caching/cache-aside/CacheAside.Tests.csproj
```

## 13. Performance Benchmark

The benchmark compares direct SQLite access against the
Cache-Aside implementation across five workloads.

| Workload            | Requests | Expected Direct Reads | Expected Cached Reads |
| ------------------- | -------: | --------------------: | --------------------: |
| Cold cache          |    1,000 |                 1,000 |                 1,000 |
| Warm cache          |   10,000 |                10,000 |                     0 |
| Missing keys        |   10,000 |                10,000 |                    10 |
| Mixed workload      |   10,000 |                10,000 |                   110 |
| Concurrent requests |    1,000 |                 1,000 |                     1 |

These are expected database read counts derived from the
workload definitions.

Warm-cache measurements exclude initial cache population.

Measured execution times, throughput, database reads and
cache hit ratios are available in the
[benchmark results](../../benchmarks/caching/cache-aside/results.txt).

The workloads are executed three times, with alternating
execution order to reduce measurement bias.

Run the benchmark in Release configuration:

```bash
dotnet run --configuration Release \
  --project benchmarks/caching/cache-aside/CacheAside.Benchmarks.csproj
```

### Benchmark Limitations

- Local SQLite database rather than a remote database.
- Synthetic workloads.
- Process-local caching and synchronization.
- Long TTLs isolate cache lookup performance.
- Results depend on hardware, runtime and operating conditions.
- The benchmark reports elapsed duration, not percentile latency.

## 14. Production Considerations

This implementation is an educational reference rather than
a production-ready caching platform.

A production implementation may require:

- Distributed cache storage using Redis or equivalent.
- Distributed invalidation and coordination.
- Bounded cache capacity and eviction policies.
- Proactive expiration and memory management.
- TTL jitter to reduce simultaneous expirations.
- Asynchronous network I/O and cancellation.
- Metrics export using OpenTelemetry.
- Appropriate timeout and retry policies.
- Explicit stale-data handling strategies.

External database updates are not immediately reflected in the
cache unless invalidation occurs or the affected entry expires.

The in-memory cache is unbounded, and expired entries may
remain allocated until accessed or explicitly removed.

## 15. Related System Design Concepts

- [Consistent Hashing](../consistent-hashing/)
- [LRU Cache](../lru/)
- [LFU Cache](../lfu/)

## Technology Stack

- C#
- .NET 10
- SQLite
- xUnit
- Concurrent collections
- Thread synchronization
- Performance benchmarking
- Mermaid architecture diagrams
