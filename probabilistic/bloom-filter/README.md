# Bloom Filter in C# and .NET

A practical implementation of a probabilistic data structure
using .NET 10, demonstrating memory-efficient membership
testing, deterministic hashing, thread safety, saturation
monitoring and database load reduction.

The project also demonstrates the application of Bloom Filters
in preventing cache penetration.

## 1. Problem Statement

Large-scale applications frequently perform membership
checks before executing expensive operations such as
database queries, network requests or storage lookups.

Maintaining an exact collection of all known keys can
consume significant memory.

A Bloom Filter provides a compact, probabilistic alternative
that can determine whether an element is definitely absent
or possibly present.

## 2. Key Characteristics

| Characteristic       | Behaviour                                                        |
| -------------------- | ---------------------------------------------------------------- |
| Membership accuracy  | Probabilistic                                                    |
| False positives      | Possible                                                         |
| False negatives      | Not possible for correctly inserted elements in an intact filter |
| Insertion complexity | O(k) bit probes                                                  |
| Lookup complexity    | O(k) bit probes                                                  |
| Individual deletion  | Not supported                                                    |
| Memory allocation    | Fixed at initialization                                          |
| Thread safety        | Synchronized access                                              |

The complexity figures exclude the cost of hashing
the input value.

## 3. High-Level Architecture

```mermaid
flowchart LR
    Client[Client Application] --> Service[Bloom Protected Product Service]

    Service --> Filter[Bloom Filter]
    Filter --> Hash[SHA-256 Double Hashing]
    Hash --> Bits[Bit Array]

    Service --> Repository[Product Repository]
    Repository --> DB[(SQLite)]

    Filter --> Stats[Filter Statistics]
    Service --> Metrics[Lookup Statistics]
```

## 4. Component Responsibilities

| Component                    | Responsibility                                    |
| ---------------------------- | ------------------------------------------------- |
| BloomFilter                  | Membership insertion and lookup                   |
| BloomFilterStatistics        | Occupancy, saturation and probability estimates   |
| BloomLookupStatistics        | Database avoidance and lookup outcomes            |
| BloomProtectedProductService | Coordinates membership checks and database access |
| IProductRepository           | Abstracts persistent data access                  |
| SqliteProductRepository      | Implements SQLite persistence                     |
| CachePenetrationDemo         | Demonstrates practical database protection        |

## 5. Bloom Filter Internals

The implementation uses a compact bit array.

When an element is inserted, multiple bit positions are
calculated using deterministic hashing and set to true.

During lookup:

- If any required bit is unset, the element is definitely absent.
- If every required bit is set, the element is possibly present.
- The filter does not independently establish exact membership.

### Double Hashing

Two base hash values are extracted from a SHA-256 digest.

Multiple bit positions are generated using:

    index(i) = (h1 + i * h2) mod m

Where:

- h1 and h2 are derived hash values.
- i represents the probe iteration.
- m represents the bit-array size.

The implementation adjusts a zero-valued modular step to one.

Double hashing avoids computing a separate cryptographic
digest for every bit probe.

## 6. Capacity and Probability

The required bit-array size is approximated using:

    m = ceil(-n * ln(p) / (ln(2)^2))

The recommended number of hash probes is:

    k = max(1, round((m / n) * ln(2)))

Where:

- n = expected number of inserted elements.
- p = target false-positive probability.
- m = required number of bits.
- k = number of hash probes.

The target probability is a theoretical design parameter,
not an exact guarantee about observed false positives.

### Example Configuration

| Expected elements | Target FPR | Bit count | Hash probes |
| ----------------: | ---------: | --------: | ----------: |
|             1,000 |         1% |     9,586 |           7 |
|            10,000 |         1% |    95,851 |           7 |
|           100,000 |         1% |   958,506 |           7 |
|         1,000,000 |         1% | 9,585,059 |           7 |

## 7. Membership Lookup

```mermaid
flowchart TD
    A[Membership request] --> B[Calculate hash probes]
    B --> C{Are all required bits set?}

    C -->|No| D[Definitely absent]
    C -->|Yes| E[Possibly present]
```

A positive membership result must be verified against
the authoritative data source when exact membership
is required.

## 8. Thread Safety

The filter uses synchronized access to its shared bit array.

Hash computation is performed outside the critical section.

Insertion, membership lookup and statistics snapshots
coordinate access to shared mutable state.

