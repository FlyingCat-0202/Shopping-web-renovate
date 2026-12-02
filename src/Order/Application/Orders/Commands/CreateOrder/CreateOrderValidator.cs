using FluentValidation;

namespace ShoppingWeb.Ordering.Application.Orders.Commands.CreateOrder;

public class CreateOrderValidator : AbstractValidator<CreateOrderCommand>
{
    public CreateOrderValidator()
    {
        RuleFor(x => x.UserId)
            .NotEmpty().WithMessage("User ID is required.");

        RuleFor(x => x.PaymentMethod)
            .IsInEnum().WithMessage("Invalid payment method.");

        RuleFor(x => x.SelectedProductIds)
            .Must(ids => ids is null || (ids.Count > 0 && ids.All(id => id != Guid.Empty)))
            .WithMessage("SelectedProductIds must contain valid product IDs when provided.");
    }
}
