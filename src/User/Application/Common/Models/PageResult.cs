namespace ShoppingWeb.Users.Application.Common.Models;

public record PageResult<T>(
    List<T> Items,
    int TotalCount,
    int PageNumber,
    int PageSize
);
