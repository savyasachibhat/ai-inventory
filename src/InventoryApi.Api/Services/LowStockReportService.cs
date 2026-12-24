using Anthropic;
using Anthropic.Models.Messages;
using InventoryApi.Api.Data;
using InventoryApi.Api.Models.Dtos.V1;
using InventoryApi.Api.Options;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace InventoryApi.Api.Services;

/// <summary>
/// Milestone 6 (AI portfolio) - generates the low-stock list the existing domain already has
/// everything needed for (just a StockQuantity comparison), then asks Claude to turn the raw
/// list into a short, readable summary a human can scan quickly instead of reading every row.
/// </summary>
public sealed class LowStockReportService
{
    private readonly AnthropicClient _client;
    private readonly AppDbContext _db;
    private readonly string _model;

    public LowStockReportService(AnthropicClient client, AppDbContext db, IOptions<AnthropicOptions> options)
    {
        _client = client;
        _db = db;
        _model = options.Value.Model;
    }

    public async Task<LowStockReportResponse> GenerateAsync(int threshold, CancellationToken cancellationToken)
    {
        var items = await _db.Products
            .Where(p => p.StockQuantity <= threshold)
            .OrderBy(p => p.StockQuantity)
            .Select(p => new LowStockItem(p.Sku, p.Name, p.Category.Name, p.StockQuantity))
            .ToListAsync(cancellationToken);

        if (items.Count == 0)
        {
            return new LowStockReportResponse(
                $"No products are at or below a stock level of {threshold}. Nothing needs attention right now.",
                items,
                threshold);
        }

        var reportLines = items.Select(i => $"- {i.Name} ({i.Sku}, {i.CategoryName}): {i.StockQuantity} units left");
        var reportText = string.Join("\n", reportLines);

        var parameters = new MessageCreateParams
        {
            Model = _model,
            MaxTokens = 400,
            Messages =
            [
                new UserMessageParam
                {
                    Content = "Summarize this low-stock inventory report in 2-4 sentences for a store manager. " +
                              "Call out anything at zero stock as urgent, and group by category if that's useful. " +
                              $"Don't just restate every row.\n\n{reportText}",
                },
            ],
        };

        var response = await _client.Messages.Create(parameters, cancellationToken);
        var summary = response.Content.Select(b => b.Value).OfType<TextBlock>().FirstOrDefault()?.Text
            ?? "Claude did not return a summary for this report.";

        return new LowStockReportResponse(summary, items, threshold);
    }
}
