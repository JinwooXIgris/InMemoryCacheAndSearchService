namespace InMemoryCacheAndSearchService.Services;

/// <summary>Bounded LIFO history for recent searches.</summary>
public sealed class SearchQueryHistory
{
    private readonly Stack<string> _history = new();
    private readonly int _maxDepth;

    public int Count => _history.Count;

    public SearchQueryHistory(int maxDepth = 20)
    {
        if (maxDepth <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(maxDepth), "History depth must be positive.");
        }

        _maxDepth = maxDepth;
    }

    /// <summary>
    /// Pushes a trimmed query and rebuilds the Stack when over depth. Stack trimming is O(d)
    /// because Stack has no bottom removal API; normal Record operations are O(1).
    /// </summary>
    public void Record(string query)
    {
        ArgumentNullException.ThrowIfNull(query);
        var normalized = query.Trim();
        if (normalized.Length == 0)
        {
            throw new ArgumentException("Search query cannot be empty or whitespace.", nameof(query));
        }

        _history.Push(normalized);
        if (_history.Count > _maxDepth)
        {
            // Top-to-bottom array order is newest-to-oldest; reverse it before rebuilding
            // so the newest item remains the final/top item.
            var newest = _history.ToArray().Take(_maxDepth).Reverse().ToArray();
            _history.Clear();
            foreach (var item in newest)
            {
                _history.Push(item);
            }
        }
    }

    public string? PopLast() => _history.TryPop(out var query) ? query : null;
    public string? PeekLast() => _history.TryPeek(out var query) ? query : null;

    public IReadOnlyCollection<string> GetRecent(int count)
    {
        if (count <= 0)
        {
            return Array.Empty<string>();
        }

        return _history.Take(count).ToArray();
    }
}