This approach provides straightforward correctness
guarantees but serializes access to the bit array.

Higher-throughput implementations could explore
reader-writer synchronization or atomic word-level updates.

## 9. Saturation and Observability

The implementation maintains:

- Insertion attempts, including duplicates.
- Occupied and unoccupied bits.
- Bit occupancy ratio.
- Estimated distinct element count.
- Estimated capacity utilization.
- Estimated false-positive probability.
- Target probability warning.
- Full saturation indicator.

The number of occupied bits is tracked incrementally,
avoiding a full bit-array scan when statistics are requested.

### Estimated False-Positive Probability

    p_estimated = occupancy^k

### Estimated Cardinality

    n_estimated = -(m / k) * ln(1 - occupancy)

Both calculations are approximate.

When every bit is set, the filter becomes fully saturated
and accepts all membership queries.

A saturated filter must be reconstructed or replaced
to recover its usefulness.

## 10. Cache Penetration Prevention

Cache penetration occurs when incoming requests repeatedly
reference nonexistent records, particularly when requests
contain large numbers of distinct missing keys.

A Bloom Filter can reject many such requests before
the application queries its database.

```mermaid
sequenceDiagram
    participant Client
    participant Service
    participant Filter as Bloom Filter
    participant DB as Repository

    Client->>Service: GetProduct(id)
    Service->>Filter: MightContain(id)

    alt Definitely absent
        Filter-->>Service: False
        Service-->>Client: Not found
    else Possibly present
        Filter-->>Service: True
        Service->>DB: GetById(id)
        DB-->>Service: Product or null
        Service-->>Client: Result
    end
```

The database remains the authoritative data source.

## 11. Filter Initialization

During service initialization, existing product identifiers
are loaded from the database into the Bloom Filter.

This ensures that the service starts with membership
information corresponding to existing records.

The demonstration assumes that database writes are
controlled by the service and that no independent writer
changes membership during initialization.

Filter initialization introduces startup time and
database scanning overhead.

## 12. Write Ordering and Membership Consistency

The implementation updates the Bloom Filter before
persisting a product.

```mermaid
sequenceDiagram
    participant Client
    participant Service
    participant Filter as Bloom Filter
    participant DB as Repository

    Client->>Service: SaveProduct(product)
    Service->>Filter: Add(product.Id)
    Filter-->>Service: Membership updated
    Service->>DB: Upsert(product)

    alt Successful write
        DB-->>Service: Success
        Service-->>Client: Success
    else Database failure
        DB-->>Service: Exception
        Service-->>Client: Exception
    end
```

If the database write fails, the filter may contain
additional occupied bits.

This can result in unnecessary database lookups but
does not incorrectly hide a committed record.

The ordering provides protection within the assumptions
of this single-instance demonstration. It does not
independently solve distributed membership consistency.

## 13. Failure Handling

| Scenario                  | Behaviour                                  |
| ------------------------- | ------------------------------------------ |
| Definitely absent key     | Reject without querying database           |
| False-positive membership | Query database for authoritative result    |
| Database read failure     | Propagate exception                        |
| Database write failure    | Membership bits may remain set             |
| Duplicate insertion       | Preserve membership without resetting bits |
| Capacity overflow         | Increasing false-positive probability      |
| Full saturation           | Every lookup returns possibly present      |
| Service restart           | Reconstruct filter from persistent data    |
| External database write   | Potential stale membership information     |

## 14. Architectural Decisions

| Decision                         | Rationale                            | Trade-off                                     |
| -------------------------------- | ------------------------------------ | --------------------------------------------- |
| BitArray                         | Compact memory representation        | Fixed capacity                                |
| SHA-256                          | Stable deterministic hashing         | Computational overhead                        |
| Double hashing                   | Reuse a single digest                | Probe correlation is possible                 |
| Synchronization lock             | Straightforward correctness          | Serialized access                             |
| Incremental bit counting         | Efficient statistics snapshots       | Additional insertion work                     |
| Filter-first writes              | Avoid hiding newly committed records | Failed writes can leave occupied bits         |
| SQLite                           | Reproducible persistent data source  | Not representative of remote database latency |
| Filter reconstruction on startup | Restore existing membership          | Database scanning overhead                    |

