using FluentValidation;
using InventoryApi.Api.Data;
using InventoryApi.Api.Models.Dtos.V1;
using Microsoft.EntityFrameworkCore;

namespace InventoryApi.Api.Validators;

// PATCH only validates the fields the caller actually sent - leaving a field out means "don't
// change it", not "set it to empty".
public class PatchProductRequestValidator : AbstractValidator<PatchProductRequest>
{
    public PatchProductRequestValidator(AppDbContext db)
    {
        When(x => x.Name is not null, () =>
            RuleFor(x => x.Name).NotEmpty().MaximumLength(200));

        When(x => x.Description is not null, () =>
            RuleFor(x => x.Description).MaximumLength(1000));

        When(x => x.Price is not null, () =>
            RuleFor(x => x.Price!.Value).GreaterThan(0).WithMessage("Price must be greater than zero."));

        When(x => x.StockQuantity is not null, () =>
            RuleFor(x => x.StockQuantity!.Value).GreaterThanOrEqualTo(0).WithMessage("Stock quantity cannot be negative."));

        When(x => x.CategoryId is not null, () =>
            RuleFor(x => x.CategoryId!.Value)
                .MustAsync(async (categoryId, cancellationToken) => await db.Categories.AnyAsync(c => c.Id == categoryId, cancellationToken))
                .WithMessage("No category exists with this ID."));
    }
}
