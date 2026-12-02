using Microsoft.Extensions.Caching.Distributed;

namespace ShoppingWeb.Ordering.Application.Common;

internal static class OrderCache
{
    private const string AllVersionKey = "orders:all:version";

    private static readonly DistributedCacheEntryOptions VersionOptions = new()
    {
        AbsoluteExpirationRelativeToNow = TimeSpan.FromDays(7)
    };

    public static string OrderByIdKey(Guid orderId) => $"orders:{orderId}";

    public static async Task<string> GetAllPageKeyAsync(
        IDistributedCache cache,
        int pageNumber,
        int pageSize,
        CancellationToken cancellationToken)
    {
        var version = await cache.GetStringAsync(AllVersionKey, cancellationToken) ?? "0";
        return $"orders:v:{version}:page:{pageNumber}:size:{pageSize}";
    }

    public static async Task<string> GetUserPageKeyAsync(
        IDistributedCache cache,
        Guid userId,
        int pageNumber,
        int pageSize,
        CancellationToken cancellationToken)
    {
        var version = await cache.GetStringAsync(UserVersionKey(userId), cancellationToken) ?? "0";
        return $"orders:user:{userId}:v:{version}:page:{pageNumber}:size:{pageSize}";
    }

    public static async Task InvalidateAsync(
        IDistributedCache cache,
        Guid? orderId,
        Guid? userId,
        CancellationToken cancellationToken)
    {
        var stamp = Guid.NewGuid().ToString("N");

        if (orderId.HasValue)
        {
            await cache.RemoveAsync(OrderByIdKey(orderId.Value), cancellationToken);
        }

        await cache.SetStringAsync(AllVersionKey, stamp, VersionOptions, cancellationToken);

        if (userId.HasValue && userId.Value != Guid.Empty)
        {
            await cache.SetStringAsync(UserVersionKey(userId.Value), stamp, VersionOptions, cancellationToken);
        }
    }

    private static string UserVersionKey(Guid userId) => $"orders:user:{userId}:version";
}
