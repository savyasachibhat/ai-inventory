using System.Text.Json;
using Anthropic;
using Anthropic.Models.Messages;
using InventoryApi.Api.Common;
using InventoryApi.Api.Data;
using InventoryApi.Api.Models.Dtos.V1;
using InventoryApi.Api.Options;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace InventoryApi.Api.Services;

/// <summary>
/// Milestone 6 (AI portfolio) - turns a free-text inventory search into the same typed
/// filters ProductsController.GetAll already accepts, via Claude's structured-output feature
/// (no embeddings/Voyage involved - this is intent parsing against a small, known set of
/// fields and real category names, not a semantic-similarity problem, so there's nothing for
/// an embedding model to add here; see README for the fuller reasoning).
/// </summary>
public sealed class NaturalLanguageSearchService
{
    private readonly AnthropicClient _client;
    private readonly AppDbContext _db;
    private readonly string _model;

    public NaturalLanguageSearchService(AnthropicClient client, AppDbContext db, IOptions<AnthropicOptions> options)
    {
        _client = client;
        _db = db;
        _model = options.Value.Model;
    }

    public async Task<NaturalSearchResponse> SearchAsync(string query, CancellationToken cancellationToken)
    {
        var categoryNames = await _db.Categories.Select(c => c.Name).ToListAsync(cancellationToken);

        var schema = new Dictionary<string, JsonElement>
        {
            ["type"] = JsonSerializer.SerializeToElement("object"),
            ["properties"] = JsonSerializer.SerializeToElement(new
            {
                search = new { type = "string", description = "A substring to match against the product name or SKU. Omit if the query doesn't name a specific product or keyword." },
                categoryName = new { type = "string", @enum = categoryNames, description = "Omit unless the query clearly refers to one of these existing categories." },
                minPrice = new { type = "number", description = "Omit unless the query mentions a minimum price." },
                maxPrice = new { type = "number", description = "Omit unless the query mentions a maximum price." },
                stockFilter = new
                {
                    type = "string",
                    @enum = new[] { "Any", "InStockOnly", "OutOfStockOnly" },
                    description = "InStockOnly if the query asks for items that are in stock/available. OutOfStockOnly if it asks for items that are out of stock/unavailable/sold out. Any otherwise.",
                },
                sortBy = new { type = "string", @enum = new[] { "Name", "Price", "Stock" } },
                sortDescending = new { type = "boolean" },
            }),
            ["required"] = JsonSerializer.SerializeToElement(new[] { "stockFilter", "sortBy", "sortDescending" }),
            ["additionalProperties"] = JsonSerializer.SerializeToElement(false),
        };

        var parameters = new MessageCreateParams
        {
            Model = _model,
            MaxTokens = 500,
            Messages =
            [
                new UserMessageParam
                {
                    Content = $"Interpret this inventory search request into structured filters: \"{query}\"",
                },
            ],
            OutputConfig = new OutputConfig { Format = new JsonOutputFormat { Schema = schema } },
        };

        var response = await _client.Messages.Create(parameters, cancellationToken);
        var json = response.Content.Select(b => b.Value).OfType<TextBlock>().FirstOrDefault()?.Text
            ?? throw new InvalidOperationException("Claude did not return structured output for the search query.");

        var interpreted = JsonSerializer.Deserialize<ClaudeInterpretedQuery>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
            ?? throw new InvalidOperationException("Could not parse Claude's interpreted query.");

        var categoryId = interpreted.CategoryName is not null
            ? (await _db.Categories.FirstOrDefaultAsync(c => c.Name == interpreted.CategoryName, cancellationToken))?.Id
            : null;

        var sortBy = Enum.TryParse<ProductSortField>(interpreted.SortBy, ignoreCase: true, out var parsedSort)
            ? parsedSort
            : ProductSortField.Name;

        var stockFilter = Enum.TryParse<StockFilter>(interpreted.StockFilter, ignoreCase: true, out var parsedStockFilter)
            ? parsedStockFilter
            : StockFilter.Any;

        var queryParams = new ProductQueryParameters
        {
            Search = interpreted.Search,
            CategoryId = categoryId,
            MinPrice = interpreted.MinPrice,
            MaxPrice = interpreted.MaxPrice,
            // ProductQueryParameters.InStockOnly is one-directional (true = require stock > 0;
            // false/null = no filter) - it has no way to express "out of stock only", so that
            // case is applied separately below instead of through the shared filter builder.
            InStockOnly = stockFilter == StockFilter.InStockOnly,
            SortBy = sortBy,
            SortDescending = interpreted.SortDescending,
        };

        var productsQuery = ProductFilterBuilder.Apply(_db.Products.AsQueryable(), queryParams);
        if (stockFilter == StockFilter.OutOfStockOnly)
        {
            productsQuery = productsQuery.Where(p => p.StockQuantity == 0);
        }

        var totalCount = await productsQuery.CountAsync(cancellationToken);
        var items = await productsQuery
            .Skip((queryParams.Page - 1) * queryParams.PageSize)
            .Take(queryParams.PageSize)
            .Select(p => new ProductResponse(
                p.Id, p.Sku, p.Name, p.Description, p.Price, p.StockQuantity,
                p.CategoryId, p.Category.Name, p.IsActive, p.CreatedAtUtc, p.UpdatedAtUtc))
            .ToListAsync(cancellationToken);

        var pagedResult = new PagedResult<ProductResponse>
        {
            Items = items,
            Page = queryParams.Page,
            PageSize = queryParams.PageSize,
            TotalCount = totalCount,
        };

        var filters = new InterpretedFilters(
            interpreted.Search,
            interpreted.CategoryName,
            interpreted.MinPrice,
            interpreted.MaxPrice,
            stockFilter,
            sortBy,
            interpreted.SortDescending);

        return new NaturalSearchResponse(pagedResult, filters);
    }

    private sealed record ClaudeInterpretedQuery(
        string? Search,
        string? CategoryName,
        decimal? MinPrice,
        decimal? MaxPrice,
        string StockFilter,
        string SortBy,
        bool SortDescending);
}
