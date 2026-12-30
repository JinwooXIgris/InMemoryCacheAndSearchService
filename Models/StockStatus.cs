namespace InMemoryCacheAndSearchService.Models;

/// <summary>Finite stock states used by inventory displays and grouping.</summary>
public enum StockStatus
{
    OutOfStock,
    LowStock,
    InStock,
    Discontinued
}
