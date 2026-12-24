using InventoryApi.Api.Common;

namespace InventoryApi.Api.Models.Dtos.V1;

public record NaturalSearchRequest(string Query);

// Found by testing "electronics that are out of stock": the existing ProductQueryParameters.
// InStockOnly is one-directional (true = require stock > 0; false/null = no stock filter at
// all) - there's no way to ask for the opposite, so a plain bool can't represent "out of stock
// only" even when Claude understands the query perfectly. A 3-way filter fixes that.
public enum StockFilter
{
    Any,
    InStockOnly,
    OutOfStockOnly,
}

public record InterpretedFilters(
    string? Search,
    string? CategoryName,
    decimal? MinPrice,
    decimal? MaxPrice,
    StockFilter StockFilter,
    ProductSortField SortBy,
    bool SortDescending);

public record NaturalSearchResponse(PagedResult<ProductResponse> Results, InterpretedFilters Filters);

public record LowStockItem(string Sku, string Name, string CategoryName, int StockQuantity);

public record LowStockReportResponse(string Summary, IReadOnlyList<LowStockItem> Items, int Threshold);

public record ClassifyProductRequest(string Name, string? Description);

public record ClassifyProductResponse(string SuggestedCategoryName, int? CategoryId, string Rationale);
