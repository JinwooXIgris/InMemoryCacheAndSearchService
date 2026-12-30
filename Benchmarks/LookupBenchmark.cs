using System.Diagnostics;
using InMemoryCacheAndSearchService.DataStructures;
using InMemoryCacheAndSearchService.Models;
using InMemoryCacheAndSearchService.Services;

namespace InMemoryCacheAndSearchService.Benchmarks;

/// <summary>
/// Reproducible StopWatch comparisons for linear, hashed, sorted, cached, and traversal lookups.
/// Timed loops avoid console output and accumulate checksums so the JIT cannot discard work.
/// </summary>
public static class LookupBenchmark
{
    public static void RunAll(int n = 50_000, int queryCount = 5_000)
    {
        if (n <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(n), "Product count must be positive.");
        }

        if (queryCount <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(queryCount), "Query count must be positive.");
        }

        Console.WriteLine($"Lookup Benchmark: n={n:N0}, queries={queryCount:N0}");
        Console.WriteLine("All timings are one process run; JIT warmup and GC collection are used before measurements.");

        // JIT warmup outside the measured sections.
        WarmUp();

        var table = new List<BenchmarkRow>();

        var products = new List<Product>(n);
        var dictionary = new Dictionary<int, Product>(n);
        var sortedDictionary = new SortedDictionary<int, Product>();

        CollectGarbage();
        var stopwatch = Stopwatch.StartNew();
        for (var id = 1; id <= n; id++)
        {
            var product = new Product(id, $"Product {id}", "Benchmark", 1m, 1);
            products.Add(product);
        }
        stopwatch.Stop();
        table.Add(BenchmarkRow.Build("List<Product>", "O(n)", stopwatch.Elapsed, n));

        CollectGarbage();
        stopwatch = Stopwatch.StartNew();
        foreach (var product in products)
        {
            dictionary.Add(product.Id, product);
        }
        stopwatch.Stop();
        table.Add(BenchmarkRow.Build("Dictionary<int,Product>", "O(n) avg", stopwatch.Elapsed, n));

        CollectGarbage();
        stopwatch = Stopwatch.StartNew();
        foreach (var product in products)
        {
            sortedDictionary.Add(product.Id, product);
        }
        stopwatch.Stop();
        table.Add(BenchmarkRow.Build("SortedDictionary<int,Product>", "O(n log n)", stopwatch.Elapsed, n));

        var queryIds = BuildQueryIds(n, queryCount);

        CollectGarbage();
        var listLookup = Stopwatch.StartNew();
        long listChecksum = 0;
        foreach (var id in queryIds)
        {
            for (var index = 0; index < products.Count; index++)
            {
                if (products[index].Id == id)
                {
                    listChecksum += products[index].Id;
                    break;
                }
            }
        }
        listLookup.Stop();
        table.Add(BenchmarkRow.Lookup("List linear lookup", "O(q*n)", listLookup.Elapsed,
            queryCount, listChecksum));

        CollectGarbage();
        var dictionaryLookup = Stopwatch.StartNew();
        long dictionaryChecksum = 0;
        foreach (var id in queryIds)
        {
            if (dictionary.TryGetValue(id, out var product))
            {
                dictionaryChecksum += product.Id;
            }
        }
        dictionaryLookup.Stop();
        table.Add(BenchmarkRow.Lookup("Dictionary lookup", "O(q) avg", dictionaryLookup.Elapsed,
            queryCount, dictionaryChecksum));

        CollectGarbage();
        var sortedLookup = Stopwatch.StartNew();
        long sortedChecksum = 0;
        foreach (var id in queryIds)
        {
            if (sortedDictionary.TryGetValue(id, out var product))
            {
                sortedChecksum += product.Id;
            }
        }
        sortedLookup.Stop();
        table.Add(BenchmarkRow.Lookup("SortedDictionary lookup", "O(q log n)", sortedLookup.Elapsed,
            queryCount, sortedChecksum));

        BenchmarkMembership(n, queryCount, table);
        var cacheStats = BenchmarkCacheAndIndex(n, queryCount, table);
        BenchmarkTraversal(n, table);

        PrintSummaryTable(table);
        Console.WriteLine($"LRU stats: Hits={cacheStats.Hits}, Misses={cacheStats.Misses}, " +
            $"Evictions={cacheStats.Evictions}, HitRate={cacheStats.HitRate:P2}");
        Console.WriteLine("Note: GC.Collect is between setups/timed loops, not inside timed loops. Results vary by hardware.");
    }

    private static void BenchmarkMembership(int n, int queryCount, List<BenchmarkRow> table)
    {
        var values = new List<string>(n);
        var set = new HashSet<string>(StringComparer.Ordinal);
        for (var index = 0; index < n; index++)
        {
            var value = $"membership-{index}";
            values.Add(value);
            set.Add(value);
        }

        var targets = new string[queryCount];
        for (var index = 0; index < queryCount; index++)
        {
            targets[index] = index % 2 == 0
                ? $"membership-{(index * 7919) % n}"
                : $"missing-{index}";
        }

        CollectGarbage();
        var listStopwatch = Stopwatch.StartNew();
        var listChecksum = 0;
        foreach (var target in targets)
        {
            if (values.Contains(target))
            {
                listChecksum++;
            }
        }
        listStopwatch.Stop();
        table.Add(BenchmarkRow.Lookup("List membership", "O(q*n)", listStopwatch.Elapsed,
            queryCount, listChecksum));

        CollectGarbage();
        var setStopwatch = Stopwatch.StartNew();
        var setChecksum = 0;
        foreach (var target in targets)
        {
            if (set.Contains(target))
            {
                setChecksum++;
            }
        }
        setStopwatch.Stop();
        table.Add(BenchmarkRow.Lookup("HashSet membership", "O(q) avg", setStopwatch.Elapsed,
            queryCount, setChecksum));
    }

    private static (long Hits, long Misses, long Evictions, double HitRate) BenchmarkCacheAndIndex(
        int n,
        int queryCount,
        List<BenchmarkRow> table)
    {
        var inventory = new Inventory();
        var products = new List<Product>(n);
        for (var id = 1; id <= n; id++)
        {
            var product = inventory.AddProduct($"Product {id}", "Benchmark", 1m, 1);
            products.Add(product);
        }

        var index = new InventorySearchIndex(inventory);
        var cache = new LruCache<int, Product>(Math.Max(128, n / 20));
        var hotRange = Math.Min(1_000, n);

        for (var id = 1; id <= hotRange; id++)
        {
            cache.Put(id, products[id - 1]);
        }

        var cacheQueries = BuildSkewedIds(n, queryCount, hotRange);

        CollectGarbage();
        var cacheStopwatch = Stopwatch.StartNew();
        long cacheChecksum = 0;
        foreach (var id in cacheQueries)
        {
            if (cache.TryGet(id, out var cached) && cached is not null)
            {
                cacheChecksum += cached.Id;
            }
            else if (index.GetById(id) is { } direct)
            {
                cache.Put(id, direct);
                cacheChecksum += direct.Id;
            }
        }
        cacheStopwatch.Stop();
        table.Add(BenchmarkRow.Lookup("LRU + dictionary index", "O(q) avg", cacheStopwatch.Elapsed,
            queryCount, cacheChecksum));

        CollectGarbage();
        var indexStopwatch = Stopwatch.StartNew();
        long indexChecksum = 0;
        foreach (var id in cacheQueries)
        {
            if (index.GetById(id) is { } product)
            {
                indexChecksum += product.Id;
            }
        }
        indexStopwatch.Stop();
        table.Add(BenchmarkRow.Lookup("Direct index lookup", "O(q) avg", indexStopwatch.Elapsed,
            queryCount, indexChecksum));

        CollectGarbage();
        var linearStopwatch = Stopwatch.StartNew();
        long linearChecksum = 0;
        foreach (var id in cacheQueries)
        {
            if (inventory.GetByIdLinear(id) is { } product)
            {
                linearChecksum += product.Id;
            }
        }
        linearStopwatch.Stop();
        table.Add(BenchmarkRow.Lookup("Linear inventory lookup", "O(q*n)", linearStopwatch.Elapsed,
            queryCount, linearChecksum));

        return (cache.Hits, cache.Misses, cache.Evictions, cache.HitRate);
    }

    private static void BenchmarkTraversal(int n, List<BenchmarkRow> table)
    {
        var nodeCount = Math.Min(n, 20_000);

        var deepRoot = new CategoryNode("Deep-0");
        var deepCurrent = deepRoot;
        for (var index = 1; index < nodeCount; index++)
        {
            var child = new CategoryNode($"Deep-{index}");
            deepCurrent.AddChild(child);
            deepCurrent = child;
        }

        CollectGarbage();
        var deepDfs = Stopwatch.StartNew();
        var deepDfsResult = CategoryTreeTraversal.DfsIterative(deepRoot);
        deepDfs.Stop();
        table.Add(BenchmarkRow.Traversal("Deep iterative DFS", "O(V), O(h)", deepDfs.Elapsed,
            nodeCount, deepDfsResult.Count));

        CollectGarbage();
        var deepBfs = Stopwatch.StartNew();
        var deepBfsResult = CategoryTreeTraversal.BfsTree(deepRoot);
        deepBfs.Stop();
        table.Add(BenchmarkRow.Traversal("Deep BFS", "O(V), O(w)", deepBfs.Elapsed,
            nodeCount, deepBfsResult.Count));

        var wideRoot = new CategoryNode("Wide-Root");
        for (var index = 0; index < nodeCount - 1; index++)
        {
            wideRoot.AddChild(new CategoryNode($"Wide-{index}"));
        }

        CollectGarbage();
        var wideDfs = Stopwatch.StartNew();
        var wideDfsResult = CategoryTreeTraversal.DfsIterative(wideRoot);
        wideDfs.Stop();
        table.Add(BenchmarkRow.Traversal("Wide iterative DFS", "O(V), O(h)", wideDfs.Elapsed,
            nodeCount, wideDfsResult.Count));

        CollectGarbage();
        var wideBfs = Stopwatch.StartNew();
        var wideBfsResult = CategoryTreeTraversal.BfsTree(wideRoot);
        wideBfs.Stop();
        table.Add(BenchmarkRow.Traversal("Wide BFS", "O(V), O(w)", wideBfs.Elapsed,
            nodeCount, wideBfsResult.Count));
    }

    private static int[] BuildQueryIds(int n, int queryCount)
    {
        var queries = new int[queryCount];
        for (var index = 0; index < queryCount; index++)
        {
            queries[index] = index % 2 == 0
                ? (index * 7919 % n) + 1
                : n + 1 + index;
        }

        return queries;
    }

    private static int[] BuildSkewedIds(int n, int queryCount, int hotRange)
    {
        var queries = new int[queryCount];
        for (var index = 0; index < queryCount; index++)
        {
            queries[index] = index % 5 == 0
                ? hotRange + 1 + ((index * 3571) % Math.Max(1, n - hotRange))
                : ((index * 17) % hotRange) + 1;
        }

        return queries;
    }

    private static void WarmUp()
    {
        var warmValues = new Dictionary<int, int> { [1] = 1 };
        warmValues.TryGetValue(1, out var warmChecksum);
        var warmList = new List<int> { 1 };
        warmList.Contains(1);
        GC.KeepAlive(warmChecksum);
    }

    private static void CollectGarbage()
    {
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
    }

    private static void PrintSummaryTable(List<BenchmarkRow> rows)
    {
        Console.WriteLine();
        Console.WriteLine("====================== Stopwatch Benchmark Summary ======================");
        var sections = new[]
        {
            (Title: "Build & Lookup", Rows: rows.Where(row => row.Section == "Build & Lookup")),
            (Title: "Membership", Rows: rows.Where(row => row.Section == "Membership")),
            (Title: "Cache & Inventory", Rows: rows.Where(row => row.Section == "Cache & Inventory")),
            (Title: "DFS/BFS", Rows: rows.Where(row => row.Section == "DFS/BFS"))
        };

        foreach (var section in sections)
        {
            Console.WriteLine();
            Console.WriteLine($"--- {section.Title} ---");
            Console.WriteLine($"{"Operation",-22} {"Structure",-30} {"Time (ms)",11} {"ns/op",11} {"Expected",15} {"Checksum",12}");
            Console.WriteLine(new string('-', 106));
            foreach (var row in section.Rows)
            {
                Console.WriteLine($"{row.Operation,-22} {row.Structure,-30} {row.ElapsedMs,11:F3} " +
                    $"{row.NanosecondsPerOperation,11:F1} {row.Complexity,15} {row.Checksum,12}");
            }
        }
    }

    private readonly record struct BenchmarkRow(
        string Name,
        string Complexity,
        double ElapsedMs,
        double NanosecondsPerOperation,
        long Checksum)
    {
        public string Section => Presentation.Section;
        public string Operation => Presentation.Operation;
        public string Structure => Presentation.Structure;

        private (string Section, string Operation, string Structure) Presentation => Name switch
        {
            "List<Product>" => ("Build & Lookup", "Build", "List<Product>"),
            "Dictionary<int,Product>" => ("Build & Lookup", "Build", "Dictionary<int,Product>"),
            "SortedDictionary<int,Product>" => ("Build & Lookup", "Build", "SortedDictionary<int,Product>"),
            "List linear lookup" => ("Build & Lookup", "Lookup", "List<Product>"),
            "Dictionary lookup" => ("Build & Lookup", "Lookup", "Dictionary<int,Product>"),
            "SortedDictionary lookup" => ("Build & Lookup", "Lookup", "SortedDictionary<int,Product>"),
            "List membership" => ("Membership", "Contains", "List<string>"),
            "HashSet membership" => ("Membership", "Contains", "HashSet<string>"),
            "LRU + dictionary index" => ("Cache & Inventory", "Skewed lookup", "LRU + Dictionary"),
            "Direct index lookup" => ("Cache & Inventory", "Direct lookup", "Dictionary index"),
            "Linear inventory lookup" => ("Cache & Inventory", "Linear lookup", "List<Product>"),
            "Deep iterative DFS" => ("DFS/BFS", "Deep tree DFS", "Stack<CategoryNode>"),
            "Deep BFS" => ("DFS/BFS", "Deep tree BFS", "Queue<CategoryNode>"),
            "Wide iterative DFS" => ("DFS/BFS", "Wide tree DFS", "Stack<CategoryNode>"),
            "Wide BFS" => ("DFS/BFS", "Wide tree BFS", "Queue<CategoryNode>"),
            _ => ("Other", Name, "—")
        };

        public static BenchmarkRow Build(string name, string complexity, TimeSpan elapsed, int operations) =>
            Lookup(name, complexity, elapsed, operations, operations);

        public static BenchmarkRow Lookup(
            string name,
            string complexity,
            TimeSpan elapsed,
            int operations,
            long checksum) =>
            new(name, complexity, elapsed.TotalMilliseconds,
                elapsed.TotalMilliseconds * 1_000_000d / operations, checksum);

        public static BenchmarkRow Traversal(
            string name,
            string complexity,
            TimeSpan elapsed,
            int operations,
            long checksum) => Lookup(name, complexity, elapsed, operations, checksum);
    }
}
