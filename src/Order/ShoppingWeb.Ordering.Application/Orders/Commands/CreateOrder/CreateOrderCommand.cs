using MediatR;
using System;
using System.Collections.Generic;
using System.Text;

namespace ShoppingWeb.Ordering.Application.Orders.Commands.CreateOrder;

public record CreateOrderCommand : IRequest<bool>;
