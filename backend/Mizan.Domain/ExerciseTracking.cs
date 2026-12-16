namespace Mizan.Domain;

/// <summary>
/// How a set of an exercise is recorded, so the log asks only for what that exercise has:
/// a weight and reps, reps alone, a time, or a distance with its time.
/// </summary>
public static class ExerciseTracking
{
    public const string WeightReps = "WeightReps";
    public const string Reps = "Reps";
    public const string Time = "Time";
    public const string Distance = "Distance";

    public static readonly IReadOnlyList<string> All = [WeightReps, Reps, Time, Distance];

    /// <summary>Equipment that adds no load, so a set of it is counted in reps alone.</summary>
    public static bool IsBodyweight(string? equipment) =>
        string.IsNullOrWhiteSpace(equipment)
        || equipment.Equals("Bodyweight", StringComparison.OrdinalIgnoreCase)
        || equipment.Equals("None", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// The way an exercise is tracked. A template's target type wins: a time target is a timed set,
    /// a distance target a distance. Otherwise the category decides for cardio, stretches and balance
    /// work, and the equipment for strength work: loaded equipment takes a weight, bodyweight does not.
    /// A strength exercise with no equipment recorded takes a weight, because most such rows are lifts.
    /// </summary>
    public static string For(string? category, string? equipment, string? targetType = null, string? name = null)
    {
        if (string.Equals(targetType, "Time", StringComparison.OrdinalIgnoreCase)) return Time;
        if (string.Equals(targetType, "Distance", StringComparison.OrdinalIgnoreCase)) return Distance;
        if (string.Equals(targetType, "Reps", StringComparison.OrdinalIgnoreCase)) return ForReps(category, equipment);
        // A hold has no reps: a plank, a wall sit, a dead hang is held for a time.
        if (IsHold(name) && IsBodyweight(equipment)) return Time;
        if (string.Equals(category, "Cardio", StringComparison.OrdinalIgnoreCase)) return Distance;
        if (string.Equals(category, "Flexibility", StringComparison.OrdinalIgnoreCase)
            || string.Equals(category, "Balance", StringComparison.OrdinalIgnoreCase))
            return Time;
        return ForReps(category, equipment);
    }

    /// <summary>Reps with a weight for loaded work, reps alone for bodyweight work.</summary>
    private static string ForReps(string? category, string? equipment)
    {
        if (string.Equals(category, "Bodyweight", StringComparison.OrdinalIgnoreCase)) return Reps;
        if (string.IsNullOrWhiteSpace(equipment)) return WeightReps;
        return IsBodyweight(equipment) ? Reps : WeightReps;
    }

    private static readonly string[] HoldWords = ["plank", "hold", "wall sit", "dead hang", "l-sit"];

    private static bool IsHold(string? name) =>
        name is not null && HoldWords.Any(word => name.Contains(word, StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// The way a logged exercise was tracked, read from its sets first: a set with a weight means
    /// weight and reps, a distance means distance, a time with no reps means time.
    /// </summary>
    public static string ForLogged(string? category, string? equipment, IEnumerable<(decimal? WeightKg, int? Reps, int? DurationSeconds, decimal? DistanceMeters)> sets, string? name = null)
    {
        var list = sets.ToList();
        if (list.Count == 0) return For(category, equipment, null, name);
        if (list.Any(s => s.WeightKg > 0)) return WeightReps;
        if (list.Any(s => s.DistanceMeters > 0)) return Distance;
        if (list.Count > 0 && list.Any(s => s.DurationSeconds > 0) && !list.Any(s => s.Reps > 0)) return Time;
        return For(category, equipment, null, name);
    }
}

/// <summary>How long a session ran, from its start and finish times.</summary>
public static class WorkoutDuration
{
    /// <summary>Whole minutes from start to finish, or null when either is missing or the span is not 1 to 1,440 minutes.</summary>
    public static int? Minutes(DateTime? startedAt, DateTime? completedAt)
    {
        if (startedAt is not { } start || completedAt is not { } end) return null;
        var minutes = (int)Math.Round((end - start).TotalMinutes, MidpointRounding.AwayFromZero);
        return minutes is >= 1 and <= 1_440 ? minutes : null;
    }
}

/// <summary>The categories an exercise can have.</summary>
public static class ExerciseCategories
{
    public static readonly IReadOnlyList<string> All = ["Strength", "Cardio", "Flexibility", "Balance"];

    /// <summary>
    /// The stored spelling of a category, or null when it is none of them. "Bodyweight" is not a
    /// category of its own: it is strength work with bodyweight equipment (<see cref="Equipment"/>).
    /// </summary>
    public static string? Normalize(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        var trimmed = value.Trim();
        if (trimmed.Equals("Bodyweight", StringComparison.OrdinalIgnoreCase)) return "Strength";
        return All.FirstOrDefault(c => c.Equals(trimmed, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>The equipment to keep: Bodyweight when the category was given as Bodyweight and no equipment was named.</summary>
    public static string? Equipment(string? category, string? equipment) =>
        string.IsNullOrWhiteSpace(equipment) && string.Equals(category?.Trim(), "Bodyweight", StringComparison.OrdinalIgnoreCase)
            ? "Bodyweight"
            : string.IsNullOrWhiteSpace(equipment) ? null : equipment.Trim();

    public const string Problem = "Category must be Strength, Cardio, Flexibility or Balance (Bodyweight is taken as Strength with bodyweight equipment).";
}

/// <summary>What a template exercise's sets target.</summary>
public static class TemplateTargets
{
    public static readonly IReadOnlyList<string> All = ["Reps", "Time", "Distance"];

    /// <summary>The stored spelling, or null when it is none of them.</summary>
    public static string? Normalize(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : All.FirstOrDefault(t => t.Equals(value.Trim(), StringComparison.OrdinalIgnoreCase));
}

/// <summary>Which session of a program comes next.</summary>
public static class ProgramRotation
{
    /// <summary>
    /// The session after the one logged last, by session order, wrapping to the first; the first
    /// session when none of the program has been logged.
    /// </summary>
    public static Guid? Next(IReadOnlyList<(Guid Id, int SessionOrder)> sessions, Guid? lastLogged)
    {
        if (sessions.Count == 0) return null;
        var ordered = sessions.OrderBy(s => s.SessionOrder).ThenBy(s => s.Id).ToList();
        var index = lastLogged is { } last ? ordered.FindIndex(s => s.Id == last) : -1;
        return ordered[(index + 1) % ordered.Count].Id;
    }
}
