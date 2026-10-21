using MediatR;

namespace ShoppingWeb.Users.Application.Users.Commands.DeleteUser;

public record DeleteUserCommand(Guid Id) : IRequest<bool>;
