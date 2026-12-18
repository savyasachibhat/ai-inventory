namespace InventoryApi.Api.Common;

public enum ProductSortField
{
    Name,
    Price,
    Stock,
}

public class ProductQueryParameters
{
    private const int MaxPageSize = 100;
    private int _pageSize = 20;

    public int Page { get; set; } = 1;

    public int PageSize
    {
        get => _pageSize;
        set => _pageSize = value is < 1 or > MaxPageSize ? MaxPageSize : value;
    }

    // Matches against the product name or SKU.
    public string? Search { get; set; }
    public int? CategoryId { get; set; }
    public decimal? MinPrice { get; set; }
    public decimal? MaxPrice { get; set; }
    public bool? InStockOnly { get; set; }

    public ProductSortField SortBy { get; set; } = ProductSortField.Name;
    public bool SortDescending { get; set; }
}
