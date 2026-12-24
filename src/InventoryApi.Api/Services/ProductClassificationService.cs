using System.Text.Json;
using Anthropic;
using Anthropic.Models.Messages;
using InventoryApi.Api.Data;
using InventoryApi.Api.Models.Dtos.V1;
using InventoryApi.Api.Options;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace InventoryApi.Api.Services;

/// <summary>
/// Milestone 6 (AI portfolio) - suggests which existing category a new product belongs in,
/// from its name/description, instead of requiring manual category selection on every create.
/// The schema's categoryName is an enum over the real category names fetched from the DB at
/// request time, so Claude can only pick a category that actually exists - never a hallucinated one.
/// </summary>
public sealed class ProductClassificationService
{
    private readonly AnthropicClient _client;
    private readonly AppDbContext _db;
    private readonly string _model;

    public ProductClassificationService(AnthropicClient client, AppDbContext db, IOptions<AnthropicOptions> options)
    {
        _client = client;
        _db = db;
        _model = options.Value.Model;
    }

    public async Task<ClassifyProductResponse> ClassifyAsync(string name, string? description, CancellationToken cancellationToken)
    {
        var categories = await _db.Categories.Select(c => new { c.Id, c.Name }).ToListAsync(cancellationToken);

        var schema = new Dictionary<string, JsonElement>
        {
            ["type"] = JsonSerializer.SerializeToElement("object"),
            ["properties"] = JsonSerializer.SerializeToElement(new
            {
                categoryName = new { type = "string", @enum = categories.Select(c => c.Name).ToArray() },
                rationale = new { type = "string", description = "One short sentence explaining the choice." },
            }),
            ["required"] = JsonSerializer.SerializeToElement(new[] { "categoryName", "rationale" }),
            ["additionalProperties"] = JsonSerializer.SerializeToElement(false),
        };

        var prompt = description is null
            ? $"Which category does this product belong in?\n\nName: {name}"
            : $"Which category does this product belong in?\n\nName: {name}\nDescription: {description}";

        var parameters = new MessageCreateParams
        {
            Model = _model,
            MaxTokens = 300,
            Messages = [new UserMessageParam { Content = prompt }],
            OutputConfig = new OutputConfig { Format = new JsonOutputFormat { Schema = schema } },
        };

        var response = await _client.Messages.Create(parameters, cancellationToken);
        var json = response.Content.Select(b => b.Value).OfType<TextBlock>().FirstOrDefault()?.Text
            ?? throw new InvalidOperationException("Claude did not return a classification.");

        var result = JsonSerializer.Deserialize<ClaudeClassification>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
            ?? throw new InvalidOperationException("Could not parse Claude's classification.");

        var categoryId = categories.FirstOrDefault(c => c.Name == result.CategoryName)?.Id;

        return new ClassifyProductResponse(result.CategoryName, categoryId, result.Rationale);
    }

    private sealed record ClaudeClassification(string CategoryName, string Rationale);
}
