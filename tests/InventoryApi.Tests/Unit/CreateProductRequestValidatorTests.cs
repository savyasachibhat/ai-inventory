using InventoryApi.Api.Data;
using InventoryApi.Api.Models.Dtos.V1;
using InventoryApi.Api.Models.Entities;
using InventoryApi.Api.Validators;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace InventoryApi.Tests.Unit;

public class CreateProductRequestValidatorTests
{
    private static async Task<AppDbContext> CreateDbWithCategoryAsync()
    {
        var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        db.Categories.Add(new Category { Id = 1, Name = "Electronics" });
        await db.SaveChangesAsync();
        return db;
    }

    [Fact]
    public async Task ValidRequest_PassesValidation()
    {
        await using var db = await CreateDbWithCategoryAsync();
        var validator = new CreateProductRequestValidator(db);

        var result = await validator.ValidateAsync(new CreateProductRequest("SKU-001", "Test Product", "A description", 10, 5, 1));

        Assert.True(result.IsValid);
    }

    [Fact]
    public async Task LowercaseSku_FailsValidation()
    {
        await using var db = await CreateDbWithCategoryAsync();
        var validator = new CreateProductRequestValidator(db);

        var result = await validator.ValidateAsync(new CreateProductRequest("sku-001", "Test Product", null, 10, 5, 1));

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == "Sku");
    }

    [Fact]
    public async Task NonPositivePrice_FailsValidation()
    {
        await using var db = await CreateDbWithCategoryAsync();
        var validator = new CreateProductRequestValidator(db);

        var result = await validator.ValidateAsync(new CreateProductRequest("SKU-001", "Test Product", null, 0, 5, 1));

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == "Price");
    }

    [Fact]
    public async Task UnknownCategoryId_FailsValidation()
    {
        await using var db = await CreateDbWithCategoryAsync();
        var validator = new CreateProductRequestValidator(db);

        var result = await validator.ValidateAsync(new CreateProductRequest("SKU-001", "Test Product", null, 10, 5, 999));

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == "CategoryId");
    }
}
