using System.Collections.ObjectModel;

namespace InMemoryCacheAndSearchService.Models;

/// <summary>
/// Small in-memory inventory that deliberately keeps a list as the linear-search baseline.
/// Search indexes and caches can be layered on top without hiding the O(n) comparison path.
/// </summary>
public sealed class Inventory
{
    private readonly List<Product> _products = new();
    private readonly ReadOnlyCollection<Product> _productsView;
    private int _nextId = 1;

    public Inventory()
    {
        // The wrapper reflects later list mutations but prevents callers from editing membership.
        _productsView = _products.AsReadOnly();
    }

    public IReadOnlyList<Product> Products => _productsView;
    public int Count => _products.Count;

    public Product AddProduct(
        string name,
        string category,
        decimal price,
        int quantity,
        IEnumerable<string>? tags = null)
    {
        // Construct first so invalid input never consumes an ID or partially changes inventory.
        var nextId = checked(_nextId + 1);
        var product = new Product(_nextId, name, category, price, quantity, tags);
        _products.Add(product);
        _nextId = nextId;
        return product;
    }

    /// <summary>Updates price and stock together; returns false when the ID is absent.</summary>
    public bool UpdateProduct(int id, decimal price, int quantity)
    {
        var product = GetByIdLinear(id);
        if (product is null)
        {
            return false;
        }

        // Validate both values before either setter runs, keeping an invalid update atomic.
        if (price < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(price), "Price cannot be negative.");
        }

        if (quantity < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(quantity), "Quantity cannot be negative.");
        }

        product.Price = price;
        product.Quantity = quantity;
        return true;
    }

    public bool RemoveProduct(int id)
    {
        var product = GetByIdLinear(id);
        return product is not null && _products.Remove(product);
    }

    /// <summary>Linear O(n) lookup, retained for baseline comparisons with indexed lookup.</summary>
    public Product? GetByIdLinear(int id) => _products.Find(product => product.Id == id);
}
