using Microsoft.EntityFrameworkCore;
using Mizan.Application.Interfaces;
using Mizan.Contracts.Mcp;
using Mizan.Domain.Entities;

namespace Mizan.Application.OAuth;

/// <summary>Signs a person in to one of Mizan's own apps without a browser, and out of all of them.</summary>
public class FirstPartyApps
{
    private readonly IMizanDbContext _context;
    private readonly IOAuthSettings _settings;
    private readonly OAuthClientResolver _clients;

    public FirstPartyApps(IMizanDbContext context, IOAuthSettings settings, OAuthClientResolver clients)
    {
        _context = context;
        _settings = settings;
        _clients = clients;
    }

    public void EnsureOurs(string? clientId)
    {
        if (_settings.FirstPartyClients.All(c => c.ClientId != clientId))
            throw new OAuthException("unauthorized_client", "Only Mizan's own apps may sign in this way.");
    }

    /// <summary>The same tokens as the browser sign-in gives. Saves, with whatever the caller has staged.</summary>
    public async Task<OAuthTokenResponse> SignInAsync(string? clientId, Guid userId, CancellationToken cancellationToken)
    {
        EnsureOurs(clientId);
        var client = (await _clients.ResolveAsync(clientId, cancellationToken))!;
        var now = DateTime.UtcNow;
        var grant = await OAuthGrants.SetAsync(
            _context, userId, client.Id, [McpScopes.Full], OAuthGrant.HouseholdsAll, [], now, cancellationToken);
        var issued = OAuthTokens.Issue(
            _context, await _settings.GetLifetimesAsync(cancellationToken), grant.Id, Guid.CreateVersion7(), OAuthToken.AudienceApi, now);
        await _context.SaveChangesAsync(cancellationToken);
        return OAuthTokenResponse.For(issued, grant);
    }

    /// <summary>What revoking browser sessions is to the website: every phone has to sign in again.</summary>
    public Task SignOutEverywhereAsync(Guid userId, CancellationToken cancellationToken)
    {
        var ours = _settings.FirstPartyClients.Select(c => c.ClientId).ToList();
        var now = DateTime.UtcNow;
        return _context.OAuthTokens
            .Where(t => t.Grant.UserId == userId && ours.Contains(t.Grant.Client.ClientId) && t.RevokedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.RevokedAt, now), cancellationToken);
    }
}
