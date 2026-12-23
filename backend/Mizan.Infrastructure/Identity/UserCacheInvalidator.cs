using Microsoft.Extensions.Caching.Hybrid;
using Mizan.Application.Common;
using Mizan.Application.Interfaces;

namespace Mizan.Infrastructure.Identity;

public class UserCacheInvalidator : IUserCacheInvalidator
{
    private readonly HybridCache _cache;

    public UserCacheInvalidator(HybridCache cache) => _cache = cache;

    /// <summary>
    /// Removes the status entry by its key as well as by tag. The key reaches the shared Redis entry from any
    /// process, such as the <c>--create-admin</c> command, which shares no in-process cache with the API (#237).
    /// </summary>
    public async Task InvalidateAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        await _cache.RemoveAsync(Services.UserStatusService.CacheKey(userId), cancellationToken);
        await _cache.RemoveByTagAsync(
            [CacheTags.UserStatus(userId), CacheTags.UserZone(userId), CacheTags.PriceRegion(userId)],
            cancellationToken);
    }
}
