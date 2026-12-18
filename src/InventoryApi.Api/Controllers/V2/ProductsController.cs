using Asp.Versioning;
using InventoryApi.Api.Common;
using InventoryApi.Api.Common.Exceptions;
using InventoryApi.Api.Data;
using InventoryApi.Api.Models.Dtos.V2;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace InventoryApi.Api.Controllers.V2;

// Only the read side changed shape in v2 (see Models/Dtos/V2/ProductDtos.cs), so only GET needed
// a new version here - create/update/delete didn't change and still live on v1.
[ApiController]
[ApiVersion("2.0")]
[Route("api/v{version:apiVersion}/products")]
public class ProductsController(AppDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PagedResult<ProductResponse>>> GetAll([FromQuery] ProductQueryParameters query)
    {
        var products = db.Products.AsQueryable();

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

        products = query.SortBy switch
        {
            ProductSortField.Price => query.SortDescending ? products.OrderByDescending(p => p.Price) : products.OrderBy(p => p.Price),
            ProductSortField.Stock => query.SortDescending ? products.OrderByDescending(p => p.StockQuantity) : products.OrderBy(p => p.StockQuantity),
            _ => query.SortDescending ? products.OrderByDescending(p => p.Name) : products.OrderBy(p => p.Name),
        };

        var totalCount = await products.CountAsync();
        var items = await products
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .Select(p => new ProductResponse(
                p.Id, p.Sku, p.Name, p.Description, p.Price, p.StockQuantity, p.StockQuantity > 0,
                new CategoryRef(p.CategoryId, p.Category.Name), p.IsActive, p.CreatedAtUtc, p.UpdatedAtUtc))
            .ToListAsync();

        return new PagedResult<ProductResponse>
        {
            Items = items,
            Page = query.Page,
            PageSize = query.PageSize,
            TotalCount = totalCount,
        };
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<ProductResponse>> GetById(int id)
    {
        var product = await db.Products.Include(p => p.Category).FirstOrDefaultAsync(p => p.Id == id)
            ?? throw new NotFoundException($"No product exists with ID {id}.");

        return new ProductResponse(
            product.Id, product.Sku, product.Name, product.Description, product.Price, product.StockQuantity,
            product.StockQuantity > 0, new CategoryRef(product.CategoryId, product.Category.Name),
            product.IsActive, product.CreatedAtUtc, product.UpdatedAtUtc);
    }
}
