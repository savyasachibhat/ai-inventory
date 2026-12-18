using FluentValidation;
using InventoryApi.Api.Data;
using InventoryApi.Api.Models.Dtos.V1;
using Microsoft.EntityFrameworkCore;

namespace InventoryApi.Api.Validators;

public class UpdateProductRequestValidator : AbstractValidator<UpdateProductRequest>
{
    public UpdateProductRequestValidator(AppDbContext db)
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Description).MaximumLength(1000);
        RuleFor(x => x.Price).GreaterThan(0).WithMessage("Price must be greater than zero.");
        RuleFor(x => x.StockQuantity).GreaterThanOrEqualTo(0).WithMessage("Stock quantity cannot be negative.");

        RuleFor(x => x.CategoryId)
            .MustAsync(async (categoryId, cancellationToken) => await db.Categories.AnyAsync(c => c.Id == categoryId, cancellationToken))
            .WithMessage("No category exists with this ID.");
    }
}
