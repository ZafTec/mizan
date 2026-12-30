using Microsoft.EntityFrameworkCore;
using Mizan.Application.Interfaces;
using Mizan.Domain.Entities;

namespace Mizan.Application.OAuth;

internal static class OAuthGrants
{
    /// <summary>
    /// Stages what a person lets a client do. A person has one live grant per client, so connecting
    /// again changes it. The caller saves.
    /// </summary>
    public static async Task<OAuthGrant> SetAsync(
        IMizanDbContext context, Guid userId, Guid clientRowId, List<string> scopes, string householdMode,
        List<Guid> householdIds, DateTime now, CancellationToken cancellationToken)
    {
        var grant = await context.OAuthGrants
            .FirstOrDefaultAsync(g => g.UserId == userId && g.ClientId == clientRowId && g.RevokedAt == null, cancellationToken);
        if (grant is null)
        {
            grant = new OAuthGrant { Id = Guid.CreateVersion7(), UserId = userId, ClientId = clientRowId, CreatedAt = now };
            context.OAuthGrants.Add(grant);
        }

        grant.Scopes = scopes;
        grant.HouseholdMode = householdMode;
        grant.HouseholdIds = householdIds;
        grant.UpdatedAt = now;
        return grant;
    }
}
