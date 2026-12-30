using System.Globalization;
using InMemoryCacheAndSearchService.Benchmarks;
using InMemoryCacheAndSearchService.DataStructures;
using InMemoryCacheAndSearchService.Models;
using InMemoryCacheAndSearchService.Services;

namespace InMemoryCacheAndSearchService;

public static class Program
{
    public static void Main(string[] args)
    {
        Console.WriteLine("--- Complexity Advisor ---");
        Console.WriteLine(DataStructureAdvisor.Recommend("many lookups by Id"));
        DataStructureAdvisor.PrintComplexityCheatsheet();

        Console.WriteLine();
        Console.WriteLine("--- Startup Edge-Case Checks ---");
        try
        {
            _ = new LruCache<int, string>(0);
            throw new InvalidOperationException("Zero capacity should have thrown.");
        }
        catch (ArgumentOutOfRangeException)
        {
            Console.WriteLine("LRU zero-capacity guard passed.");
        }

        var inventory = new Inventory();
        var sole = inventory.AddProduct("Metal Hammer", "Hand Tools", 10m, 3, ["metal"]);
        var index = new InventorySearchIndex(inventory);
        index.RemoveProduct(sole);
        if (index.HasTag("metal") || index.HasCategory("Hand Tools") || index.GetByName("Metal Hammer") is not null)
        {
            throw new InvalidOperationException("Last tag/category/name cleanup failed.");
        }

        var updated = inventory.AddProduct("Old Name", "Old Category", 5m, 2, ["old"]);
        index = new InventorySearchIndex(inventory);
        updated.Name = "New Name";
        updated.Category = "New Category";
        updated.Tags.Clear();
        updated.Tags.Add("new");
        index.RemoveProduct(updated);
        index.IndexProduct(updated);
        if (index.GetByName("Old Name") is not null ||
            index.GetByName("New Name") != updated ||
            index.HasTag("old") || !index.HasTag("new"))
        {
            throw new InvalidOperationException("Index reindex after mutation failed.");
        }

        var graph = new CategoryGraph();
        graph.AddEdge("A", "B");
        graph.AddEdge("B", "C");
        graph.AddEdge("C", "A");
        var graphBfs = CategoryTreeTraversal.BfsGraph(graph, "A");
        var graphDfs = CategoryTreeTraversal.DfsGraph(graph, "A");
        if (graphBfs.Count != 3 || graphDfs.Count != 3)
        {
            throw new InvalidOperationException("Cycle traversal failed.");
        }

        var limiter = new SlidingWindowRateLimiter(1, TimeSpan.FromSeconds(10));
        var now = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        if (!limiter.AllowRequest("user", now) || limiter.AllowRequest("user", now) ||
            !limiter.AllowRequest("other", now) || limiter.AllowRequest("other", now) ||
            !limiter.AllowRequest("user", now.AddSeconds(10)))
        {
            throw new InvalidOperationException("Sliding-window limiter edge test failed.");
        }

        Console.WriteLine("Edge-case smoke test passed.");

        var inventory2 = BuildSampleInventory();
        var service = new InventorySearchService(inventory2, cacheCapacity: 5, maxQueriesPerMinute: 20);
        var tree = BuildCategoryTree();
        var graph2 = BuildCategoryGraph();
        var menuHistory = new SearchQueryHistory(maxDepth: 20);

        Console.WriteLine("In-Memory Cache and Search Service");
        Console.WriteLine("=================================");
        PrintMenu();

        while (true)
        {
            string? choice = null;
            try
            {
                choice = ReadMenuChoice();
                switch (choice)
                {
                    case "1":
                        ListProducts(inventory2);
                        break;
                    case "2":
                        GetProductById(service);
                        break;
                    case "3":
                        SearchByTag(service, menuHistory);
                        break;
                    case "4":
                        SearchByNameTokens(service, menuHistory);
                        break;
                    case "5":
                        AddProduct(service);
                        break;
                    case "6":
                        UpdateProduct(service);
                        break;
                    case "7":
                        RemoveProduct(service);
                        break;
                    case "8":
                        ShowCategoryTree(tree);
                        break;
                    case "9":
                        ShowGraphTraversal(graph2);
                        break;
                    case "10":
                        ShowSearchHistory(menuHistory);
                        break;
                    case "11":
                        PrintSectionHeader("Cache & Index Stats");
                        Console.WriteLine("Rate limiter: 20 requests per minute on the service's shared 'default' bucket.");
                        service.PrintStats();
                        break;
                    case "12":
                        LookupBenchmark.RunAll(n: 20_000, queryCount: 5_000);
                        break;
                    case "0":
                        Console.WriteLine("Goodbye.");
                        return;
                    default:
                        Console.WriteLine("Unknown option. Enter a number from 0 to 12.");
                        break;
                }
            }
            catch (ArgumentException ex)
            {
                Console.WriteLine($"Invalid input: {ex.Message}");
            }
            catch (FormatException ex)
            {
                Console.WriteLine($"Invalid format: {ex.Message}");
            }
            catch (InvalidOperationException ex)
            {
                Console.WriteLine($"Operation rejected: {ex.Message}");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Unexpected error: {ex.Message}");
            }
            finally
            {
                // Keep the benchmark block uninterrupted by the normal per-action footer.
                if (choice != "12")
                {
                    Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] Operation completed.");
                }
            }
        }
    }

    private static void PrintMenu()
    {
        Console.WriteLine();
        Console.WriteLine("1. List products");
        Console.WriteLine("2. Get product by ID");
        Console.WriteLine("3. Search by tag");
        Console.WriteLine("4. Search by name tokens");
        Console.WriteLine("5. Add product");
        Console.WriteLine("6. Update product price/quantity");
        Console.WriteLine("7. Remove product");
        Console.WriteLine("8. Show category tree");
        Console.WriteLine("9. Graph BFS and shortest path");
        Console.WriteLine("10. Show recent search history");
        Console.WriteLine("11. Show cache/index/rate-limiter stats");
        Console.WriteLine("12. Run benchmarks");
        Console.WriteLine("0. Exit");
    }

    private static Inventory BuildSampleInventory()
    {
        var inventory = new Inventory();
        inventory.AddProduct("Cordless Drill", "Power Tools", 89.99m, 12, ["tool", "battery", "drill"]);
        inventory.AddProduct("Claw Hammer", "Hand Tools", 18.50m, 20, ["tool", "metal", "hammer"]);
        inventory.AddProduct("Circular Saw", "Power Tools", 149.99m, 6, ["tool", "saw", "cutting"]);
        inventory.AddProduct("Socket Wrench Set", "Hand Tools", 54.00m, 9, ["tool", "metal", "mechanic"]);
        inventory.AddProduct("Garden Rake", "Garden", 24.75m, 15, ["garden", "outdoor", "rake"]);
        inventory.AddProduct("Leaf Blower", "Garden", 79.00m, 4, ["garden", "battery", "outdoor"]);
        inventory.AddProduct("Safety Gloves", "Safety", 12.25m, 30, ["safety", "ppe"]);
        inventory.AddProduct("Safety Goggles", "Safety", 9.99m, 25, ["safety", "ppe", "eye"]);
        inventory.AddProduct("Paint Roller", "Painting", 16.40m, 18, ["painting", "roller"]);
        inventory.AddProduct("Exterior Paint", "Painting", 38.50m, 11, ["painting", "outdoor", "paint"]);
        inventory.AddProduct("Tape Measure", "Hand Tools", 14.20m, 22, ["tool", "metal", "measure"]);
        inventory.AddProduct("Pressure Washer", "Outdoor Equipment", 199.00m, 3, ["outdoor", "cleaning", "electric"]);
        return inventory;
    }

    private static CategoryNode BuildCategoryTree()
    {
        var store = new CategoryNode("Store");
        var hardware = new CategoryNode("Hardware");
        var powerTools = new CategoryNode("Power Tools");
        var handTools = new CategoryNode("Hand Tools");
        var garden = new CategoryNode("Garden");

        store.AddChild(hardware);
        store.AddChild(garden);
        hardware.AddChild(powerTools);
        hardware.AddChild(handTools);
        powerTools.AddChild(new CategoryNode("Drills"));
        powerTools.AddChild(new CategoryNode("Saws"));
        handTools.AddChild(new CategoryNode("Hammers"));
        handTools.AddChild(new CategoryNode("Wrenches"));
        garden.AddChild(new CategoryNode("Lawn Care"));
        garden.AddChild(new CategoryNode("Outdoor Equipment"));
        return store;
    }

    private static CategoryGraph BuildCategoryGraph()
    {
        var graph = new CategoryGraph();
        graph.AddEdge("Hardware", "Power Tools");
        graph.AddEdge("Power Tools", "Hand Tools");
        graph.AddEdge("Hand Tools", "Hardware");
        graph.AddEdge("Hand Tools", "Garden");
        graph.AddEdge("Garden", "Outdoor Equipment");
        graph.AddEdge("Outdoor Equipment", "Safety");
        return graph;
    }

    private static void ListProducts(Inventory inventory)
    {
        PrintSectionHeader("Inventory Products");
        Console.WriteLine($"Inventory count: {inventory.Count}");
        foreach (var product in inventory.Products)
        {
            Console.WriteLine(product);
        }
    }

    private static void GetProductById(InventorySearchService service)
    {
        PrintSectionHeader("Product Lookup");
        var id = ReadInt("Product ID");
        var hitsBefore = service.ProductCacheHits;
        var missesBefore = service.ProductCacheMisses;
        var product = service.GetProductById(id);
        var wasHit = service.ProductCacheHits > hitsBefore;
        var wasMiss = service.ProductCacheMisses > missesBefore;
        Console.WriteLine(wasHit ? "[CACHE HIT] Product cache supplied the lookup." :
            wasMiss ? "[CACHE MISS] Loaded lookup from the search index." : "[CACHE] Lookup did not change cache counters.");
        Console.WriteLine(product is null ? "Product not found." : product.ToString());
    }

    private static void SearchByTag(InventorySearchService service, SearchQueryHistory history)
    {
        var tag = ReadRequired("Tag");
        history.Record(tag);
        var hitsBefore = service.SearchCacheHits;
        var missesBefore = service.SearchCacheMisses;
        var results = service.SearchByTag(tag);
        PrintSearchCacheTrace(service, hitsBefore, missesBefore);
        PrintSectionHeader("Tag Search Results");
        PrintProducts(results);
    }

    private static void SearchByNameTokens(InventorySearchService service, SearchQueryHistory history)
    {
        var query = ReadRequired("Name-token query");
        history.Record(query);
        var hitsBefore = service.SearchCacheHits;
        var missesBefore = service.SearchCacheMisses;
        var results = service.SearchByNameTokens(query);
        PrintSearchCacheTrace(service, hitsBefore, missesBefore);
        PrintSectionHeader("Name-Token Search Results");
        PrintProducts(results);
    }

    private static void AddProduct(InventorySearchService service)
    {
        PrintSectionHeader("Add Product");
        var name = ReadRequired("Name");
        var category = ReadRequired("Category");
        var price = ReadDecimal("Price");
        var quantity = ReadInt("Quantity");
        var tagsText = ReadOptional("Tags (comma-separated)");
        var tags = ParseTags(tagsText);

        var product = service.AddProduct(name, category, price, quantity, tags);
        Console.WriteLine($"Added: {product}");
        Console.WriteLine("Cache/index invalidated and search index refreshed.");
    }

    private static void UpdateProduct(InventorySearchService service)
    {
        PrintSectionHeader("Update Product");
        var id = ReadInt("Product ID");
        var price = ReadDecimal("New price");
        var quantity = ReadInt("New quantity");

        Console.WriteLine(service.UpdateProduct(id, price: price, quantity: quantity)
            ? "Product updated and cache/index invalidated."
            : "Product not found.");
    }

    private static void RemoveProduct(InventorySearchService service)
    {
        PrintSectionHeader("Remove Product");
        var id = ReadInt("Product ID");
        Console.WriteLine(service.RemoveProduct(id)
            ? "Product removed and cache/index invalidated."
            : "Product not found.");
    }

    private static void ShowCategoryTree(CategoryNode tree)
    {
        PrintSectionHeader("Category Tree");
        PrintTree(tree, depth: 0);
        Console.WriteLine("DFS (recursive): " + string.Join(" -> ", CategoryTreeTraversal.DfsRecursive(tree)));
        Console.WriteLine("DFS (iterative): " + string.Join(" -> ", CategoryTreeTraversal.DfsIterative(tree)));
        Console.WriteLine("BFS (level-order): " + string.Join(" -> ", CategoryTreeTraversal.BfsTree(tree)));
    }

    private static void ShowGraphTraversal(CategoryGraph graph)
    {
        PrintSectionHeader("Graph BFS & Shortest Path");
        var start = ReadRequired("Graph start category");
        var target = ReadOptional("Target category (leave blank for BFS only)");

        var bfs = CategoryTreeTraversal.BfsGraph(graph, start);
        Console.WriteLine("Graph BFS: " + string.Join(" -> ", bfs));

        var dfs = CategoryTreeTraversal.DfsGraph(graph, start);
        Console.WriteLine("Graph DFS: " + string.Join(" -> ", dfs));

        if (!string.IsNullOrWhiteSpace(target))
        {
            var path = FindShortestPath(graph, start, target);
            Console.WriteLine(path is null
                ? "No unweighted path found."
                : "Shortest path: " + string.Join(" -> ", path));
        }
    }

    private static List<string>? FindShortestPath(CategoryGraph graph, string start, string target)
    {
        if (!graph.ContainsVertex(start) || !graph.ContainsVertex(target))
        {
            return null;
        }

        var startName = start.Trim();
        var targetName = target.Trim();
        var queue = new Queue<string>();
        var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { startName };
        var parent = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
        {
            [startName] = null
        };

        queue.Enqueue(startName);
        while (queue.TryDequeue(out var current))
        {
            if (string.Equals(current, targetName, StringComparison.OrdinalIgnoreCase))
            {
                break;
            }

            foreach (var neighbor in graph.GetNeighbors(current))
            {
                if (visited.Add(neighbor))
                {
                    parent[neighbor] = current;
                    queue.Enqueue(neighbor);
                }
            }
        }

        if (!visited.Contains(targetName))
        {
            return null;
        }

        var path = new List<string>();
        for (string? step = targetName; step is not null; step = parent.GetValueOrDefault(step))
        {
            path.Add(step);
        }
        path.Reverse();
        return path;
    }

    private static void ShowSearchHistory(SearchQueryHistory history)
    {
        PrintSectionHeader("Recent Search History");
        var recent = history.GetRecent(20);
        if (recent.Count == 0)
        {
            Console.WriteLine("No recent searches.");
            return;
        }

        Console.WriteLine("Recent searches (newest first):");
        foreach (var query in recent)
        {
            Console.WriteLine("- " + query);
        }
    }

    private static void PrintProducts(IReadOnlyList<Product> products)
    {
        if (products.Count == 0)
        {
            Console.WriteLine("No matching products.");
            return;
        }

        foreach (var product in products)
        {
            Console.WriteLine(product);
        }
    }

    private static void PrintTree(CategoryNode node, int depth)
    {
        Console.WriteLine($"{new string(' ', depth * 2)}- {node.Name}");
        foreach (var child in node.Children)
        {
            PrintTree(child, depth + 1);
        }
    }

    private static void PrintSearchCacheTrace(
        InventorySearchService service,
        long hitsBefore,
        long missesBefore)
    {
        if (service.SearchCacheHits > hitsBefore)
        {
            Console.WriteLine("[CACHE HIT] Search result cache supplied the query.");
        }
        else if (service.SearchCacheMisses > missesBefore)
        {
            Console.WriteLine("[CACHE MISS] Search results loaded from the index.");
        }
    }

    private static void PrintSectionHeader(string title)
    {
        Console.WriteLine();
        Console.WriteLine($"--- {title} ---");
    }

    private static string ReadMenuChoice()
    {
        Console.Write("[1-12, 0=exit] > ");
        var choice = Console.ReadLine();
        if (string.IsNullOrWhiteSpace(choice))
        {
            throw new ArgumentException("Choose an option is required.", "Choose an option");
        }

        return choice.Trim();
    }

    private static IEnumerable<string>? ParseTags(string? tagsText)
    {
        if (string.IsNullOrWhiteSpace(tagsText))
        {
            return null;
        }

        return tagsText.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    }

    private static string ReadRequired(string prompt)
    {
        var value = ReadOptional(prompt);
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new ArgumentException($"{prompt} is required.", prompt);
        }

        return value.Trim();
    }

    private static string? ReadOptional(string prompt)
    {
        Console.Write($"{prompt}: ");
        return Console.ReadLine()?.Trim();
    }

    private static int ReadInt(string prompt)
    {
        var text = ReadRequired(prompt);
        return int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value)
            ? value
            : throw new FormatException($"{prompt} must be a whole number.");
    }

    private static decimal ReadDecimal(string prompt)
    {
        var text = ReadRequired(prompt);
        return decimal.TryParse(text, NumberStyles.Number, CultureInfo.InvariantCulture, out var value)
            ? value
            : throw new FormatException($"{prompt} must be a decimal number.");
    }
}
