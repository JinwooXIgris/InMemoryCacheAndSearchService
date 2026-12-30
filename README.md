# In-Memory Cache and Search Service

## Introduction

A console application built in C# that puts an LRU cache and fast search indexes in front of an inventory system. It combines a dictionary + linked-list LRU cache, dictionary and hash-set lookup indexes, inverted tag and name-token indexes, a category tree and graph with DFS/BFS traversals, a sliding-window rate limiter, a bounded LIFO query history, and a `Stopwatch` benchmark suite.

The goal of this project was to choose data structures based on their time and space complexity and to measure the real performance difference between list, dictionary, sorted dictionary, and hash-set lookups.

## Project Structure

```text
InMemoryCacheAndSearchService/
├── Models/
│   ├── StockStatus.cs
│   ├── Product.cs
│   ├── CategoryNode.cs
│   ├── CacheStats.cs
│   └── Inventory.cs
├── DataStructures/
│   ├── LruCache.cs
│   ├── CategoryGraph.cs
│   └── SlidingWindowRateLimiter.cs
├── Services/
│   ├── CategoryTreeTraversal.cs
│   ├── InventorySearchIndex.cs
│   ├── SearchQueryHistory.cs
│   ├── InventorySearchService.cs
│   └── DataStructureAdvisor.cs
├── Benchmarks/
│   └── LookupBenchmark.cs
├── Program.cs
├── .gitignore
└── README.md
```

## Features

- **Validated domain models** — `Product` validates fields, normalizes tags case-insensitively, and computes `StockStatus`; `CategoryNode` exposes a read-only child view and rejects duplicate siblings and cycles; `CacheStats` tracks hits, misses, evictions, and hit rate.
- **O(1) LRU cache** — `LruCache` pairs a `Dictionary` for average O(1) key lookup with a `LinkedList` ordered from most- to least-recently used, supporting promotion, eviction, removal, clearing, and metrics.
- **Category tree & graph traversals** — `CategoryGraph` uses an adjacency-list dictionary of hash sets and rejects self-edges; `CategoryTreeTraversal` provides recursive and iterative tree DFS, tree BFS, and cycle-safe graph DFS/BFS.
- **Search index** — `InventorySearchIndex` uses dictionaries for ID and name lookup, case-insensitive sets for categories and tags, inverted indexes for tags and name tokens, and a `SortedDictionary` for ordered category queries, with stale-posting cleanup on update or removal.
- **Cache-aside search service** — `InventorySearchService` checks the cache first, falls back to the index, caches search results, supports full updates with invalidation and re-indexing, and shares the `"default"` rate-limit bucket.
- **Rate limiting & query history** — `SlidingWindowRateLimiter` uses a per-user FIFO queue for sliding-window throttling; `SearchQueryHistory` uses a bounded LIFO stack.
- **Benchmark suite** — `LookupBenchmark` compares `List`, `Dictionary`, and `SortedDictionary` builds and lookups, `List` versus `HashSet` membership, LRU/direct/linear lookup, and deep/wide DFS and BFS, using JIT warmup, GC collection, checksums, and `ns/op` reporting.
- **Complexity advisor** — `DataStructureAdvisor` prints an aligned startup cheatsheet summarizing recommended structures and Big-O expectations.

## Menu Options

| Option | Action |
|---|---|
| `1` | List products |
| `2` | Get product by ID |
| `3` | Search by tag |
| `4` | Search by name tokens |
| `5` | Add product |
| `6` | Update product price/quantity |
| `7` | Remove product |
| `8` | Show category tree |
| `9` | Graph BFS and shortest path |
| `10` | Show recent search history |
| `11` | Show cache/index/rate-limiter stats |
| `12` | Run benchmarks |
| `0` | Exit |

## How to Run

