using FluentValidation;
using MediatR;
using Mizan.Application.Interfaces;

namespace Mizan.Application.Auth;

public record LoginCommand(string Email, string Password, string? IpAddress, string? UserAgent)
    : IRequest<LoginResult>, IRedactedAudit
{
    // The audit log keeps that a sign-in happened, never the password.
    object IRedactedAudit.AuditDetails => new { Email, IpAddress, UserAgent };
}

/// <summary>The session token belongs in a cookie; the controller sets it.</summary>
public record LoginResult(string SessionToken, AuthUserDto User);

public class LoginCommandValidator : AbstractValidator<LoginCommand>
{
    public LoginCommandValidator()
    {
        RuleFor(x => x.Email).NotEmpty().MaximumLength(255);
        RuleFor(x => x.Password).NotEmpty().MaximumLength(256);
    }
}

public class LoginCommandHandler : IRequestHandler<LoginCommand, LoginResult>
{
    private readonly IMizanDbContext _context;
    private readonly PasswordSignIn _passwords;
    private readonly ISessionService _sessions;

    public LoginCommandHandler(IMizanDbContext context, PasswordSignIn passwords, ISessionService sessions)
    {
        _context = context;
        _passwords = passwords;
        _sessions = sessions;
    }

    public async Task<LoginResult> Handle(LoginCommand request, CancellationToken cancellationToken)
    {
        var user = await _passwords.CheckAsync(request.Email, request.Password, cancellationToken);
        var token = await _sessions.CreateAsync(user.Id, request.IpAddress, request.UserAgent, cancellationToken);
        await _passwords.AnnounceAsync(user, request.IpAddress, request.UserAgent, cancellationToken);
        await _context.SaveChangesAsync(cancellationToken);

        return new LoginResult(token, AuthUserMapper.ToDto(user));
    }
}
