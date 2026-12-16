namespace Mizan.Domain.Nutrition;

/// <summary>Calories and macros of one serving, or of what is left of a day's targets.</summary>
public readonly record struct Macros(decimal Calories, decimal Protein, decimal Carbs, decimal Fat);

/// <summary>
/// A day's targets; a null or zero target is "no target" and does not count. With
/// <paramref name="CarbsAreCeiling"/> the carb target is a limit to stay under, not an amount to fill.
/// </summary>
public readonly record struct DayTargets(decimal? Calories, decimal? Protein, decimal? Carbs, decimal? Fat, bool CarbsAreCeiling = false)
{
    /// <summary>A carb target at or under this is a low-carb limit (keto and its kin), so it is a ceiling.</summary>
    public const decimal LowCarbCeilingGrams = 50m;

    /// <summary>The targets, with carbs a ceiling when the target is a low-carb limit or a plan's mode says so.</summary>
    public static DayTargets From(decimal? calories, decimal? protein, decimal? carbs, decimal? fat, bool carbCeilingByMode = false) =>
        new(calories, protein, carbs, fat, carbCeilingByMode || carbs is > 0 and <= LowCarbCeilingGrams);
}

/// <summary>
/// One recipe in the order of how well a serving fits what is left, and what would be left after it.
/// <paramref name="OverCeiling"/> says a serving goes over a ceiling target.
/// </summary>
public sealed record RecipeFitRank<T>(T Item, decimal Score, Macros LeftAfter, bool OverCeiling = false);

/// <summary>
/// Which of a person's recipes best fits what is left of today's targets. For each target, one
/// serving fills part of what is left (up to all of it) and may go over it; the filled share
/// counts for the recipe and anything over counts twice against it, each as a share of the
/// target, so a gram of a large target weighs less than a gram of a small one. A ceiling target
/// (a low-carb limit) gives no credit for what is filled, only the cost of going over, and a
/// serving that goes over a ceiling ranks below every serving that does not (#174). A higher score
/// fits better; a tie keeps the order the recipes came in. Without any target nothing is ranked.
/// </summary>
public static class RecipeFit
{
    private const decimal OverWeight = 2m;

    public static IReadOnlyList<RecipeFitRank<T>> Rank<T>(
        Macros eaten, DayTargets targets, IEnumerable<T> recipes, Func<T, Macros> perServing)
    {
        var axes = Axes(targets).ToList();
        if (axes.Count == 0) return [];

        var left = Remaining(eaten, targets);

        return recipes
            .Select((recipe, index) => (recipe, index, serving: perServing(recipe)))
            .Select(x => (x.recipe, x.index, x.serving,
                score: axes.Sum(axis => Score(axis.Target, axis.Of(left), axis.Of(x.serving), axis.Ceiling)),
                over: axes.Any(axis => axis.Ceiling && axis.Of(x.serving) > Math.Max(0m, axis.Of(left)))))
            .OrderBy(x => x.over)
            .ThenByDescending(x => x.score)
            .ThenBy(x => x.index)
            .Select(x => new RecipeFitRank<T>(x.recipe, Math.Round(x.score, 3), new Macros(
                left.Calories - x.serving.Calories, left.Protein - x.serving.Protein,
                left.Carbs - x.serving.Carbs, left.Fat - x.serving.Fat), x.over))
            .ToList();
    }

    private static decimal Score(decimal target, decimal left, decimal serving, bool ceiling)
    {
        var room = Math.Max(0m, left);
        var filled = ceiling ? 0m : Math.Min(Math.Max(0m, serving), room);
        var over = Math.Max(0m, serving - room);
        return (filled - OverWeight * over) / target;
    }

    /// <summary>What is left of each target after what was eaten; negative when over. Read only where there is a target.</summary>
    public static Macros Remaining(Macros eaten, DayTargets targets) => new(
        (targets.Calories ?? 0m) - eaten.Calories, (targets.Protein ?? 0m) - eaten.Protein,
        (targets.Carbs ?? 0m) - eaten.Carbs, (targets.Fat ?? 0m) - eaten.Fat);

    private static IEnumerable<(decimal Target, Func<Macros, decimal> Of, bool Ceiling)> Axes(DayTargets targets)
    {
        if (targets.Calories is { } kcal and > 0) yield return (kcal, m => m.Calories, false);
        if (targets.Protein is { } protein and > 0) yield return (protein, m => m.Protein, false);
        if (targets.Carbs is { } carbs and > 0) yield return (carbs, m => m.Carbs, targets.CarbsAreCeiling);
        if (targets.Fat is { } fat and > 0) yield return (fat, m => m.Fat, false);
    }
}
