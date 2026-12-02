using MediatR;
using SharedContracts;

namespace ShoppingWeb.Ordering.Application.Orders.Commands.CreateOrder;

public record CreateOrderCommand(
    Guid UserId,
    PaymentMethod PaymentMethod = PaymentMethod.CreditCard,
    List<Guid>? SelectedProductIds = null
) : IRequest<Result<Guid>>;
