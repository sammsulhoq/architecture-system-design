# Cache Eviction Strategies Benchmark

A reproducible comparison of FIFO, LRU and LFU cache eviction strategies using C# and .NET 10.

## Objective

Evaluate how different eviction strategies behave under varying application access patterns, rather than assuming a universally optimal caching algorithm.

## Compared Implementations

| Strategy | Implementation                                                |
| -------- | ------------------------------------------------------------- |
| FIFO     | Minimal reference implementation                              |
| LRU      | Thread-safe cache with recency tracking                       |
| LFU      | Thread-safe cache with frequency buckets and LRU tie-breaking |

This project references the existing cache implementations instead of duplicating their source code.

- [LRU implementation](../../../caching/lru-cache)
- [LFU implementation](../../../caching/lfu-cache)

## Benchmark Configuration

- 100 cache entries
- 100,000 requests per workload
- Deterministic random seed: 42
- Five measured iterations
- Warm-up executions
- Rotating strategy execution order
- Release build configuration
- Fresh cache instance per iteration

## Workloads

| Workload         | Description                                                  |
| ---------------- | ------------------------------------------------------------ |
| Working Set Fits | Repeated access to 80 distinct keys                          |
| Hot-Cold Traffic | Popular keys mixed with unique cold accesses                 |
| Uniform Random   | Random access across 1,000 distinct keys                     |
| Sequential Scan  | Sequential accesses across 1,000 repeating keys              |
| Changing Hotspot | Two disjoint working sets, each accessed for 50,000 requests |

## Measurements

- Cache hits and misses
- Hit ratio
- Eviction count
- First-half and second-half hit ratios
- Median execution duration
- Minimum and maximum duration
- Request throughput

## Execution

From the repository root:

    dotnet run \
        --project benchmarks/caching/eviction-policies/CacheEviction.Benchmarks.csproj \
        --configuration Release

## Results

See [recorded benchmark results](results.txt) for the measured results and execution environment.

## Architectural Insights

FIFO provides simple insertion-order-based eviction.

LRU prioritizes temporal locality and adapts to changes in recently accessed entries.

LFU can preserve frequently accessed entries under stable popularity patterns. Without frequency aging, however, it can struggle to adapt when a previously popular working set becomes obsolete.

The changing-hotspot workload illustrates this distinction.

## Benchmark Limitations

- Single-threaded, in-memory simulations
- No actual database or network communication
- No memory-allocation measurements
- No concurrent lock contention measurements
- Different bookkeeping overhead across implementations
- LFU uses lifetime access frequencies without aging

Throughput measurements are indicative rather than formal production performance assessments.

The primary purpose is to evaluate eviction behavior and cache effectiveness.

## Reproducibility

Workloads are generated before timing begins. Every strategy receives the same request sequence, and each measured iteration starts with an empty cache.

Random workloads are reproducible for the recorded runtime and seed.
