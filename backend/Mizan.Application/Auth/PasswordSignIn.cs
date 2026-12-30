using Microsoft.EntityFrameworkCore;
using Mizan.Application.Exceptions;
using Mizan.Application.Interfaces;
using Mizan.Domain.Entities;

namespace Mizan.Application.Auth;

/// <summary>Who may sign in, and with which password: one set of rules for the website, our apps and the Mini App.</summary>
public class PasswordSignIn
{
    private const int MaxFailedAttempts = 5;
    private static readonly TimeSpan LockoutDuration = TimeSpan.FromMinutes(15);

    private readonly IMizanDbContext _context;
    private readonly IPasswordHasher _passwordHasher;
    private readonly IEmailQueue _emails;

    public PasswordSignIn(IMizanDbContext context, IPasswordHasher passwordHasher, IEmailQueue emails)
    {
        _context = context;
        _passwordHasher = passwordHasher;
        _emails = emails;
    }

    /// <summary>The account this email and password open. Counts a wrong password, and locks the account after too many.</summary>
    public async Task<User> CheckAsync(string emailAddress, string password, CancellationToken cancellationToken)
    {
        var email = AuthEmailAddress.Normalize(emailAddress);
        var user = await _context.Users.Include(u => u.RoleGrants).FirstOrDefaultAsync(u => u.Email == email, cancellationToken);

        if (user is null || user.PasswordHash is null)
        {
            throw new InvalidCredentialsException();
        }

        EnsureNotLocked(user);

        if (!_passwordHasher.Verify(user.PasswordHash, password, out var needsRehash))
        {
            user.AccessFailedCount++;
            if (user.AccessFailedCount >= MaxFailedAttempts)
            {
                user.LockoutEnd = DateTime.UtcNow.Add(LockoutDuration);
                user.AccessFailedCount = 0;
            }
            user.UpdatedAt = DateTime.UtcNow;
            await _context.SaveChangesAsync(cancellationToken);
            throw new InvalidCredentialsException();
        }

        EnsureInGoodStanding(user);

        if (needsRehash)
        {
            user.PasswordHash = _passwordHasher.Hash(password);
        }

        if (needsRehash || user.AccessFailedCount != 0 || user.LockoutEnd is not null)
        {
            user.AccessFailedCount = 0;
            user.LockoutEnd = null;
            user.UpdatedAt = DateTime.UtcNow;
            await _context.SaveChangesAsync(cancellationToken);
        }

        return user;
    }

    /// <summary>Tells the owner by email. The caller saves.</summary>
    public Task AnnounceAsync(User user, string? ipAddress, string? userAgent, CancellationToken cancellationToken) =>
        AuthEmailDelivery.QueueAsync(
            _emails,
            AuthEmails.SignInNotification(user.Email, user.Name, ipAddress, userAgent),
            user.Id,
            // The IP is part of the key: a sign-in from a new place is worth
            // telling someone about, a refresh from the same one is not.
            $"signin:{ipAddress}",
            cancellationToken);

    public static void EnsureNotLocked(User user)
    {
        if (user.LockoutEnd is { } until && until > DateTime.UtcNow)
        {
            throw new AccountLockedException(until);
        }
    }

    /// <summary>Asked only of someone who has proved who they are: the answer says something about the account.</summary>
    public static void EnsureInGoodStanding(User user)
    {
        if (user.Banned && (user.BanExpires is null || user.BanExpires > DateTime.UtcNow))
        {
            throw new ForbiddenAccessException(user.BanReason ?? "This account is suspended.");
        }

        if (!user.EmailVerified)
        {
            throw new EmailNotVerifiedException();
        }
    }
}
