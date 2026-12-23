# LRU Cache — Least Recently Used

A generic, thread-safe LRU cache implementation in C# and .NET 10, demonstrating efficient cache eviction, concurrency management, observability, automated testing and workload-based performance analysis.

## Problem Statement

Caches have finite storage capacity. When the capacity is reached, an eviction policy determines which existing entry should be removed to make room for a new one.

Least Recently Used (LRU) evicts the entry that has not been accessed for the longest time, based on the principle of temporal locality.

## Architecture

The implementation combines a hash map and a doubly linked list to achieve efficient lookups and recency management.

```mermaid
flowchart TD
    Client["Application / Client"] --> Cache["LRU Cache"]
    Cache --> Lock["Synchronization Lock"]
    Lock --> HashMap["Dictionary: Key to List Node"]
    Lock --> List["Doubly Linked List"]
    List --> MRU["Head: Most Recently Used"]
    List --> LRU["Tail: Least Recently Used"]
    Cache --> Metrics["Cache Statistics"]
```

## Core Components

| Component       | Responsibility                                     |
| --------------- | -------------------------------------------------- |
| LruCache        | Generic, thread-safe cache and eviction management |
| CacheStatistics | Immutable snapshot of cache metrics                |
| FifoCache       | Reference eviction strategy for benchmarking       |
| CacheBenchmark  | Reproducible workload comparison                   |

## Key Features

- Generic key and value types
- Average O(1) lookup and amortized average O(1) insertion
- Capacity-based eviction
- Doubly linked list for recency tracking
- Thread-safe cache operations
- Custom key equality comparers
- Support for nullable and default values
- Immutable statistics snapshots
- Automated unit and concurrency tests
- Comparative LRU and FIFO benchmarking

## High-Level Design

The dictionary maps each key directly to its associated linked-list node.

The linked list maintains entries in recency order:

- Head: Most recently used entry
- Tail: Least recently used entry

A successful lookup moves its entry to the head. When an insertion exceeds the cache capacity, the tail entry is removed from both data structures.

## Low-Level Design

```mermaid
classDiagram
    class LruCache {
        +Capacity
        +Count
        +TryGet(key, value)
        +Put(key, value)
        +Remove(key)
        +Clear()
        +GetRecencyOrder()
        +GetStatistics()
    }

    class CacheStatistics {
        +Hits
        +Misses
        +Insertions
        +Updates
        +Evictions
        +HitRatio
        +Utilization
    }

    class CacheEntry {
        +Key
        +Value
    }

    LruCache *-- CacheEntry
    LruCache ..> CacheStatistics : creates snapshot
```

## Eviction Sequence

```mermaid
sequenceDiagram
    participant Client
    participant Cache as LRU Cache
    participant Index as Dictionary
    participant List as Linked List

    Client->>Cache: Put(newKey, value)
    Cache->>Index: Check existing key
    Index-->>Cache: Key not found
    Cache->>Index: Insert key and node reference
    Cache->>List: Add node at head

    alt Capacity exceeded
        Cache->>List: Identify tail entry
        Cache->>Index: Remove evicted key
        Cache->>List: Remove tail entry
    end

    Cache-->>Client: Operation completed
```

## Algorithmic Complexity

| Operation           | Time Complexity        |
| ------------------- | ---------------------- |
| GET                 | O(1) average           |
| PUT                 | O(1) amortized average |
| Update              | O(1) average           |
| Remove              | O(1) average           |
| Eviction            | O(1) average           |
| Statistics snapshot | O(1)                   |
| Recency snapshot    | O(n)                   |
| Clear               | O(n)                   |

Space complexity: O(capacity).

These estimates exclude synchronization waiting time.

## Architectural Decisions

### Hash Map and Doubly Linked List

The hash map provides direct access to entries, while the linked list enables efficient repositioning and eviction of known nodes.

### Thread Safety

A single synchronization lock protects the dictionary, linked list and statistics.

A successful GET modifies recency ordering, making a conventional reader-writer lock less advantageous for this particular implementation.

### Lookup Semantics

TryGet distinguishes between missing entries and cached null or default values.

### Observability

Statistics are maintained under the same synchronization boundary as cache operations. This provides internally consistent snapshots of cache activity.

## Cache Metrics

The implementation exposes:

- Cache hits and misses
- Hit and miss ratios
- Insertions and updates
- Automatic evictions
- Explicit removals
- Clear operations and cleared entries
- Current entry count and capacity utilization

The following accounting invariant is maintained:

    Current entries =
        Insertions
        - Evictions
        - Removals
        - Cleared entries

## Getting Started

### Prerequisites

- .NET 10 SDK

Run from the repository root:

    dotnet run --project caching/lru-cache/LruCache.csproj

The simulation demonstrates eviction ordering, entry updates, explicit removal, nullable values and statistics validation.

## Automated Testing

    dotnet test tests/caching/lru-cache/LruCache.Tests.csproj

Test coverage includes:

- Invalid capacity
- Cache lookup and update behavior
- Recency ordering
- Capacity enforcement
- Eviction correctness
- Custom equality comparers
- Nullable and default values
- Statistics accuracy
- Concurrent cache requests
- Concurrent capacity-based eviction

## Performance Benchmarking

The benchmark compares LRU and FIFO eviction strategies using identical request sequences.

Configuration:

- 100,000 requests per workload
- Cache capacity of 100 entries
- Deterministic random seed
- Five measured iterations
- Warm-up runs
- Alternating execution order

### Workloads

| Workload         | Description                                          |
| ---------------- | ---------------------------------------------------- |
| Working Set Fits | Repeated access to 80 distinct keys                  |
| Hot-Cold Traffic | Frequently accessed keys mixed with unique cold keys |
| Uniform Random   | Random access across 1,000 distinct keys             |
| Sequential Scan  | Repeating sequential access across 1,000 keys        |

Execute:

    dotnet run --project caching/lru-cache/LruCache.csproj \
        --configuration Release -- --benchmark

See the [recorded benchmark results](benchmarks/results.txt) for measured hit ratios, eviction counts and routing throughput.

## Architectural Trade-offs

| LRU                           | FIFO                                             |
| ----------------------------- | ------------------------------------------------ |
| Access-based eviction         | Insertion-based eviction                         |
| Maintains recency information | Simpler eviction ordering                        |
| Can exploit temporal locality | Does not account for access frequency or recency |
| Additional per-entry metadata | Lower bookkeeping complexity                     |

LRU can be effective when frequently accessed entries are reused. However, large sequential scans may displace useful cached entries, and uniform workloads may offer limited advantages over simpler eviction policies.

## Scope and Limitations

This is an educational, in-memory implementation rather than a production-ready caching service.

It does not currently include:

- Time-to-live expiration
- Size-based or memory-based eviction
- Persistent storage
- Distributed invalidation
- Network communication
- Cache replication
- Lock partitioning
- External telemetry integration

The benchmark does not measure backend latency, memory consumption or multi-threaded throughput.

## Further Exploration

- Least Frequently Used (LFU)
- TTL-based expiration
- Segmented LRU
- Adaptive Replacement Cache
- TinyLFU admission policies
- Distributed caching
