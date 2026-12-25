namespace Mizan.Domain.Entities;

/// <summary>
/// The account. Owned by this backend end to end since v2 - see
/// docs/ARCHITECTURE.md#identity. PasswordHash is null for accounts that only ever signed
/// in through Google or GitHub.
/// </summary>
public class User : ISlugged
{
    public Guid Id { get; set; }

    /// <summary>Names the record in page addresses and links (#279). Set when first saved; kept on rename.</summary>
    public string Slug { get; set; } = string.Empty;

    string? ISlugged.SlugSource => Name;
    string ISlugged.SlugKind => "member";

    public string Email { get; set; } = string.Empty;
    public bool EmailVerified { get; set; }
    public string? Name { get; set; }
    public string? Image { get; set; }

    /// <summary>
    /// IANA zone id, e.g. "Africa/Addis_Ababa". Null means we have never been
    /// told, and the user is treated as UTC until they say otherwise.
    ///
    /// This is what a "day" means for streaks and daily totals. Without it a
    /// user three hours east of UTC has their late-night logs recorded against
    /// the previous day, and their streak never advances.
    /// </summary>
    public string? TimeZoneId { get; set; }

    /// <summary>The <see cref="PriceRegion"/> whose prices the person sees. Null means the default region.</summary>
    public string? PriceRegionCode { get; set; }
    /// <summary>What the person means to drink a day, in ml. Null means the default (<see cref="Nutrition.Hydration.DefaultTargetMl"/>).</summary>
    public int? WaterTargetMl { get; set; }
    public string? PasswordHash { get; set; }
    public int AccessFailedCount { get; set; }
    public DateTime? LockoutEnd { get; set; }
    public string ThemePreference { get; set; } = "system";
    public bool CompactMode { get; set; }
    public bool ReduceAnimations { get; set; }

    /// <summary>
    /// Whether notifications also go to the linked Telegram chat. Off until the
    /// person turns it on: linking the bot alone starts no messages, and
    /// unlinking turns it off again (docs/TELEGRAM.md#notifications-in-telegram).
    /// </summary>
    public bool NotifyByTelegram { get; set; }

    /// <summary>
    /// Quiet hours on the person's own clock: Telegram, push and email wait until they end. Both null,
    /// or equal, means none (docs/ARCHITECTURE.md#notifications).
    /// </summary>
    public TimeOnly? QuietHoursStart { get; set; }
    public TimeOnly? QuietHoursEnd { get; set; }
    /// <summary>The highest role in <see cref="Roles"/>. Set it through <see cref="SetRoles"/>.</summary>
    public string Role { get; set; } = "user";

    /// <summary>The roles held beyond "user" (#211). Set them through <see cref="SetRoles"/>.</summary>
    public List<UserRoleGrant> RoleGrants { get; set; } = [];

    /// <summary>Every role the account holds, highest first. Load <see cref="RoleGrants"/> to see more than <see cref="Role"/>.</summary>
    public IReadOnlyList<string> Roles =>
        Mizan.Domain.Users.AccountRoles.Normalize([.. RoleGrants.Select(g => g.Role), Role]);

    /// <summary>Replaces the account's roles and keeps <see cref="Role"/> the highest of them. Load <see cref="RoleGrants"/> first.</summary>
    public void SetRoles(IEnumerable<string> roles)
    {
        var set = Mizan.Domain.Users.AccountRoles.Normalize(roles);
        RoleGrants.RemoveAll(g => !set.Contains(g.Role));
        foreach (var role in set.Where(r => r != Mizan.Domain.Users.AccountRoles.User && RoleGrants.All(g => g.Role != r)))
            RoleGrants.Add(new UserRoleGrant { UserId = Id, Role = role, User = this });
        Role = set[0];
    }
    public bool Banned { get; set; } = false;
    public string? BanReason { get; set; }
    public DateTime? BanExpires { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }

    // Business navigation properties (backend-owned tables)
    public virtual ICollection<HouseholdMember> HouseholdMemberships { get; set; } = new List<HouseholdMember>();
    public virtual ICollection<Recipe> Recipes { get; set; } = new List<Recipe>();
    public virtual ICollection<FoodDiaryEntry> FoodDiaryEntries { get; set; } = new List<FoodDiaryEntry>();
    public virtual ICollection<Workout> Workouts { get; set; } = new List<Workout>();
    public virtual ICollection<UserGoal> Goals { get; set; } = new List<UserGoal>();
    public virtual ICollection<UserAchievement> Achievements { get; set; } = new List<UserAchievement>();
    public virtual ICollection<Streak> Streaks { get; set; } = new List<Streak>();
    public virtual ICollection<TrainerClientRelationship> TrainerRelationships { get; set; } = new List<TrainerClientRelationship>();
    public virtual ICollection<TrainerClientRelationship> ClientRelationships { get; set; } = new List<TrainerClientRelationship>();

    public virtual ICollection<UserSession> Sessions { get; set; } = new List<UserSession>();
    public virtual ICollection<UserToken> Tokens { get; set; } = new List<UserToken>();
    public virtual ICollection<ExternalLogin> ExternalLogins { get; set; } = new List<ExternalLogin>();
}
