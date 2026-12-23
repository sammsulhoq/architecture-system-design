# LFU Cache — Least Frequently Used

A generic, thread-safe LFU cache implementation using C# and .NET 10, demonstrating frequency-based eviction and LRU tie-breaking through ordered frequency buckets.

## Problem Statement

Least Recently Used (LRU) prioritizes recently accessed entries. However, some applications require frequently accessed entries to remain cached even when they have not been accessed recently.

Least Frequently Used (LFU) solves this problem by tracking access frequency and evicting the entry with the lowest frequency when capacity is exhausted.

## Architecture

The implementation combines three data structures:

- A dictionary mapping keys to cache entry nodes.
- An ordered linked list of frequency buckets.
- A doubly linked list of entries within each frequency bucket.

```mermaid
flowchart TD
    Client["Application / Client"] --> Cache["LFU Cache"]
    Cache --> Lock["Synchronization Lock"]
    Lock --> Index["Dictionary: Key to Entry Node"]
    Lock --> Buckets["Ordered Frequency Buckets"]
    Cache --> Stats["Cache Statistics"]

    Buckets --> F1["Frequency 1"]
    F1 --> F2["Frequency 2"]
    F2 --> FN["Higher Frequencies"]

    F1 --> E1["Entries in Recency Order"]
    F2 --> E2["Entries in Recency Order"]
    FN --> E3["Entries in Recency Order"]
```

## Core Components

| Component       | Responsibility                                      |
| --------------- | --------------------------------------------------- |
| LfuCache        | Cache operations, frequency management and eviction |
| CacheEntry      | Key, value and frequency bucket reference           |
| FrequencyBucket | Frequency and recency-ordered entries               |
| CacheStatistics | Immutable snapshot of cache metrics                 |

## Key Features

- Generic key-value storage
- Average O(1) lookup and eviction
- Amortized average O(1) insertion
- Frequency-based eviction
- LRU tie-breaking within equal-frequency buckets
- Thread-safe cache operations
- Custom key equality comparers
- Nullable and default value support
- Removal of empty frequency buckets
- Cache statistics and frequency observability
- Automated unit and concurrency tests

## Frequency Management

Every newly inserted entry begins with frequency 1.

Successful lookups and updates increase an entry's frequency. The entry is transferred into the next frequency bucket, creating that bucket if necessary.

Empty frequency buckets are removed immediately.

Within each frequency bucket, entries are maintained in recency order.

## Eviction Strategy

When the cache reaches its capacity:

1. Identify the first frequency bucket.
2. Select its least recently used entry.
3. Remove that entry from the dictionary and frequency bucket.
4. Remove the frequency bucket if it becomes empty.
5. Insert the new entry with frequency 1.

```mermaid
sequenceDiagram
    participant Client
    participant Cache as LFU Cache
    participant Index as Dictionary
    participant Buckets as Frequency Buckets

    Client->>Cache: Put(newKey, value)
    Cache->>Index: Check key existence
    Index-->>Cache: Key not found

    alt Cache at capacity
        Cache->>Buckets: Select lowest frequency bucket
        Buckets-->>Cache: Least recently used entry
        Cache->>Index: Remove evicted entry
        Cache->>Buckets: Remove entry and empty bucket
    end

    Cache->>Buckets: Insert entry at frequency 1
    Cache->>Index: Register new entry
    Cache-->>Client: Completed
```

## Algorithmic Complexity

| Operation               | Time Complexity        |
| ----------------------- | ---------------------- |
| GET                     | O(1) average           |
| PUT                     | O(1) amortized average |
| Update                  | O(1) average           |
| Frequency promotion     | O(1)                   |
| Eviction                | O(1) average           |
| Explicit removal        | O(1) average           |
| Statistics snapshot     | O(1)                   |
| Eviction-order snapshot | O(n)                   |
| Clear                   | O(n)                   |

Space complexity: O(capacity).

The ordered frequency buckets allow minimum-frequency lookup and arbitrary entry removal without scanning frequency levels.

These complexity estimates exclude synchronization waiting time.

## Architectural Decisions

### Ordered Frequency Buckets

A linked list of frequency buckets enables constant-time access to the lowest frequency and efficient promotion between adjacent frequency values.

### LRU Tie-Breaking

Entries with identical access frequencies are ordered by recency, ensuring deterministic eviction behavior.

### Thread Safety

A single synchronization lock protects the dictionary, entry lists, frequency buckets and statistics.

### Counter Saturation

Access frequencies use 64-bit counters. Reaching the maximum counter value preserves recency ordering without overflowing the frequency counter.

### Observability

The cache exposes immutable snapshots of operation counters, frequency distribution metadata and utilization.

## Cache Statistics

- Hits and misses
- Hit and miss ratios
- Insertions and updates
- Automatic evictions
- Explicit removals
- Clear operations and cleared entries
- Frequency promotions
- Number of frequency buckets
- Minimum and maximum access frequencies
- Capacity utilization

The implementation maintains the following accounting invariant:

    Current entries =
        Insertions
        - Evictions
        - Removals
        - Cleared entries

## Getting Started

### Prerequisites

- .NET 10 SDK

Run from the repository root:

    dotnet run --project caching/lfu-cache/LfuCache.csproj

The simulation demonstrates frequency-based eviction, LRU tie-breaking, frequency promotion, data removal and statistics validation.

## Automated Testing

    dotnet test tests/caching/lfu-cache/LfuCache.Tests.csproj

The tests cover:

- Invalid capacity
- Frequency initialization
- Frequency promotion
- Eviction correctness
- LRU tie-breaking
- Frequency bucket reuse and cleanup
- Removal across frequency gaps
- Custom key comparers
- Cached null and default values
- Statistics accuracy
- Concurrent operations and eviction

## Comparative Benchmarking

LFU is evaluated alongside FIFO and LRU using identical workloads in a standalone benchmark project.

See the [Cache Eviction Strategies Benchmark](../../benchmarks/caching/eviction-policies) for the methodology and recorded results.

## Architectural Trade-offs

LFU is particularly useful when frequently accessed entries remain popular over extended periods.

However, lifetime access frequencies can cause historically popular entries to remain cached even after access patterns change.

Additional bookkeeping also increases implementation complexity compared with FIFO and LRU.

## Scope and Limitations

This is an educational, in-memory implementation rather than a production-ready caching service.

It does not currently implement:

- Frequency aging or decay
- Time-to-live expiration
- Memory-based eviction
- Distributed synchronization
- Persistence and replication
- Lock partitioning
- External telemetry integration

## Further Exploration

- LFU with frequency aging
- TinyLFU admission policies
- Adaptive caching strategies
- Segmented cache eviction
- Distributed cache invalidation
