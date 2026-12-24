using InventoryApi.Api.Models.Entities;

namespace InventoryApi.Api.Common;

/// <summary>
/// Milestone 6 (AI portfolio) - the same filter semantics as V1's ProductsController.GetAll,
/// factored out so the natural-language search endpoint can apply Claude-interpreted filters
/// without a third copy of this logic (V1 and V2 controllers already each have their own copy).
/// Deliberately not used to refactor V1/V2 themselves - those are existing, tested code outside
/// this milestone's scope, and touching them isn't worth the risk for a one-feature addition.
/// </summary>
public static class ProductFilterBuilder
{
    public static IQueryable<Product> Apply(IQueryable<Product> products, ProductQueryParameters query)
    {
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var search = query.Search.Trim();
            products = products.Where(p => p.Name.Contains(search) || p.Sku.Contains(search));
        }

        if (query.CategoryId is not null)
        {
            products = products.Where(p => p.CategoryId == query.CategoryId);
        }

        if (query.MinPrice is not null)
        {
            products = products.Where(p => p.Price >= query.MinPrice);
        }

        if (query.MaxPrice is not null)
        {
            products = products.Where(p => p.Price <= query.MaxPrice);
        }

        if (query.InStockOnly == true)
        {
            products = products.Where(p => p.StockQuantity > 0);
        }

        return query.SortBy switch
        {
            ProductSortField.Price => query.SortDescending ? products.OrderByDescending(p => p.Price) : products.OrderBy(p => p.Price),
            ProductSortField.Stock => query.SortDescending ? products.OrderByDescending(p => p.StockQuantity) : products.OrderBy(p => p.StockQuantity),
            _ => query.SortDescending ? products.OrderByDescending(p => p.Name) : products.OrderBy(p => p.Name),
        };
    }
}
