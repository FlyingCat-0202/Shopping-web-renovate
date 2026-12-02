using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using ShoppingWeb.Users.Application.Common.DTOs;
using ShoppingWeb.Users.Application.Common.Models;
using ShoppingWeb.Users.Infrastructure;

namespace ShoppingWeb.Users.Application.Users.Queries.GetUsers;

public class GetUsersHandler(
    UserDbContext dbContext,
    ILogger<GetUsersHandler> logger
) : IRequestHandler<GetUsersQuery, PageResult<UserDto>>
{
    public async Task<PageResult<UserDto>> Handle(GetUsersQuery request, CancellationToken cancellationToken)
    {
        try
        {
            var pageNumber = request.PageNumber <= 0 ? 1 : request.PageNumber;
            var pageSize = request.PageSize <= 0 ? 10 : request.PageSize;

            var totalCount = await dbContext.Users.CountAsync(cancellationToken);

            var items = await dbContext.Users
                .AsNoTracking()
                .OrderByDescending(u => u.CreatedAt)
                .Skip((pageNumber - 1) * pageSize)
                .Take(pageSize)
                .Select(u => new UserDto(
                    u.Id,
                    u.Username,
                    u.Email,
                    u.Nickname,
                    u.PhoneNumber,
                    u.AvatarUrl,
                    u.CreatedAt,
                    u.UpdatedAt,
                    u.Addresses,
                    u.Role
                ))
                .ToListAsync(cancellationToken);

            return new PageResult<UserDto>(items, totalCount, pageNumber, pageSize);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error retrieving paged users.");
            return new PageResult<UserDto>([], 0, request.PageNumber, request.PageSize);
        }
    }
}
