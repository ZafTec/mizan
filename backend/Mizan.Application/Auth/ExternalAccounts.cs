using Microsoft.EntityFrameworkCore;
using Mizan.Application.Exceptions;
using Mizan.Application.Interfaces;
using Mizan.Domain.Entities;
using Mizan.Domain.Streaks;

namespace Mizan.Application.Auth;

/// <summary>A person as Google or GitHub vouches for them.</summary>
public sealed record ExternalAccount(
    string Provider, string ProviderKey, string Email, string? Name, string? Image, string? TimeZoneId);

/// <summary>
/// Whose account a provider's sign-in opens: the one linked to it, the one with the same email, or a new
/// one. The website and our own apps share these rules and differ in what they hand out afterwards.
/// </summary>
public sealed class ExternalAccounts
{
    private readonly IMizanDbContext _context;
    private readonly IUserCacheInvalidator _cache;

    public ExternalAccounts(IMizanDbContext context, IUserCacheInvalidator cache)
    {
        _context = context;
        _cache = cache;
    }

    /// <param name="account">What the provider said, already verified.</param>
    /// <param name="mayJoinByEmail">Whether the email alone is enough to open an account that is not linked yet.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    public async Task<Guid> SignInAsync(ExternalAccount account, bool mayJoinByEmail, CancellationToken cancellationToken)
    {
        var email = AuthEmailAddress.Normalize(account.Email);
        var now = DateTime.UtcNow;

        var link = await _context.ExternalLogins
            .FirstOrDefaultAsync(
                l => l.Provider == account.Provider && l.ProviderKey == account.ProviderKey,
                cancellationToken);

        User user;
        if (link is not null)
        {
            user = await _context.Users.FirstAsync(u => u.Id == link.UserId, cancellationToken);
        }
        else
        {
            var existing = await _context.Users.FirstOrDefaultAsync(u => u.Email == email, cancellationToken);
            if (existing is not null && !mayJoinByEmail)
            {
                throw new ForbiddenAccessException(
                    "This email already has a Mizan account. Sign in with your email and password.");
            }

            // Linking on a matching email is only safe because the provider
            // asserts the address and both providers we accept verify it.
            user = existing ?? CreateUser(email, account.Name, account.Image, account.TimeZoneId, now);
            _context.ExternalLogins.Add(new ExternalLogin
            {
                Id = Guid.CreateVersion7(),
                UserId = user.Id,
                Provider = account.Provider,
                ProviderKey = account.ProviderKey,
                CreatedAt = now,
            });
        }

        if (user.Banned && (user.BanExpires is null || user.BanExpires > now))
        {
            throw new ForbiddenAccessException(user.BanReason ?? "This account is suspended.");
        }

        if (!user.EmailVerified)
        {
            // Whoever set this password never showed that the mailbox is theirs. The person who did can set one by email.
            user.PasswordHash = null;
            user.EmailVerified = true;
            user.UpdatedAt = now;
        }

        if (user.Image is null && account.Image is not null)
        {
            user.Image = account.Image;
            user.UpdatedAt = now;
        }

        await _context.SaveChangesAsync(cancellationToken);
        await _cache.InvalidateAsync(user.Id, cancellationToken);

        return user.Id;
    }

    private User CreateUser(string email, string? name, string? image, string? timeZoneId, DateTime now)
    {
        var user = new User
        {
            Id = Guid.CreateVersion7(),
            Email = email,
            Name = string.IsNullOrWhiteSpace(name) ? null : name.Trim(),
            Image = image,
            // The browser's zone is a hint, kept only when the server knows it, as at registration.
            TimeZoneId = StreakClock.IsKnownZone(timeZoneId) ? timeZoneId : null,
            EmailVerified = true,
            Role = "user",
            CreatedAt = now,
            UpdatedAt = now,
        };
        _context.Users.Add(user);
        return user;
    }
}
