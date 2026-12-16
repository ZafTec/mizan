namespace Mizan.Application.Interfaces;

public record UserAccessStatus(bool Exists, bool EmailVerified, bool IsBanned, string Role = "user", IReadOnlyList<string>? Roles = null)
{
    public bool IsAllowed => Exists && EmailVerified && !IsBanned;

    /// <summary>Every role the account holds, highest first (#211).</summary>
    public IReadOnlyList<string> RoleSet => Mizan.Domain.Users.AccountRoles.Normalize([.. Roles ?? [], Role]);
}

public interface IUserStatusService
{
    Task<UserAccessStatus> GetStatusAsync(Guid userId, CancellationToken cancellationToken = default);
}
