using Asp.Versioning;
using InventoryApi.Api.Models.Dtos.V1;
using InventoryApi.Api.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace InventoryApi.Api.Controllers.V1;

/// <summary>
/// Milestone 6 (AI portfolio) - natural-language search, low-stock summarization, and
/// auto-classification layered onto the existing product/category domain. Every action here
/// calls the Anthropic API, so all three sit behind the same "anthropic-calls" rate limiter
/// used across the AI portfolio's other projects.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/ai")]
[EnableRateLimiting("anthropic-calls")]
public class AiController(
    NaturalLanguageSearchService searchService,
    LowStockReportService lowStockReportService,
    ProductClassificationService classificationService) : ControllerBase
{
    [HttpPost("search-natural")]
    public async Task<ActionResult<NaturalSearchResponse>> SearchNatural(NaturalSearchRequest request, CancellationToken cancellationToken)
    {
        var result = await searchService.SearchAsync(request.Query, cancellationToken);
        return Ok(result);
    }

    [HttpGet("low-stock-report")]
    public async Task<ActionResult<LowStockReportResponse>> LowStockReport([FromQuery] int threshold = 10, CancellationToken cancellationToken = default)
    {
        var result = await lowStockReportService.GenerateAsync(threshold, cancellationToken);
        return Ok(result);
    }

    [HttpPost("classify")]
    public async Task<ActionResult<ClassifyProductResponse>> Classify(ClassifyProductRequest request, CancellationToken cancellationToken)
    {
        var result = await classificationService.ClassifyAsync(request.Name, request.Description, cancellationToken);
        return Ok(result);
    }
}
