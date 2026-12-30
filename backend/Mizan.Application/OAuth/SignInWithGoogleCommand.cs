using MediatR;
using Mizan.Application.Auth;
using Mizan.Application.Exceptions;
using Mizan.Application.Interfaces;
using Mizan.Contracts.Mcp;
using Mizan.Domain.Entities;

namespace Mizan.Application.OAuth;

/// <summary>
/// The token endpoint's JWT bearer grant (RFC 7523), open to our own apps only: a Google ID token in, the
/// same tokens as the browser sign-in out, with no page in between. The ID token's nonce is the S256
/// challenge of <paramref name="CodeVerifier"/>, so a token that leaks is no use without the app that asked for it.
/// </summary>
public record SignInWithGoogleCommand(string? ClientId, string? IdToken, string? CodeVerifier, string? TimeZoneId)
    : IRequest<OAuthTokenResponse>, IRedactedAudit
{
    public const string GrantType = "urn:ietf:params:oauth:grant-type:jwt-bearer";

    object IRedactedAudit.AuditDetails => new { ClientId, TimeZoneId };
}

public class SignInWithGoogleCommandHandler : IRequestHandler<SignInWithGoogleCommand, OAuthTokenResponse>
{
    private readonly IMizanDbContext _context;
    private readonly IOAuthSettings _settings;
    private readonly OAuthClientResolver _clients;
    private readonly IGoogleSignIn _google;
    private readonly ExternalAccounts _accounts;

    public SignInWithGoogleCommandHandler(
        IMizanDbContext context, IOAuthSettings settings, OAuthClientResolver clients, IGoogleSignIn google, ExternalAccounts accounts)
    {
        _context = context;
        _settings = settings;
        _clients = clients;
        _google = google;
        _accounts = accounts;
    }

    public async Task<OAuthTokenResponse> Handle(SignInWithGoogleCommand command, CancellationToken cancellationToken)
    {
        if (_settings.FirstPartyClients.All(c => c.ClientId != command.ClientId))
            throw new OAuthException("unauthorized_client", "Only Mizan's own apps may sign in this way.");
        if (string.IsNullOrWhiteSpace(command.IdToken) || command.CodeVerifier is null || !Pkce.IsVerifier(command.CodeVerifier))
            throw new OAuthException("invalid_request", "assertion and code_verifier are required.");

        var person = await _google.VerifyAsync(command.IdToken, Pkce.Challenge(command.CodeVerifier), cancellationToken);
        if (person is not { EmailVerified: true })
            throw new OAuthException("invalid_grant", "Google did not confirm this sign-in. Try again.");

        Guid userId;
        try
        {
            userId = await _accounts.SignInAsync(
                new ExternalAccount("google", person.Subject, person.Email, person.Name, person.Picture, command.TimeZoneId),
                mayJoinByEmail: person.GoogleRunsMailbox,
                cancellationToken);
        }
        catch (ForbiddenAccessException ex)
        {
            throw new OAuthException("access_denied", ex.Message, 403);
        }

        var client = (await _clients.ResolveAsync(command.ClientId, cancellationToken))!;
        var now = DateTime.UtcNow;
        var grant = await OAuthGrants.SetAsync(
            _context, userId, client.Id, [McpScopes.Full], OAuthGrant.HouseholdsAll, [], now, cancellationToken);
        var issued = OAuthTokens.Issue(
            _context, await _settings.GetLifetimesAsync(cancellationToken), grant.Id, Guid.CreateVersion7(), OAuthToken.AudienceApi, now);
        await _context.SaveChangesAsync(cancellationToken);
        return OAuthTokenResponse.For(issued, grant);
    }
}
