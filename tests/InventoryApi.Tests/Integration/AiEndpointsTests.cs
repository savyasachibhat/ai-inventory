using System.Net.Http.Json;
using InventoryApi.Api.Models.Dtos.V1;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace InventoryApi.Tests.Integration;

/// <summary>
/// Real integration tests against the real Anthropic API - self-skip (not fail) when no key
/// is configured, same convention as the live tests in the sibling 01-knowledge-agent and
/// 04-llm-provider-playground projects. Exercises the seeded demo dataset (see
/// ProductsEndpointsTests: Electronics/Groceries/Stationery, 5 products, one - USB-C Charger -
/// out of stock).
/// </summary>
public class AiEndpointsTests : IAsyncLifetime
{
    private CustomWebApplicationFactory _factory = null!;
    private HttpClient _client = null!;
    private bool _hasAnthropicKey;

    public Task InitializeAsync()
    {
        _factory = new CustomWebApplicationFactory();
        _client = _factory.CreateClient();

        var configuration = _factory.Services.GetRequiredService<IConfiguration>();
        _hasAnthropicKey = !string.IsNullOrEmpty(configuration["Anthropic:ApiKey"]);

        return Task.CompletedTask;
    }

    public async Task DisposeAsync()
    {
        _client.Dispose();
        await _factory.DisposeAsync();
    }

    [Fact]
    public async Task LowStockReport_FlagsTheZeroStockItem()
    {
        if (!_hasAnthropicKey)
        {
            return;
        }

        var report = await _client.GetFromJsonAsync<LowStockReportResponse>("/api/v1/ai/low-stock-report?threshold=10");

        Assert.NotEmpty(report!.Summary);
        Assert.Contains(report.Items, i => i.Sku == "ELEC-002" && i.StockQuantity == 0);
    }

    [Fact]
    public async Task SearchNatural_OutOfStockQuery_ReturnsOnlyZeroStockItems()
    {
        if (!_hasAnthropicKey)
        {
            return;
        }

        // Found live during development: a plain boolean InStockOnly filter can't express
        // "out of stock only" (false just means "no stock filter"), so without the 3-way
        // StockFilter fix this query returned both the out-of-stock item and a well-stocked
        // one. This test guards against that regressing.
        var response = await _client.PostAsJsonAsync("/api/v1/ai/search-natural", new NaturalSearchRequest("electronics that are out of stock"));
        var result = await response.Content.ReadFromJsonAsync<NaturalSearchResponse>();

        Assert.NotEmpty(result!.Results.Items);
        Assert.All(result.Results.Items, p => Assert.Equal(0, p.StockQuantity));
        Assert.Contains(result.Results.Items, p => p.Sku == "ELEC-002");
    }

    [Fact]
    public async Task Classify_ObviousElectronicsDescription_SuggestsElectronics()
    {
        if (!_hasAnthropicKey)
        {
            return;
        }

        var response = await _client.PostAsJsonAsync(
            "/api/v1/ai/classify",
            new ClassifyProductRequest("Bluetooth Earphones", "Wireless in-ear earphones with 20-hour battery life"));
        var result = await response.Content.ReadFromJsonAsync<ClassifyProductResponse>();

        Assert.Equal("Electronics", result!.SuggestedCategoryName);
        Assert.NotNull(result.CategoryId);
    }
}
