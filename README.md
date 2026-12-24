# Architecture & System Design

Practical implementations of software architecture, distributed systems and system design concepts.

This repository explores the engineering principles behind scalable, reliable and maintainable software systems through independently runnable implementations, architectural explanations, automated tests and reproducible benchmarks.

## Implementation Catalogue

### Caching

| Concept                                          | Implementation                                                                        | Status                                 |
| ------------------------------------------------ | ------------------------------------------------------------------------------------- | -------------------------------------- | ----------------------------------- | -------------------------------------------- |
| [Consistent Hashing](caching/consistent-hashing) | C# / .NET 10                                                                          | Implemented                            |
| [LRU Cache](caching/lru-cache)                   | C# / .NET 10                                                                          | Implemented                            |
| [LFU Cache](caching/lfu-cache)                   | C# / .NET 10                                                                          | Implemented                            |
| Cache-Aside                                      | On-demand caching, TTL, negative caching, cache stampede prevention and observability | [Implementation](caching/cache-aside/) | [Tests](tests/caching/cache-aside/) | [Benchmark](benchmarks/caching/cache-aside/) |

### Cache-Aside Pattern

A practical Cache-Aside implementation backed by SQLite,
demonstrating cache lifecycle management, negative caching,
absolute expiration, concurrent access, write invalidation,
cache stampede prevention and measurable database load reduction.

Includes 25 automated test cases and a reproducible benchmark
across five representative workloads.

## Probabilistic Data Structures

| Implementation | Description                                                                                                            | Source                                        | Tests                                      | Benchmark                                           |
| -------------- | ---------------------------------------------------------------------------------------------------------------------- | --------------------------------------------- | ------------------------------------------ | --------------------------------------------------- |
| Bloom Filter   | Memory-efficient probabilistic membership testing, saturation monitoring, concurrency and cache penetration prevention | [Implementation](probabilistic/bloom-filter/) | [Tests](tests/probabilistic/bloom-filter/) | [Benchmark](benchmarks/probabilistic/bloom-filter/) |

### Performance Benchmarks

| Benchmark                                                         | Focus                                                   |
| ----------------------------------------------------------------- | ------------------------------------------------------- |
| [Consistent Hashing](caching/consistent-hashing/benchmarks)       | Key distribution and topology-related remapping         |
| [Cache Eviction Strategies](benchmarks/caching/eviction-policies) | Comparative FIFO, LRU and LFU behavior across workloads |

### Upcoming Engineering Domains

- Traffic Management and Rate Limiting
- Distributed Coordination
- Messaging and Event-Driven Systems
- Resilience and Fault Tolerance
- Data Partitioning and Replication
- Distributed Transactions
- Real-Time Communication

## Implementation Standards

Each implementation aims to include:

- Problem statement and practical use cases
- High-level and low-level design
- Architectural decisions and trade-offs
- Independently runnable source code
- Automated tests and failure scenarios
- Performance benchmarks, where applicable
- Documented limitations and production considerations

## Technology Stack

The repository uses C#/.NET and Python as primary implementation languages, with supporting technologies introduced according to the architectural requirements of each concept.

## Architecture in Practice

This repository complements my Architecture in Practice series, exploring architectural challenges across software modernization, SaaS, distributed systems, cloud resilience and enterprise APIs.

## Author

**Sammsul Hoque Choudhary**

Senior Software Engineer | Software & Cloud Architecture

AWS Certified Solutions Architect – Associate

[LinkedIn](https://www.linkedin.com/in/sammsulhoq/) | [GitHub](https://github.com/sammsulhoq)
