using InMemoryCacheAndSearchService.Models;

namespace InMemoryCacheAndSearchService.DataStructures;

/// <summary>
/// Least-recently-used cache with average O(1) lookup, update, and eviction.
/// The dictionary locates nodes; the linked list stores MRU-to-LRU order.
/// </summary>
public sealed class LruCache<TKey, TValue> where TKey : notnull
{
    private readonly int _capacity;
    private readonly Dictionary<TKey, LinkedListNode<CacheEntry>> _map;
    private readonly LinkedList<CacheEntry> _lruList = new();
    private readonly CacheStats _stats = new();

    public int Capacity => _capacity;
    public int Count => _map.Count;
    public long Hits => _stats.Hits;
    public long Misses => _stats.Misses;
    public long Evictions => _stats.Evictions;
    public double HitRate => _stats.HitRate;

    public LruCache(int capacity, IEqualityComparer<TKey>? comparer = null)
    {
        if (capacity <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(capacity), "Capacity must be positive.");
        }

        _capacity = capacity;
        _map = new Dictionary<TKey, LinkedListNode<CacheEntry>>(comparer);
    }

    /// <summary>Gets a value and promotes its entry to MRU; a miss leaves order unchanged.</summary>
    public bool TryGet(TKey key, out TValue? value)
    {
        ArgumentNullException.ThrowIfNull(key);

        if (!_map.TryGetValue(key, out var node))
        {
            _stats.RecordMiss();
            value = default;
            return false;
        }

        _stats.RecordHit();
        _lruList.Remove(node);
        _lruList.AddFirst(node);
        value = node.Value.Value;
        return true;
    }

    /// <summary>Adds or updates a value and makes its entry the most recently used.</summary>
    public void Put(TKey key, TValue value)
    {
        ArgumentNullException.ThrowIfNull(key);

        if (_map.TryGetValue(key, out var existingNode))
        {
            existingNode.Value.Value = value;
            _lruList.Remove(existingNode);
            _lruList.AddFirst(existingNode);
            _stats.SetCount(_map.Count); // Existing-key updates never change capacity/count.
            VerifyInvariants();
            return;
        }

        if (_map.Count == _capacity)
        {
            var leastRecentlyUsed = _lruList.Last
                ?? throw new InvalidOperationException("Cache map/list invariant was violated.");
            _map.Remove(leastRecentlyUsed.Value.Key);
            _lruList.RemoveLast();
            _stats.RecordEviction();
            _stats.SetCount(_map.Count);
            VerifyInvariants();
        }

        var node = new LinkedListNode<CacheEntry>(new CacheEntry(key, value));
        _lruList.AddFirst(node);
        _map.Add(key, node);
        _stats.SetCount(_map.Count);
        VerifyInvariants();
    }

    /// <summary>Removes a cached entry without counting it as an eviction.</summary>
    public bool Remove(TKey key)
    {
        ArgumentNullException.ThrowIfNull(key);

        if (!_map.Remove(key, out var node))
        {
            return false;
        }

        _lruList.Remove(node);
        _stats.SetCount(_map.Count);
        VerifyInvariants();
        return true;
    }

    /// <summary>Removes all entries while retaining cumulative hit/miss/eviction metrics.</summary>
    public void Clear()
    {
        _map.Clear();
        _lruList.Clear();
        _stats.SetCount(0);
        VerifyInvariants();
    }

    /// <summary>Resets operational counters independently of cache contents.</summary>
    public void ResetStats()
    {
        _stats.Reset();
        _stats.SetCount(_map.Count);
    }

    private void VerifyInvariants()
    {
        if (_map.Count != _lruList.Count)
        {
            throw new InvalidOperationException("LRU cache map/list counts differ.");
        }

        var listKeys = new HashSet<TKey>(_map.Comparer);
        foreach (var entry in _lruList)
        {
            if (!listKeys.Add(entry.Key) ||
                !_map.TryGetValue(entry.Key, out var mappedNode) ||
                !_map.Comparer.Equals(mappedNode.Value.Key, entry.Key))
            {
                throw new InvalidOperationException("LRU cache contains an unindexed, duplicate, or mismatched node.");
            }
        }

        foreach (var key in _map.Keys)
        {
            if (!listKeys.Contains(key))
            {
                throw new InvalidOperationException("LRU cache contains a dictionary entry missing from the linked list.");
            }
        }
    }

    private sealed class CacheEntry(TKey key, TValue value)
    {
        public TKey Key { get; } = key;
        public TValue Value { get; set; } = value;
    }
}
