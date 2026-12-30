using MediatR;
using Mizan.Application.Interfaces;

namespace Mizan.Application.Auth;

/// <summary>
/// Completes a Google or GitHub sign-in. Runs after the OAuth handler has
/// verified the provider's response, so everything here is already trusted.
/// </summary>
public record ExternalLoginCommand(
    string Provider,
    string ProviderKey,
    string Email,
    string? Name,
    string? Image,
    string? IpAddress,
    string? UserAgent,
    string? TimeZoneId = null) : IRequest<string>, IRedactedAudit
{
    // ProviderKey is the provider's subject id, not a credential, but it is named like one, so
    // the details are spelled out rather than left to the serializer.
    object IRedactedAudit.AuditDetails => new { Provider, ProviderKey, Email, Name, IpAddress, UserAgent, TimeZoneId };
}

public class ExternalLoginCommandHandler : IRequestHandler<ExternalLoginCommand, string>
{
    private readonly ExternalAccounts _accounts;
    private readonly ISessionService _sessions;

    public ExternalLoginCommandHandler(ExternalAccounts accounts, ISessionService sessions)
    {
        _accounts = accounts;
        _sessions = sessions;
    }

    public async Task<string> Handle(ExternalLoginCommand request, CancellationToken cancellationToken)
    {
        var userId = await _accounts.SignInAsync(
            new ExternalAccount(request.Provider, request.ProviderKey, request.Email, request.Name, request.Image, request.TimeZoneId),
            mayJoinByEmail: true,
            cancellationToken);
        return await _sessions.CreateAsync(userId, request.IpAddress, request.UserAgent, cancellationToken);
    }
}
