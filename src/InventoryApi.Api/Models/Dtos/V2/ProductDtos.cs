namespace InventoryApi.Api.Models.Dtos.V2;

// V2 changes the shape, not just adds a field - that's why it's a new version instead of just a
// new optional property on v1. "stockQuantity" becomes "stock", category is now a nested object
// instead of two flat fields, and "inStock" is computed for callers that don't want to do the
// stock > 0 check themselves.
public record CategoryRef(int Id, string Name);

public record ProductResponse(
    int Id,
    string Sku,
    string Name,
    string? Description,
    decimal Price,
    int Stock,
    bool InStock,
    CategoryRef Category,
    bool IsActive,
    DateTime CreatedAtUtc,
    DateTime UpdatedAtUtc);
