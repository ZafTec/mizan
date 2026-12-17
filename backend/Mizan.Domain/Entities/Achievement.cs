namespace Mizan.Domain.Entities;

public class Achievement : ISlugged
{
    public Guid Id { get; set; }

    /// <summary>Names the record in page addresses and links (#279). Set when first saved; kept on rename.</summary>
    public string Slug { get; set; } = string.Empty;

    string? ISlugged.SlugSource => Name;
    string ISlugged.SlugKind => "achievement";

    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string? IconUrl { get; set; }

    /// <summary>
    /// A branded card rendered once for an achievement without an icon, so a Telegram message has a
    /// picture to send. Cleared when the achievement is renamed; never shown in place of an icon.
    /// </summary>
    public string? CardImageUrl { get; set; }
    public int Points { get; set; }
    public string? Category { get; set; } // nutrition, workout, streak, milestone

    // Criteria for auto-unlock. CriteriaType is a well-known string handled by IAchievementEvaluator.
    // Known values: "meals_logged", "recipes_created", "workouts_logged", "body_measurements_logged",
    //               "goal_progress_logged", "streak_nutrition", "streak_workout", "points_total".
    public string? CriteriaType { get; set; }

    // Inclusive lower bound for unlock (e.g. 7 for a 7-day streak, 100 for 100 meals logged).
    public int Threshold { get; set; }

    // Navigation properties
    public virtual ICollection<UserAchievement> UserAchievements { get; set; } = new List<UserAchievement>();
}
