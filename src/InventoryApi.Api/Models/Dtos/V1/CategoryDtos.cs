namespace InventoryApi.Api.Models.Dtos.V1;

public record CategoryResponse(int Id, string Name);

public record CreateCategoryRequest(string Name);
