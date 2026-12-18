using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using InventoryApi.Api.Common;
using InventoryApi.Api.Models.Dtos.V1;
using Microsoft.AspNetCore.Mvc;
using Xunit;

namespace InventoryApi.Tests.Integration;

// Exercises the seeded demo dataset: Electronics/Groceries/Stationery categories, 5 products,
// one of them (USB-C Charger) out of stock. See DbSeeder for the fixed data these tests depend on.
public class ProductsEndpointsTests : IAsyncLifetime
{
    private CustomWebApplicationFactory _factory = null!;
    private HttpClient _client = null!;

    public Task InitializeAsync()
    {
        _factory = new CustomWebApplicationFactory();
        _client = _factory.CreateClient();
        return Task.CompletedTask;
    }

    public async Task DisposeAsync()
    {
        _client.Dispose();
        await _factory.DisposeAsync();
    }

    [Fact]
    public async Task GetAll_ReturnsAllSeededProducts_ByDefault()
    {
        var result = await _client.GetFromJsonAsync<PagedResult<ProductResponse>>("/api/v1/products");

        Assert.Equal(5, result!.TotalCount);
        Assert.Equal(5, result.Items.Count);
    }

    [Fact]
    public async Task GetAll_InStockOnly_ExcludesOutOfStockProduct()
    {
        var result = await _client.GetFromJsonAsync<PagedResult<ProductResponse>>("/api/v1/products?inStockOnly=true");

        Assert.Equal(4, result!.TotalCount);
        Assert.DoesNotContain(result.Items, p => p.Sku == "ELEC-002");
    }

    [Fact]
    public async Task GetAll_FiltersByCategory()
    {
        var result = await _client.GetFromJsonAsync<PagedResult<ProductResponse>>("/api/v1/products?categoryId=2");

        Assert.Equal(2, result!.TotalCount);
        Assert.All(result.Items, p => Assert.Equal("Groceries", p.CategoryName));
    }

    [Fact]
    public async Task GetAll_SearchMatchesSku()
    {
        var result = await _client.GetFromJsonAsync<PagedResult<ProductResponse>>("/api/v1/products?search=GRO-101");

        Assert.Equal(1, result!.TotalCount);
        Assert.Equal("Parle-G Biscuits", result.Items.Single().Name);
    }

    [Fact]
    public async Task GetAll_PageSize_LimitsItemsReturned()
    {
        var result = await _client.GetFromJsonAsync<PagedResult<ProductResponse>>("/api/v1/products?pageSize=2");

        Assert.Equal(5, result!.TotalCount);
        Assert.Equal(2, result.Items.Count);
        Assert.Equal(3, result.TotalPages);
    }

    [Fact]
    public async Task GetById_UnknownId_Returns404WithProblemDetails()
    {
        var response = await _client.GetAsync("/api/v1/products/9999");
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("Not Found", problem!.Title);
    }

    [Fact]
    public async Task Create_WithInvalidSkuAndPrice_Returns400WithFieldErrors()
    {
        var response = await _client.PostAsJsonAsync("/api/v1/products", new
        {
            Sku = "lowercase-not-allowed",
            Name = "Test Product",
            Price = -5,
            StockQuantity = 10,
            CategoryId = 1,
        });

        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.True(problem!.Errors.ContainsKey("Sku"));
        Assert.True(problem.Errors.ContainsKey("Price"));
    }

    [Fact]
    public async Task Create_WithUnknownCategory_Returns400()
    {
        var response = await _client.PostAsJsonAsync("/api/v1/products", new
        {
            Sku = "NEW-001",
            Name = "Brand New Product",
            Price = 100,
            StockQuantity = 5,
            CategoryId = 9999,
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Create_WithDuplicateSku_Returns409()
    {
        var response = await _client.PostAsJsonAsync("/api/v1/products", new
        {
            Sku = "ELEC-001",
            Name = "Another Mouse",
            Price = 100,
            StockQuantity = 5,
            CategoryId = 1,
        });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task Create_WithValidData_Returns201()
    {
        var response = await _client.PostAsJsonAsync("/api/v1/products", new
        {
            Sku = "NEW-002",
            Name = "Brand New Product",
            Price = 249.99,
            StockQuantity = 20,
            CategoryId = 1,
        });

        var created = await response.Content.ReadFromJsonAsync<ProductResponse>();

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal("NEW-002", created!.Sku);
        Assert.Equal("Electronics", created.CategoryName);
    }

    [Fact]
    public async Task Patch_OnlyChangesProvidedFields()
    {
        var response = await _client.PatchAsJsonAsync("/api/v1/products/1", new { StockQuantity = 7 });
        var updated = await response.Content.ReadFromJsonAsync<ProductResponse>();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(7, updated!.StockQuantity);
        Assert.Equal("Wireless Mouse", updated.Name); // untouched
    }

    [Fact]
    public async Task Delete_SoftDeletes_SubsequentGetByIdReturns404()
    {
        var deleteResponse = await _client.DeleteAsync("/api/v1/products/3");
        Assert.Equal(HttpStatusCode.NoContent, deleteResponse.StatusCode);

        var getResponse = await _client.GetAsync("/api/v1/products/3");
        Assert.Equal(HttpStatusCode.NotFound, getResponse.StatusCode);
    }

    [Fact]
    public async Task V2_GetById_ReturnsNestedCategoryAndRenamedStockField()
    {
        var response = await _client.GetAsync("/api/v2/products/1");
        var json = await response.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(json.TryGetProperty("stock", out _));
        Assert.False(json.TryGetProperty("stockQuantity", out _));
        Assert.True(json.GetProperty("category").TryGetProperty("name", out var categoryName));
        Assert.Equal("Electronics", categoryName.GetString());
    }
}
