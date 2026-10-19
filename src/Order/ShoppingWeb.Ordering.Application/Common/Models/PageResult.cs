namespace ShoppingWeb.Ordering.Application.Common.Models;

public record PageResult<T>(
    List<T> Items,
    int PageSize,
    int PageNumber,
    int TotalCount,
    int TotalPage
);
