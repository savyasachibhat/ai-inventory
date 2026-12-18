namespace InventoryApi.Api.Common.Exceptions;

public class NotFoundException(string message) : Exception(message);
