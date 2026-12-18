namespace InventoryApi.Api.Models.Dtos.V1;

public record ProductResponse(
    int Id,
    string Sku,
    string Name,
    string? Description,
    decimal Price,
    int StockQuantity,
    int CategoryId,
    string CategoryName,
    bool IsActive,
    DateTime CreatedAtUtc,
    DateTime UpdatedAtUtc);

public record CreateProductRequest(string Sku, string Name, string? Description, decimal Price, int StockQuantity, int CategoryId);

public record UpdateProductRequest(string Name, string? Description, decimal Price, int StockQuantity, int CategoryId);

// Every field optional on purpose - PATCH only changes what's sent, unlike PUT which replaces everything.
public record PatchProductRequest(string? Name, string? Description, decimal? Price, int? StockQuantity, int? CategoryId);
