namespace InMemoryCacheAndSearchService.Models;

/// <summary>A validated inventory item with case-insensitive, unique tags.</summary>
public sealed class Product
{
    public const int DefaultLowStockThreshold = 5;

    private string _name;
    private string _category;
    private decimal _price;
    private int _quantity;

    public int Id { get; }

    // Keep these setters validated because products may be edited after construction.
    public string Name
    {
        get => _name;
        set => _name = ValidateRequiredText(value, nameof(Name));
    }

    public string Category
    {
        get => _category;
        set => _category = ValidateRequiredText(value, nameof(Category));
    }

    public decimal Price
    {
        get => _price;
        set => _price = ValidatePrice(value);
    }

    public int Quantity
    {
        get => _quantity;
        set => _quantity = ValidateQuantity(value);
    }

    public HashSet<string> Tags { get; }

    /// <summary>Stock state is derived from quantity, except when explicitly discontinued.</summary>
    public StockStatus Status => IsDiscontinued
        ? StockStatus.Discontinued
        : Quantity == 0
            ? StockStatus.OutOfStock
            : Quantity <= DefaultLowStockThreshold
                ? StockStatus.LowStock
                : StockStatus.InStock;

    public bool IsDiscontinued { get; private set; }

    public Product(
        int id,
        string name,
        string category,
        decimal price,
        int quantity,
        IEnumerable<string>? tags = null)
    {
        if (id <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(id), "Product ID must be positive.");
        }

        Id = id;
        _name = ValidateRequiredText(name, nameof(name));
        _category = ValidateRequiredText(category, nameof(category));
        _price = ValidatePrice(price);
        _quantity = ValidateQuantity(quantity);
        Tags = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        if (tags is not null)
        {
            foreach (var tag in tags)
            {
                Tags.Add(ValidateRequiredText(tag, nameof(tags)));
            }
        }
    }

    /// <summary>Allows temporary discontinuation without losing the recorded stock quantity.</summary>
    public void SetDiscontinued(bool isDiscontinued) => IsDiscontinued = isDiscontinued;

    public override string ToString() =>
        $"{Name} (ID: {Id}, Category: {Category}, Price: {Price:C}, Quantity: {Quantity}, Status: {Status})";

    private static string ValidateRequiredText(string value, string parameterName)
    {
        ArgumentNullException.ThrowIfNull(value, parameterName);
        var trimmed = value.Trim();
        return trimmed.Length > 0
            ? trimmed
            : throw new ArgumentException("Value cannot be empty or whitespace.", parameterName);
    }

    private static decimal ValidatePrice(decimal price) => price >= 0
        ? price
        : throw new ArgumentOutOfRangeException(nameof(price), "Price cannot be negative.");

    private static int ValidateQuantity(int quantity) => quantity >= 0
        ? quantity
        : throw new ArgumentOutOfRangeException(nameof(quantity), "Quantity cannot be negative.");
}
