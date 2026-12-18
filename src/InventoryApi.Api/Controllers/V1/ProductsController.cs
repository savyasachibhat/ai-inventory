using Asp.Versioning;
using FluentValidation;
using InventoryApi.Api.Common;
using InventoryApi.Api.Common.Exceptions;
using InventoryApi.Api.Data;
using InventoryApi.Api.Models.Dtos.V1;
using InventoryApi.Api.Models.Entities;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace InventoryApi.Api.Controllers.V1;

[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/products")]
public class ProductsController(
    AppDbContext db,
    IValidator<CreateProductRequest> createValidator,
    IValidator<UpdateProductRequest> updateValidator,
    IValidator<PatchProductRequest> patchValidator) : ControllerBase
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
                p.Id, p.Sku, p.Name, p.Description, p.Price, p.StockQuantity,
                p.CategoryId, p.Category.Name, p.IsActive, p.CreatedAtUtc, p.UpdatedAtUtc))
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
        var product = await FindOrThrowAsync(id);
        return ToResponse(product);
    }

    [HttpPost]
    public async Task<ActionResult<ProductResponse>> Create(CreateProductRequest request)
    {
        await createValidator.ValidateAndThrowAsync(request);

        if (await db.Products.AnyAsync(p => p.Sku == request.Sku))
        {
            throw new ConflictException($"A product with SKU '{request.Sku}' already exists.");
        }

        var product = new Product
        {
            Sku = request.Sku,
            Name = request.Name,
            Description = request.Description,
            Price = request.Price,
            StockQuantity = request.StockQuantity,
            CategoryId = request.CategoryId,
        };

        db.Products.Add(product);
        await db.SaveChangesAsync();

        await db.Entry(product).Reference(p => p.Category).LoadAsync();
        return CreatedAtAction(nameof(GetById), new { id = product.Id, version = "1.0" }, ToResponse(product));
    }

    [HttpPut("{id:int}")]
    public async Task<ActionResult<ProductResponse>> Update(int id, UpdateProductRequest request)
    {
        await updateValidator.ValidateAndThrowAsync(request);

        var product = await FindOrThrowAsync(id);
        product.Name = request.Name;
        product.Description = request.Description;
        product.Price = request.Price;
        product.StockQuantity = request.StockQuantity;
        product.CategoryId = request.CategoryId;
        product.UpdatedAtUtc = DateTime.UtcNow;

        await db.SaveChangesAsync();
        await db.Entry(product).Reference(p => p.Category).LoadAsync();
        return ToResponse(product);
    }

    [HttpPatch("{id:int}")]
    public async Task<ActionResult<ProductResponse>> Patch(int id, PatchProductRequest request)
    {
        await patchValidator.ValidateAndThrowAsync(request);

        var product = await FindOrThrowAsync(id);

        if (request.Name is not null)
        {
            product.Name = request.Name;
        }

        if (request.Description is not null)
        {
            product.Description = request.Description;
        }

        if (request.Price is not null)
        {
            product.Price = request.Price.Value;
        }

        if (request.StockQuantity is not null)
        {
            product.StockQuantity = request.StockQuantity.Value;
        }

        if (request.CategoryId is not null)
        {
            product.CategoryId = request.CategoryId.Value;
        }

        product.UpdatedAtUtc = DateTime.UtcNow;
        await db.SaveChangesAsync();
        await db.Entry(product).Reference(p => p.Category).LoadAsync();
        return ToResponse(product);
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        var product = await FindOrThrowAsync(id);

        // Soft delete - the query filter on Product hides it from normal reads from here on.
        product.IsActive = false;
        product.UpdatedAtUtc = DateTime.UtcNow;
        await db.SaveChangesAsync();

        return NoContent();
    }

    private async Task<Product> FindOrThrowAsync(int id) =>
        await db.Products.Include(p => p.Category).FirstOrDefaultAsync(p => p.Id == id)
        ?? throw new NotFoundException($"No product exists with ID {id}.");

    private static ProductResponse ToResponse(Product p) => new(
        p.Id, p.Sku, p.Name, p.Description, p.Price, p.StockQuantity,
        p.CategoryId, p.Category.Name, p.IsActive, p.CreatedAtUtc, p.UpdatedAtUtc);
}
