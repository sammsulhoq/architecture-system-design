# Consistent Hashing

A thread-safe, in-memory distributed cache simulation demonstrating deterministic key partitioning, virtual nodes, dynamic topology changes and minimal key redistribution using C# and .NET 10.

## Problem Statement

Traditional modulo-based hashing distributes keys using:

    nodeIndex = hash(key) % nodeCount

Although efficient for a fixed number of nodes, changing the node count can cause a significant proportion of keys to be reassigned.

Consistent hashing addresses this problem by mapping keys and virtual nodes to a logical hash ring, limiting redistribution when physical nodes join or leave the system.

## Architecture

```mermaid
flowchart TD
    Client["Concurrent Clients"] --> DC["DistributedCache"]
    DC --> Lock["Topology Read/Write Lock"]
    Lock --> Ring["ConsistentHashRing"]
    Ring --> A["Cache Node A"]
    Ring --> B["Cache Node B"]
    Ring --> C["Cache Node C"]
    A --> SA["ConcurrentDictionary"]
    B --> SB["ConcurrentDictionary"]
    C --> SC["ConcurrentDictionary"]
```

## Core Components

| Component                  | Responsibility                                               |
| -------------------------- | ------------------------------------------------------------ |
| CacheNode                  | Thread-safe, in-memory key-value storage                     |
| ConsistentHashRing         | Deterministic virtual-node placement and key routing         |
| DistributedCache           | Cache operations, topology synchronization and key migration |
| ModuloHashRouter           | Baseline routing algorithm for comparison                    |
| ConsistentHashingBenchmark | Distribution, remapping and lookup measurements              |

## Key Features

- Deterministic SHA-256-based 64-bit hashing
- Explicit physical node identity
- Configurable virtual nodes
- Binary-search-based ring traversal
- Duplicate node and hash collision detection
- Dynamic node addition and removal
- Controlled cache redistribution
- Concurrent cache operations
- Automated correctness and data integrity tests

## High-Level Design

Each physical node owns multiple virtual positions on a sorted hash ring.

A key is hashed and assigned to the first virtual position greater than or equal to its hash. When the key lies beyond the final position, routing wraps around to the beginning of the ring.

## Low-Level Design

```mermaid
classDiagram
    class CacheNode {
        +Name
        +Count
        +Put(key, value)
        +Get(key)
        +Delete(key)
        +Snapshot()
    }

    class ConsistentHashRing {
        +AddNode(node)
        +RemoveNode(node)
        +GetNode(key)
    }

    class DistributedCache {
        +NodeCount
        +TotalKeys
        +Put(key, value)
        +Get(key)
        +Delete(key)
        +AddNode(name)
        +RemoveNode(name)
        +GetNodeName(key)
        +GetDistribution()
    }

    DistributedCache *-- ConsistentHashRing
    DistributedCache *-- CacheNode
    ConsistentHashRing --> CacheNode : routes to
```

## Concurrency Model

Concurrent cache requests acquire a shared topology read lock.

Membership changes acquire an exclusive topology write lock, preventing requests from accessing an intermediate ring configuration while cached values are migrated.

Each cache node uses ConcurrentDictionary for thread-safe storage.

This approach prioritizes correctness and implementation clarity over uninterrupted access during topology changes.

## Algorithmic Complexity

| Operation                          | Complexity |
| ---------------------------------- | ---------- |
| Modulo-based routing               | O(1)       |
| Consistent hash ring lookup        | O(log V)   |
| Node addition — key redistribution | O(K log V) |
| Node removal — key redistribution  | O(M log V) |
| Hash ring storage                  | O(V)       |

Where:

- V = total virtual node positions
- K = total cached keys
- M = keys belonging to the removed node

Redistribution complexity excludes the cost of modifying the sorted ring itself.

## Architectural Decisions

### Deterministic hashing

SHA-256 is truncated to 64 bits and interpreted using an explicit byte order to ensure reproducible routing across application executions.

### Virtual nodes

Multiple positions per physical node improve the expected distribution of keys across the ring.

### Sorted ring with binary search

The ring uses a sorted collection to enable logarithmic routing lookups, trading more expensive topology updates for efficient key resolution.

### Topology synchronization

A reader-writer lock protects routing and migration, while each cache node provides thread-safe storage.

## Getting Started

### Prerequisites

- .NET 10 SDK

### Run the implementation

From the repository root:

    dotnet run --project caching/consistent-hashing/ConsistentHashingCache.csproj

The simulation demonstrates:

- Cache population
- Dynamic node addition and removal
- Key redistribution
- Data integrity validation
- Concurrent requests and topology changes

## Automated Testing

    dotnet test tests/caching/consistent-hashing/ConsistentHashingCache.Tests.csproj

The automated test suite covers deterministic routing, distribution, topology changes, cache operations, edge cases and concurrent data integrity.

## Performance Benchmarks

The benchmark compares modulo-based hashing with consistent hashing using 100,000 deterministic keys and 100 virtual positions per physical node.

Both routing strategies use equivalent SHA-256-based key hashing.

    dotnet run --project caching/consistent-hashing/ConsistentHashingCache.csproj \
        --configuration Release -- --benchmark

### Measurements

- Initial and final key distribution
- Distribution variation
- Remapping during node addition
- Remapping during node removal
- Median routing lookup duration
- Routing throughput

See the [recorded benchmark results](benchmarks/results.txt) for measurements from the local execution environment.

These measurements are exploratory routing benchmarks, not full distributed-system performance measurements.

## Architectural Trade-offs

| Modulo Hashing                          | Consistent Hashing                 |
| --------------------------------------- | ---------------------------------- |
| Simpler implementation                  | Additional ring management         |
| Constant-time routing                   | Logarithmic ring lookup            |
| Extensive topology-related remapping    | Limited key remapping              |
| Suitable for relatively static topology | Better suited to changing topology |

Consistent hashing primarily optimizes topology-related redistribution rather than individual lookup speed.

## Scope and Limitations

This implementation is an educational, in-process simulation rather than a production-ready distributed cache.

It does not currently implement:

- Network-based communication between nodes
- Data replication and persistence
- Unexpected node failure recovery
- TTL and cache eviction policies
- Online migration without blocking requests
- Distributed membership consensus
- Crash-atomic migration

These concerns require additional architectural mechanisms in a real distributed environment.

## Further Exploration

- Replicated cache nodes
- Weighted consistent hashing
- Rendezvous hashing
- Distributed membership protocols
- Cache eviction and expiration strategies
