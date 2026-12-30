namespace InMemoryCacheAndSearchService.DataStructures;

/// <summary>An undirected graph of related categories backed by adjacency hash sets.</summary>
public sealed class CategoryGraph
{
    private readonly Dictionary<string, HashSet<string>> _adjacency =
        new(StringComparer.OrdinalIgnoreCase);
    private int _edgeCount;

    public int VertexCount => _adjacency.Count;
    public int EdgeCount => _edgeCount;

    /// <summary>Adds a vertex if absent. Category names are trimmed and case-insensitive.</summary>
    public void AddVertex(string category)
    {
        var name = Normalize(category, nameof(category));
        _adjacency.TryAdd(name, new HashSet<string>(StringComparer.OrdinalIgnoreCase));
    }

    /// <summary>
    /// Adds an undirected edge, creating either missing endpoint automatically.
    /// A repeated edge has no effect on the edge count. Self-loops are rejected because
    /// category relationships should connect distinct vertices; traversal methods visit
    /// only the start vertex's component and use visited sets to terminate safely on cycles.
    /// </summary>
    public void AddEdge(string a, string b)
    {
        var first = Normalize(a, nameof(a));
        var second = Normalize(b, nameof(b));
        if (string.Equals(first, second, StringComparison.OrdinalIgnoreCase))
        {
            throw new ArgumentException("A category cannot have an edge to itself.", nameof(b));
        }

        AddVertex(first);
        AddVertex(second);

        // Count an undirected connection once, when its first adjacency is inserted.
        if (_adjacency[first].Add(second))
        {
            _adjacency[second].Add(first);
            _edgeCount++;
        }
    }

    /// <summary>Returns a read-only snapshot; an unknown category has no neighbors.</summary>
    public IReadOnlyCollection<string> GetNeighbors(string category)
    {
        var name = Normalize(category, nameof(category));
        return _adjacency.TryGetValue(name, out var neighbors)
            ? Array.AsReadOnly(neighbors.ToArray())
            : Array.Empty<string>();
    }

    public bool ContainsVertex(string vertex)
    {
        var name = Normalize(vertex, nameof(vertex));
        return _adjacency.ContainsKey(name);
    }

    internal IEnumerable<string> EnumerateNeighbors(string vertex)
    {
        var name = Normalize(vertex, nameof(vertex));
        return _adjacency.TryGetValue(name, out var neighbors)
            ? neighbors
            : Array.Empty<string>();
    }

    private static string Normalize(string value, string parameterName)
    {
        ArgumentNullException.ThrowIfNull(value, parameterName);
        var normalized = value.Trim();
        return normalized.Length > 0
            ? normalized
            : throw new ArgumentException("Category name cannot be empty or whitespace.", parameterName);
    }
}