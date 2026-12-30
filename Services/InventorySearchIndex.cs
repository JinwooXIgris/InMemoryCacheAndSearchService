using InMemoryCacheAndSearchService.Models;

namespace InMemoryCacheAndSearchService.Services;

/// <summary>
/// Dictionary/HashSet/SortedDictionary indexes over the inventory's list baseline.
/// Rebuild after bulk inventory changes; use IndexProduct/RemoveProduct for incremental changes.
/// </summary>
public sealed class InventorySearchIndex
{
    private readonly Dictionary<int, Product> _byId = new();
    private readonly Dictionary<string, Product> _byName =
        new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _categories =
        new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _allTags =
        new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, HashSet<int>> _tagToProductIds =
        new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, HashSet<int>> _nameTokenToProductIds =
        new(StringComparer.OrdinalIgnoreCase);
    private readonly SortedDictionary<string, List<int>> _productsByCategorySorted =
        new(StringComparer.OrdinalIgnoreCase);

    // Snapshots prevent stale lookups when a product's name/category/tags are mutated before removal.
    private readonly Dictionary<int, string> _indexedNameById = new();
    private readonly Dictionary<int, string> _indexedCategoryById = new();
    private readonly Dictionary<int, HashSet<string>> _indexedTagsById = new();
    private readonly Dictionary<int, HashSet<string>> _indexedNameTokensById = new();

    public InventorySearchIndex(Inventory inventory)
    {
        ArgumentNullException.ThrowIfNull(inventory);
        Rebuild(inventory.Products);
    }

    public InventorySearchIndex(IEnumerable<Product> products)
    {
        ArgumentNullException.ThrowIfNull(products);
        Rebuild(products);
    }

    /// <summary>Rebuilds every structure in O(n) average time plus each product's tag/token work.</summary>
    public void Rebuild(IEnumerable<Product> products)
    {
        ArgumentNullException.ThrowIfNull(products);

        _byId.Clear();
        _byName.Clear();
        _categories.Clear();
        _allTags.Clear();
        _tagToProductIds.Clear();
        _nameTokenToProductIds.Clear();
        _productsByCategorySorted.Clear();
        _indexedNameById.Clear();
        _indexedCategoryById.Clear();
        _indexedTagsById.Clear();
        _indexedNameTokensById.Clear();

        foreach (var product in products)
        {
            IndexProduct(product);
        }
    }

    /// <summary>Adds or refreshes all postings for one product.</summary>
    public void IndexProduct(Product product)
    {
        ArgumentNullException.ThrowIfNull(product);

        RemoveProductPostings(product.Id);

        var normalizedName = Normalize(product.Name);
        var normalizedCategory = Normalize(product.Category);

        _byId[product.Id] = product;
        _byName[normalizedName] = product; // Last matching name wins.
        _categories.Add(normalizedCategory);
        _indexedNameById[product.Id] = normalizedName;
        _indexedCategoryById[product.Id] = normalizedCategory;

        if (!_productsByCategorySorted.TryGetValue(normalizedCategory, out var categoryIds))
        {
            categoryIds = new List<int>();
            _productsByCategorySorted.Add(normalizedCategory, categoryIds);
        }
        categoryIds.Add(product.Id);

        var indexedTags = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var tag in product.Tags)
        {
            var normalizedTag = Normalize(tag);
            indexedTags.Add(normalizedTag);
            _allTags.Add(normalizedTag);
            if (!_tagToProductIds.TryGetValue(normalizedTag, out var productIds))
            {
                productIds = new HashSet<int>();
                _tagToProductIds.Add(normalizedTag, productIds);
            }
            productIds.Add(product.Id);
        }
        _indexedTagsById[product.Id] = indexedTags;

