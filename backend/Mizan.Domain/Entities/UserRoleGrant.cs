namespace Mizan.Domain.Entities;

/// <summary>
/// One role an account holds beyond "user" (#211). An account with none is a plain user; one with
/// "trainer" and "admin" coaches and administers. <see cref="User.Role"/> keeps the highest.
/// </summary>
public class UserRoleGrant
{
    public Guid UserId { get; set; }
    public string Role { get; set; } = string.Empty;
    public User User { get; set; } = null!;
}
