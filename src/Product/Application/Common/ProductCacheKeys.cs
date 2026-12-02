using Microsoft.Extensions.Caching.Distributed;

namespace ShoppingWeb.Product.Application.Common;

internal static class ProductCacheKeys
{
    public const string VersionKey = "products:version";

    internal static readonly DistributedCacheEntryOptions VersionCacheOptions = new()
    {
        AbsoluteExpirationRelativeToNow = TimeSpan.FromHours(24)
    };

    public static string ByIdKey(Guid id) => $"products:{id}";

    public static string PageKey(string version, int pageNumber, int pageSize) =>
        $"products:v:{version}:page:{pageNumber}:size:{pageSize}";

    public static Task InvalidatePagesAsync(IDistributedCache cache, CancellationToken cancellationToken) =>
        cache.SetStringAsync(VersionKey, Guid.NewGuid().ToString("N"), VersionCacheOptions, cancellationToken);
}