        var indexedTokens = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var token in Tokenize(normalizedName))
        {
            indexedTokens.Add(token);
            if (!_nameTokenToProductIds.TryGetValue(token, out var productIds))
            {
                productIds = new HashSet<int>();
                _nameTokenToProductIds.Add(token, productIds);
            }
            productIds.Add(product.Id);
        }
        _indexedNameTokensById[product.Id] = indexedTokens;
    }

    /// <summary>Removes every posting owned by a product ID and cleans empty buckets.</summary>
    public void RemoveProduct(Product product)
    {
        ArgumentNullException.ThrowIfNull(product);
        RemoveProductPostings(product.Id);
        _byId.Remove(product.Id);

        // Remove _byName only if this product still owns the name mapping.
        if (_indexedNameById.TryGetValue(product.Id, out var previousName))
        {
            // Ownership was already cleaned by RemoveProductPostings; this block is defensive.
            if (_byName.TryGetValue(previousName, out var indexedProduct) &&
                ReferenceEquals(indexedProduct, product))
            {
                _byName.Remove(previousName);
            }
        }
    }

    public Product? GetById(int id) =>
        _byId.TryGetValue(id, out var product) ? product : null;

    public Product? GetByName(string name)
    {
        var normalizedName = Normalize(name);
        return _byName.TryGetValue(normalizedName, out var product) ? product : null;
    }

    public bool HasCategory(string category) =>
        _categories.Contains(Normalize(category));

    public bool HasTag(string tag) =>
        _allTags.Contains(Normalize(tag));

    /// <summary>Maps a tag's posting IDs back to products in ID order.</summary>
    public IEnumerable<Product> GetByTag(string tag)
    {
        var normalizedTag = Normalize(tag);
        if (!_tagToProductIds.TryGetValue(normalizedTag, out var productIds))
        {
            yield break;
        }

        foreach (var id in productIds.OrderBy(value => value))
        {
            if (_byId.TryGetValue(id, out var product))
            {
                yield return product;
            }
        }
    }

    /// <summary>
    /// Intersects postings for the query tokens, so a product must contain every token.
    /// Empty or whitespace-only queries return no results.
    /// </summary>
    public IEnumerable<Product> SearchByNameTokens(string query)
    {
        var tokens = Tokenize(query).ToArray();
        if (tokens.Length == 0)
        {
            yield break;
        }

        HashSet<int>? matches = null;
        foreach (var token in tokens)
        {
            if (!_nameTokenToProductIds.TryGetValue(token, out var postings))
            {
                yield break;
            }

            matches = matches is null
                ? new HashSet<int>(postings)
                : matches.Where(postings.Contains).ToHashSet();

            if (matches.Count == 0)
            {
                yield break;
            }
        }

        foreach (var id in matches!.OrderBy(value => value))
        {
            if (_byId.TryGetValue(id, out var product))
            {
                yield return product;
            }
        }
    }

    /// <summary>Sorted category names from the SortedDictionary key view.</summary>
    public IEnumerable<string> CategoriesSorted() => _productsByCategorySorted.Keys;

    /// <summary>Returns products in the category, ordered by their current posting ID.</summary>
    public IEnumerable<Product> GetByCategorySorted(string category)
    {
        var normalizedCategory = Normalize(category);
        if (!_productsByCategorySorted.TryGetValue(normalizedCategory, out var productIds))
        {
            yield break;
        }

        foreach (var id in productIds)
        {
            if (_byId.TryGetValue(id, out var product))
            {
                yield return product;
            }
        }
    }

    private void RemoveProductPostings(int id)
    {
        if (_indexedNameById.TryGetValue(id, out var oldName))
        {
            if (_byName.TryGetValue(oldName, out var indexedProduct) &&
                indexedProduct.Id == id)
            {
                _byName.Remove(oldName);
                RestoreNameMapping(oldName, id);
            }
        }

        if (_indexedCategoryById.TryGetValue(id, out var oldCategory) &&
            _productsByCategorySorted.TryGetValue(oldCategory, out var categoryIds))
        {
            categoryIds.Remove(id);
            if (categoryIds.Count == 0)
            {
                _productsByCategorySorted.Remove(oldCategory);
                _categories.Remove(oldCategory);
            }
        }

        if (_indexedTagsById.TryGetValue(id, out var oldTags))
        {
            foreach (var oldTag in oldTags)
            {
                if (_tagToProductIds.TryGetValue(oldTag, out var tagIds))
                {
                    tagIds.Remove(id);
                    if (tagIds.Count == 0)
                    {
                        _tagToProductIds.Remove(oldTag);
                        _allTags.Remove(oldTag);
                    }
                }
            }
        }

        if (_indexedNameTokensById.TryGetValue(id, out var oldTokens))
        {
            foreach (var oldToken in oldTokens)
            {
                if (_nameTokenToProductIds.TryGetValue(oldToken, out var tokenIds))
                {
                    tokenIds.Remove(id);
                    if (tokenIds.Count == 0)
                    {
                        _nameTokenToProductIds.Remove(oldToken);
                    }
                }
            }
        }

        _indexedNameById.Remove(id);
        _indexedCategoryById.Remove(id);
        _indexedTagsById.Remove(id);
        _indexedNameTokensById.Remove(id);
        _byId.Remove(id);
    }

    private static string Normalize(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        var normalized = value.Trim();
        return normalized.Length > 0
            ? normalized
            : throw new ArgumentException("Search text cannot be empty or whitespace.");
    }

    private static IEnumerable<string> Tokenize(string value)
    {
        return NormalizeForTokens(value)
            .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(token => token.Trim().ToLowerInvariant());
    }

    private static string NormalizeForTokens(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        return value.Trim();
    }

    private void RestoreNameMapping(string removedName, int removedId)
    {
        Product? fallback = null;
        foreach (var candidate in _byId.Values)
        {
            if (candidate.Id == removedId)
            {
                continue;
            }

            if (_indexedNameById.TryGetValue(candidate.Id, out var candidateName) &&
                string.Equals(candidateName, removedName, StringComparison.OrdinalIgnoreCase) &&
                (fallback is null || candidate.Id > fallback.Id))
            {
                fallback = candidate;
            }
        }

        if (fallback is not null)
        {
            _byName[removedName] = fallback;
        }
    }
}