## 15. Project Structure

    probabilistic/bloom-filter/
        AssemblyInfo.cs
        BloomFilter.cs
        BloomFilterStatistics.cs
        BloomLookupStatistics.cs
        BloomProtectedProductService.cs
        CachePenetrationDemo.cs
        IProductRepository.cs
        Product.cs
        SqliteProductRepository.cs
        BloomFilterDemo.csproj
        Program.cs
        README.md

Related projects:

- [Automated tests](../../tests/probabilistic/bloom-filter/)
- [Performance benchmarks](../../benchmarks/probabilistic/bloom-filter/)
- [Benchmark results](../../benchmarks/probabilistic/bloom-filter/results.txt)

## 16. Running the Application

Requirements:

- .NET 10 SDK.

From the repository root:

```bash
dotnet run \
  --project probabilistic/bloom-filter/BloomFilterDemo.csproj
```

## 17. Automated Testing

The test suite contains 28 automated test cases.

| Category                              | Test Cases |
| ------------------------------------- | ---------: |
| Configuration and input validation    |          5 |
| Membership and hashing                |          5 |
| Saturation and statistics             |          3 |
| Filter concurrency                    |          2 |
| Service behaviour and consistency     |          7 |
| Failure handling                      |          2 |
| Service observability and concurrency |          2 |
| SQLite integration                    |          2 |
| Total                                 |         28 |

Tests cover membership correctness, duplicate insertion,
deterministic hashing, saturation, concurrent operations,
database avoidance, failure handling and filter reconstruction.

Execute:

```bash
dotnet test \
  tests/probabilistic/bloom-filter/BloomFilterDemo.Tests.csproj
```

## 18. Performance Benchmarks

The benchmark suite evaluates:

1. Bloom Filter versus HashSet membership throughput.
2. Approximate retained managed memory.
3. Theoretical versus observed false-positive probability.
4. Saturation at different capacity utilization levels.
5. Direct SQLite versus Bloom Filter protected database access.

### Membership Comparison

| Characteristic          | HashSet            | Bloom Filter        |
| ----------------------- | ------------------ | ------------------- |
| Membership accuracy     | Exact              | Probabilistic       |
| Original key references | Retained           | Not required        |
| Individual deletion     | Supported          | Not supported       |
| False positives         | No                 | Possible            |
| Memory behaviour        | Grows with entries | Fixed allocation    |
| Lookup overhead         | Hash lookup        | Multiple bit probes |

The Bloom Filter is not necessarily faster than HashSet
for local membership testing.

Its primary architectural benefits are compact storage
and the ability to avoid more expensive downstream operations.

### Database Workload

The database benchmark uses:

- 1,000 existing product requests.
- 10,000 distinct missing-key requests.
- 11,000 total requests.
- A target false-positive probability of 1%.

The workload theoretically permits approximately 90%
database read reduction, assuming the observed false-positive
rate is close to the target.

Actual results are recorded in:

[Benchmark execution results](../../benchmarks/probabilistic/bloom-filter/results.txt)

Execute in Release configuration:

```bash
dotnet run --configuration Release \
  --project benchmarks/probabilistic/bloom-filter/BloomFilterDemo.Benchmarks.csproj
```

### Benchmark Limitations

- Synthetic workloads.
- Approximate managed-memory measurements.
- Preallocated key strings excluded from memory comparison.
- Single-threaded membership performance measurements.
- Local SQLite database with connection pooling disabled.
- Filter initialization measured separately.
- Execution results depend on hardware and runtime conditions.

## 19. Production Considerations

This implementation is an educational architectural
reference rather than a production-ready distributed
membership service.

Potential production requirements include:

- Distributed membership synchronization.
- Atomic or highly concurrent bit-array operations.
- Persistent filter snapshots.
- Safe filter reconstruction and replacement.
- Automated saturation monitoring.
- Capacity planning.
- Optimized non-cryptographic hashing.
- Counting Bloom Filters where deletion is required.
- Scalable Bloom Filters for growing datasets.
- Fallback to authoritative storage when membership
  completeness cannot be guaranteed.

Incorrectly synchronized membership information can
cause application-level false negatives even though an
intact standard Bloom Filter does not produce false
negatives for correctly inserted elements.

## 20. Related System Design Concepts

- [Consistent Hashing](../../caching/consistent-hashing/)
- [Cache-Aside](../../caching/cache-aside/)

## Technology Stack

- C#
- .NET 10
- SQLite
- SHA-256
- Probabilistic data structures
- Thread synchronization
- xUnit
- Performance benchmarking
- Mermaid architecture diagrams
