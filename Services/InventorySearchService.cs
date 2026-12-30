using InMemoryCacheAndSearchService.DataStructures;
using InMemoryCacheAndSearchService.Models;

namespace InMemoryCacheAndSearchService.Services;

/// <summary>Cache-aside facade coordinating inventory mutations, search indexes, caches, and limits.</summary>
public sealed class InventorySearchService
{
    private const string DefaultRateLimitUser = "default";

    private readonly Inventory _inventory;
    private readonly InventorySearchIndex _index;
    private readonly LruCache<int, Product> _productCache;
    private readonly LruCache<string, IReadOnlyList<Product>> _searchCache;
    private readonly SlidingWindowRateLimiter _rateLimiter;
    private readonly SearchQueryHistory _history;

    public InventorySearchService(
        Inventory inventory,
        int cacheCapacity = 50,
        int maxQueriesPerMinute = 100)
    {
        ArgumentNullException.ThrowIfNull(inventory);
        if (cacheCapacity <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(cacheCapacity), "Cache capacity must be positive.");
        }

        _inventory = inventory;
        _index = new InventorySearchIndex(inventory);
        _productCache = new LruCache<int, Product>(cacheCapacity);
        _searchCache = new LruCache<string, IReadOnlyList<Product>>(cacheCapacity,
            StringComparer.OrdinalIgnoreCase);
        _rateLimiter = new SlidingWindowRateLimiter(maxQueriesPerMinute, TimeSpan.FromMinutes(1));
        _history = new SearchQueryHistory();
    }

    /// <summary>Returns a product through the cache-aside pattern and throws when throttled.
    /// The cache stores the live Product reference for this in-memory model. Mutations must therefore
    /// invalidate that entry immediately; immutable copy caching would avoid silent shared-reference changes.
    /// </summary>
    public Product? GetProductById(int id)
    {
        EnsureRequestAllowed();

        if (_productCache.TryGet(id, out var cachedProduct))
        {
            return cachedProduct;
        }

        var product = _index.GetById(id);
        if (product is not null)
        {
            _productCache.Put(id, product);
        }

        return product;
    }

    /// <summary>Searches by tag with a normalized query cache and bounded query history.</summary>
    public IReadOnlyList<Product> SearchByTag(string tag)
    {
        EnsureRequestAllowed();
        var normalizedTag = NormalizeQuery(tag);
        _history.Record(normalizedTag);

        var key = "tag:" + normalizedTag.ToLowerInvariant();
        if (_searchCache.TryGet(key, out var cachedResults))
        {
            return cachedResults ?? Array.Empty<Product>();
        }

        var results = _index.GetByTag(normalizedTag).ToList().AsReadOnly();
        _searchCache.Put(key, results);
        return results;
    }

    /// <summary>Searches name tokens with cache-aside-style result caching.</summary>
    public IReadOnlyList<Product> SearchByNameTokens(string query)
    {
        EnsureRequestAllowed();
        var normalizedQuery = NormalizeQuery(query);
        _history.Record(normalizedQuery);

        var key = "name:" + normalizedQuery.ToLowerInvariant();
        if (_searchCache.TryGet(key, out var cachedResults))
        {
            return cachedResults ?? Array.Empty<Product>();
        }

        var results = _index.SearchByNameTokens(normalizedQuery).ToList().AsReadOnly();
        _searchCache.Put(key, results);
        return results;
    }

    public Product AddProduct(
        string name,
        string category,
        decimal price,
        int quantity,
        IEnumerable<string>? tags = null)
    {
        var product = _inventory.AddProduct(name, category, price, quantity, tags);
        _index.IndexProduct(product);
        _productCache.Remove(product.Id);
        _searchCache.Clear();
        return product;
    }

    /// <summary>
    /// Updates changed fields atomically where possible, then refreshes the index and invalidates caches.
    /// Null values preserve existing name/category/tags/price/quantity fields.
    /// </summary>
    public bool UpdateProduct(
        int id,
        string? name = null,
        string? category = null,
        decimal? price = null,
        int? quantity = null,
        IEnumerable<string>? tags = null)
    {
        var product = _inventory.GetByIdLinear(id);
        if (product is null)
        {
            return false;
        }

        var updatedName = name is null ? product.Name : ValidateRequired(name, nameof(name));
        var updatedCategory = category is null
            ? product.Category
            : ValidateRequired(category, nameof(category));
        var updatedPrice = price ?? product.Price;
        var updatedQuantity = quantity ?? product.Quantity;

        if (updatedPrice < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(price), "Price cannot be negative.");
        }

        if (updatedQuantity < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(quantity), "Quantity cannot be negative.");
        }

        string[]? updatedTags = null;
        if (tags is not null)
        {
            updatedTags = tags
                .Select(tag => ValidateRequired(tag, nameof(tags)))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray();
        }

        if (!_inventory.UpdateProduct(id, updatedPrice, updatedQuantity))
        {
            return false;
        }

        // Remove old index postings before mutating the shared Product instance.
        _index.RemoveProduct(product);

        product.Name = updatedName;
        product.Category = updatedCategory;
        if (updatedTags is not null)
        {
            product.Tags.Clear();
            foreach (var tag in updatedTags)
            {
                product.Tags.Add(tag);
            }
        }

        _index.IndexProduct(product);
        _productCache.Remove(id);
        _searchCache.Clear();
        return true;
    }

    public bool RemoveProduct(int id)
    {
        var product = _inventory.GetByIdLinear(id);
        if (product is null)
        {
            return false;
        }

        _index.RemoveProduct(product);
        if (!_inventory.RemoveProduct(id))
        {
            return false;
        }

        _productCache.Remove(id);
        _searchCache.Clear();
        return true;
    }

    public void ResetCache()
    {
        _productCache.Clear();
        _searchCache.Clear();
    }

    public void PrintStats()
    {
        Console.WriteLine(
            $"Product cache: Count={_productCache.Count}, Hits={_productCache.Hits}, " +
            $"Misses={_productCache.Misses}, Evictions={_productCache.Evictions}, " +
            $"HitRate={_productCache.HitRate:P2}");
        Console.WriteLine(
            $"Search cache: Count={_searchCache.Count}, Hits={_searchCache.Hits}, " +
            $"Misses={_searchCache.Misses}, Evictions={_searchCache.Evictions}, " +
            $"HitRate={_searchCache.HitRate:P2}");
        Console.WriteLine($"Search history: Count={_history.Count}, Last={_history.PeekLast() ?? "<none>"}");
        Console.WriteLine($"Inventory: Count={_inventory.Count}");
    }

    public long ProductCacheHits => _productCache.Hits;
    public long ProductCacheMisses => _productCache.Misses;
    public long SearchCacheHits => _searchCache.Hits;
    public long SearchCacheMisses => _searchCache.Misses;

    private void EnsureRequestAllowed()
    {
        if (!_rateLimiter.AllowRequest(DefaultRateLimitUser))
        {
            throw new InvalidOperationException("Rate limit exceeded.");
        }
    }

    private static string NormalizeQuery(string query) => ValidateRequired(query, "query");

    private static string ValidateRequired(string value, string parameterName)
    {
        ArgumentNullException.ThrowIfNull(value, parameterName);
        var normalized = value.Trim();
        return normalized.Length > 0
            ? normalized
            : throw new ArgumentException("Value cannot be empty or whitespace.", parameterName);
    }
}