**Prerequisites:** [.NET SDK](https://dotnet.microsoft.com/download) installed on your machine.

1. Clone the repository:
   ```bash
   git clone git@github.com:JinwooXIgris/InMemoryCacheAndSearchService.git
   cd InMemoryCacheAndSearchService
   ```

2. Run the program:
   ```bash
   dotnet run
   ```

3. Pick a numbered menu option and follow the prompts.

## Example Output

### 1. Startup Complexity Advisor, Edge-Case Checks, and Main Menu

Shows the aligned complexity cheatsheet, the LRU zero-capacity guard, the edge-case smoke check, and the main menu printed once.

![Startup complexity advisor and main menu](./screenshots/example-output1.png)

### 2. Seeded Inventory Listing

Shows Option `1` listing the 12 seeded products with IDs, categories, prices, quantities, and stock statuses.

![Seeded inventory listing](./screenshots/example-output2.png)

### 3. Category Tree Traversals and Graph Shortest Path

Shows Option `8` printing the indented category hierarchy with recursive DFS, iterative DFS, and level-order BFS, then Option `9` printing graph BFS/DFS and the shortest unweighted path from `Power Tools` to `Hand Tools`.

![Category tree traversals and graph shortest path](./screenshots/example-output3.png)

### 4. LRU Cache-Aside Miss to Hit, Inverted Search, and Stats

Shows Option `2` producing a cache miss then a cache hit for product ID `1`, Option `3` querying tag `metal`, Option `4` performing an AND token search for `socket wrench`, and Option `11` printing cache, index, rate-limiter, and history statistics.

![Cache-aside lookup, search index, and stats](./screenshots/example-output4.png)

### 5. Add Product, Cache Invalidation on Update, and Refreshed Lookup

Shows Option `5` adding `Hammer Drill` (ID `13`), Option `2` warming the cache, Option `6` updating price and quantity with an invalidation notice, and Option `2` reloading updated values via a cache miss.

![Add product and update invalidation](./screenshots/example-output5.png)

### 6. Remove Product, Not-Found Handling, and Cleaned Stats

Shows Option `7` removing ID `13`, Option `2` reporting `Product not found.`, and Option `11` confirming the inventory count returned to `12` with cache and index state cleaned up.

![Remove product and post-removal stats](./screenshots/example-output6.png)

### 7. Stopwatch Benchmark Summary (Part 1)

Shows Option `12` running `n=20,000` products and `5,000` queries with aligned tables for Build & Lookup, Membership, Cache & Inventory, and the start of DFS/BFS timings.

![Stopwatch benchmark summary part 1](./screenshots/example-output7.png)

### 8. Benchmark Summary (Part 2), LRU Hit Rate, and Clean Exit

Shows the continuation of the DFS/BFS benchmark table, LRU hit-rate summary, checksum confirmation, and Option `0` exiting cleanly.

![Stopwatch benchmark summary part 2 and exit](./screenshots/example-output8.png)

## Skills Demonstrated

By completing this project, I practiced and demonstrated:

- **Complexity-based structure choice** — Choosing dictionaries, hash sets, sorted dictionaries, linked lists, stacks, and queues based on average time complexity and space tradeoffs.
- **Combined data structures** — Building an O(1) average LRU cache from a `Dictionary` plus `LinkedList`, and using a `Queue` with a timestamp window for rate limiting.
- **Trees and graphs** — Representing a category hierarchy and an adjacency-list graph, implementing recursive and stack-based iterative DFS and queue-based BFS, and preventing cycles with visited sets.
- **Hash tables and sets** — Using average O(1) ID and name lookups, case-insensitive sets, inverted indexes, and `SortedDictionary` for ordered queries.
- **Cache-aside pattern and invalidation** — Serving reads from cache first, falling back to indexes, and invalidating/re-indexing on update or removal so stale data is never returned.
- **Performance measurement** — Using `Stopwatch`, JIT warmup, GC collection, checksums, and `ns/op` normalization to compare `List` (~115,000–231,000 ns/op) against `Dictionary` (~47–160 ns/op) and `HashSet` (~167 ns/op).
- **Edge-case hardening** — Validating cache capacity, keeping internal counts aligned, restoring duplicate-name fallbacks, cleaning last category/tag postings, and handling cyclic graphs safely.
- **Console presentation and separation** — Routing menu operations in `Program.cs`, formatting aligned report tables, and keeping models, data structures, services, and benchmarks in separate layers.

## Self-Reflection

**What went well:** Combining a dictionary with a linked list made the LRU behavior easy to reason about, and separating the search index from the cache-aside service kept invalidation logic clear. The benchmark checksums and JIT/GC handling made the measured differences between list and hash-based lookups convincing.

**What was harder than expected:** Keeping all derived state consistent on updates and removals—cache entries, name mappings, tag postings, and category indexes—without leaving stale references behind. Hardening edge cases like zero capacity, cyclic graphs, and last-posting cleanup also required careful checks.

**What I'd do differently next time:** Add automated tests for index and cache invariants earlier, rather than relying on manual smoke runs and terminal output capture, which occasionally returned no output.

**What I want to learn next:** Writing structured unit and performance tests in .NET, and applying caching, indexing, and rate limiting in a web API backed by a real database.

## Acknowledgments

Built as part of my C# backend learning path.