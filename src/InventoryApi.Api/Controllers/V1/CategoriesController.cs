using Asp.Versioning;
using FluentValidation;
using InventoryApi.Api.Common.Exceptions;
using InventoryApi.Api.Data;
using InventoryApi.Api.Models.Dtos.V1;
using InventoryApi.Api.Models.Entities;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace InventoryApi.Api.Controllers.V1;

[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/categories")]
public class CategoriesController(AppDbContext db, IValidator<CreateCategoryRequest> validator) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<CategoryResponse>>> GetAll()
    {
        var categories = await db.Categories.OrderBy(c => c.Name).ToListAsync();
        return categories.Select(c => new CategoryResponse(c.Id, c.Name)).ToList();
    }

    [HttpPost]
    public async Task<ActionResult<CategoryResponse>> Create(CreateCategoryRequest request)
    {
        await validator.ValidateAndThrowAsync(request);

        if (await db.Categories.AnyAsync(c => c.Name == request.Name))
        {
            throw new ConflictException($"A category named '{request.Name}' already exists.");
        }

        var category = new Category { Name = request.Name };
        db.Categories.Add(category);
        await db.SaveChangesAsync();

        return new CategoryResponse(category.Id, category.Name);
    }
}
