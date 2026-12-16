namespace Mizan.Domain.Users;

/// <summary>
/// The roles an account can hold (#211). An account holds a set: one person can be a trainer and an
/// administrator. "user" stands alone for an account with no other role. The primary role is the
/// highest one held, for the places that show or rank a single role.
/// </summary>
public static class AccountRoles
{
    public const string User = "user";
    public const string Trainer = "trainer";
    public const string Admin = "admin";

    public static readonly string[] All = [User, Trainer, Admin];

    public static bool IsValid(string? role) => role is not null && All.Contains(role, StringComparer.Ordinal);

    public static int Rank(string role) => role switch
    {
        Admin => 2,
        Trainer => 1,
        _ => 0,
    };

    /// <summary>The valid roles once each, highest first, with "user" only when nothing else is held.</summary>
    public static List<string> Normalize(IEnumerable<string>? roles)
    {
        var set = (roles ?? []).Where(IsValid).Distinct(StringComparer.Ordinal).ToList();
        if (set.Count > 1) set.Remove(User);
        if (set.Count == 0) set.Add(User);
        return set.OrderByDescending(Rank).ToList();
    }

    /// <summary>The highest role in the set.</summary>
    public static string Primary(IEnumerable<string>? roles) => Normalize(roles)[0];
}
