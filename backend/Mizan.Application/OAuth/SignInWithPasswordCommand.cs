using MediatR;
using Mizan.Application.Auth;
using Mizan.Application.Exceptions;
using Mizan.Application.Interfaces;
using Mizan.Domain.Entities;

namespace Mizan.Application.OAuth;

/// <summary>
/// An email and password in, an app's tokens out, for our own apps only. It is not a grant of the token
/// endpoint: OAuth 2.1 has no password grant, and guesses must meet the website's stricter rate limit.
/// </summary>
public record SignInWithPasswordCommand(string? ClientId, string? Email, string? Password, string? IpAddress, string? UserAgent)
    : IRequest<OAuthTokenResponse>, IRedactedAudit
{
    object IRedactedAudit.AuditDetails => new { ClientId, Email, IpAddress, UserAgent };
}

public class SignInWithPasswordCommandHandler : IRequestHandler<SignInWithPasswordCommand, OAuthTokenResponse>
{
    private readonly FirstPartyApps _apps;
    private readonly PasswordSignIn _passwords;

    public SignInWithPasswordCommandHandler(FirstPartyApps apps, PasswordSignIn passwords)
    {
        _apps = apps;
        _passwords = passwords;
    }

    public async Task<OAuthTokenResponse> Handle(SignInWithPasswordCommand command, CancellationToken cancellationToken)
    {
        _apps.EnsureOurs(command.ClientId);
        if (string.IsNullOrWhiteSpace(command.Email) || command.Email.Length > 255
            || string.IsNullOrEmpty(command.Password) || command.Password.Length > 256)
            throw new OAuthException("invalid_request", "Enter your email and password.");

        User user;
        try
        {
            user = await _passwords.CheckAsync(command.Email, command.Password, cancellationToken);
        }
        catch (InvalidCredentialsException ex)
        {
            throw new OAuthException("invalid_grant", ex.Message);
        }
        catch (EmailNotVerifiedException ex)
        {
            throw new OAuthException("email_not_verified", ex.Message, 403);
        }
        catch (AccountLockedException ex)
        {
            throw new OAuthException("account_locked", ex.Message, 429);
        }
        catch (ForbiddenAccessException ex)
        {
            throw new OAuthException("access_denied", ex.Message, 403);
        }

        await _passwords.AnnounceAsync(user, command.IpAddress, command.UserAgent, cancellationToken);
        return await _apps.SignInAsync(command.ClientId, user.Id, cancellationToken);
    }
}
