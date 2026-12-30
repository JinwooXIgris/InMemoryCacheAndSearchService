namespace InMemoryCacheAndSearchService.Services;

/// <summary>
/// Maps common workload descriptions to the project data structure and expected complexity.
/// Rules are intentionally ordered from specific patterns to general fallbacks.
/// </summary>
public static class DataStructureAdvisor
{
    public static string Recommend(string workloadDescription)
    {
        ArgumentNullException.ThrowIfNull(workloadDescription);
        var description = workloadDescription.Trim().ToLowerInvariant();
        if (description.Length == 0)
        {
            throw new ArgumentException("Workload description cannot be empty or whitespace.", nameof(workloadDescription));
        }

        if (ContainsAny(description, "lru", "least recently", "recently used"))
        {
            return "Dictionary<TKey,TValue> + LinkedList<T>: O(1) average lookup/update and O(1) eviction/move-to-front.";
        }

        if (ContainsAny(description, "shortest path", "unweighted graph", "minimum edge"))
        {
            return "BFS with Queue<T> and HashSet<T> visited tracking: O(V + E) time and O(V) space.";
        }

        if (ContainsAny(description, "sliding window", "rate limit", "throttle"))
        {
            return "Dictionary<string, Queue<DateTime>>: average O(1) user lookup and amortized O(1) per request.";
        }

        if (ContainsAny(description, "sorted order", "sorted", "range query", "ordered key"))
        {
            return "SortedDictionary<TKey,TValue> or SortedSet<T>: O(log n) insert/lookup and ordered iteration.";
        }

        if (ContainsAny(description, "head", "tail", "known node", "linked list"))
        {
            return "LinkedList<T>: O(1) insertion/removal at known nodes, but O(n) search by value.";
        }

        if (ContainsAny(description, "duplicates", "duplicate", "unique", "membership"))
        {
            return "HashSet<T>: O(1) average membership/add/remove and O(n) space; use a Dictionary for key-to-value lookups.";
        }

        if (ContainsAny(description, "lookup by id", "lookup by key", "key lookup", "many lookups", "get by"))
        {
            return "Dictionary<TKey,TValue>: O(1) average lookup/insertion; use HashSet<T> when no associated value is needed.";
        }

        if (ContainsAny(description, "linear", "few lookups", "small collection"))
        {
            return "List<T>: simplest O(n) lookup and O(1) append, suitable for small or insertion-ordered collections.";
        }

        return "Dictionary<TKey,TValue> for key/value lookup, HashSet<T> for membership, or SortedDictionary<TKey,TValue> for ordered access; choose by average access pattern and ordering needs.";
    }

    public static void PrintComplexityCheatsheet()
    {
        Console.WriteLine("Operation                         Structure                         Expected Complexity");
        Console.WriteLine("-------------------------------------------------------------------------------------");
        Console.WriteLine("Lookup by ID/key                 Dictionary                         O(1) average");
        Console.WriteLine("Membership-only lookup           HashSet                            O(1) average");
        Console.WriteLine("Ordered key lookup               SortedDictionary                   O(log n)");
        Console.WriteLine("Linear baseline lookup           List                               O(n)");
        Console.WriteLine("LRU get/put/evict                Dictionary + LinkedList             O(1) average");
        Console.WriteLine("Sliding-window request           Dictionary + Queue                 O(1) amortized");
        Console.WriteLine("Find duplicate/unique            HashSet                            O(n) build");
        Console.WriteLine("Shortest unweighted path         BFS: Queue + HashSet visited       O(V + E)");
        Console.WriteLine("Tree DFS/BFS                     Stack/Queue                         O(V), auxiliary O(h)/O(w)");
    }

    private static bool ContainsAny(string description, params string[] terms) =>
        terms.Any(term => description.Contains(term, StringComparison.Ordinal));
}
