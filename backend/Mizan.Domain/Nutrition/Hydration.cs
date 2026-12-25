namespace Mizan.Domain.Nutrition;

/// <summary>
/// The rules of the hydration log (#88): how much one drink can be, the day's target, and when a
/// drink also belongs in the meal log. Volumes are whole millilitres. A drink's volume counts in
/// full, whatever the drink is; its nutrition, if any, is the meal log's alone.
/// </summary>
public static class Hydration
{
    public const string Drink = "A drink";
    public const string Water = "Water";

    public const int MinVolumeMl = 1;
    public const int MaxVolumeMl = 5_000;
    public const int MaxNameLength = 120;

    /// <summary>What the web's glasses came to before a target could be set.</summary>
    public const int DefaultTargetMl = 2_000;
    public const int MinTargetMl = 250;
    public const int MaxTargetMl = 10_000;

    public static string? VolumeProblem(int volumeMl) =>
        volumeMl is < MinVolumeMl or > MaxVolumeMl
            ? $"One drink is {MinVolumeMl} to {MaxVolumeMl:#,0} ml."
            : null;

    public static string? TargetProblem(int targetMl) =>
        targetMl is < MinTargetMl or > MaxTargetMl
            ? $"The daily target is {MinTargetMl} to {MaxTargetMl:#,0} ml."
            : null;

    /// <summary>The drink's name on one line, or <see cref="Water"/> when none was given.</summary>
    public static string Name(string? name)
    {
        var single = string.Join(' ', (name ?? string.Empty).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        if (single.Length == 0) return Water;
        return single.Length <= MaxNameLength ? single : single[..MaxNameLength].TrimEnd();
    }

    /// <summary>
    /// Whether a drink carries nutrition worth a row in the meal log. Water, and a drink that comes
    /// to less than one calorie and no macros, belongs in the hydration log alone.
    /// </summary>
    public static bool HasNutrition(decimal? calories, decimal? protein, decimal? carbs, decimal? fat) =>
        calories >= 1 || protein > 0 || carbs > 0 || fat > 0;

    /// <summary>
    /// The volume an estimate named, as whole millilitres, or null when it named none that a drink can
    /// have. The person is then asked: Mizan never fills in an amount.
    /// </summary>
    public static int? EstimatedVolume(decimal? volumeMl) =>
        volumeMl is { } value and >= MinVolumeMl and <= MaxVolumeMl ? (int)Math.Round(value, MidpointRounding.AwayFromZero) : null;

    /// <summary>A drink resized with the meal row it was logged with, inside the limits of one drink.</summary>
    public static int Scale(int volumeMl, decimal factor) =>
        (int)Math.Clamp(Math.Round(volumeMl * factor, MidpointRounding.AwayFromZero), MinVolumeMl, MaxVolumeMl);

    /// <summary>How much of the target is reached, 0 to 100, rounded down so 100 means reached.</summary>
    public static int Percent(int totalMl, int targetMl) =>
        targetMl <= 0 ? 0 : (int)Math.Clamp((long)totalMl * 100 / targetMl, 0, 100);

    public static int Remaining(int totalMl, int targetMl) => Math.Max(0, targetMl - totalMl);

    /// <summary>"750 of 2,000 ml", for the surfaces that answer in words.</summary>
    public static string Text(int totalMl, int targetMl) =>
        FormattableString.Invariant($"{totalMl:#,0} of {targetMl:#,0} ml");
}
