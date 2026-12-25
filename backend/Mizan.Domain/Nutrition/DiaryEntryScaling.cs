using Mizan.Domain.Entities;

namespace Mizan.Domain.Nutrition;

/// <summary>The nutrition a logged row carries, as one value.</summary>
public readonly record struct LoggedNutrition(decimal? Calories, decimal? Protein, decimal? Carbs, decimal? Fat, decimal? Fiber);

/// <summary>
/// A logged row resized (#234). The row keeps the nutrition it was logged with, so a new portion
/// scales that nutrition by new over old: grams for a row logged by weight, servings otherwise.
/// This works the same for a catalogue food, a recipe and an estimate that has no food behind it.
/// </summary>
public static class DiaryEntryScaling
{
    public const decimal MaxGrams = 10_000m;
    public const decimal MaxServings = 100m;

    /// <summary>
    /// The factor that turns the old portion into the new one, or the reason it cannot. A row
    /// logged in servings has no weight to scale from, so it takes servings, and the other way round.
    /// </summary>
    public static (decimal? Factor, string? Problem) Factor(decimal? oldGrams, decimal oldServings, decimal? newGrams, decimal? newServings)
    {
        if (newGrams is null && newServings is null) return (1m, null);
        if (newGrams is { } grams)
        {
            if (grams <= 0 || grams > MaxGrams) return (null, $"The amount is 1 to {MaxGrams:0} g.");
            if (oldGrams is not > 0) return (null, "This entry was logged in servings. Change its servings instead.");
            return (grams / oldGrams.Value, null);
        }

        var servings = newServings!.Value;
        if (servings <= 0 || servings > MaxServings) return (null, $"Servings are above 0 and at most {MaxServings:0}.");
        if (oldGrams is > 0) return (null, "This entry was logged in grams. Change its amount in grams instead.");
        if (oldServings <= 0) return (null, "This entry has no portion to scale from.");
        return (servings / oldServings, null);
    }

    public static LoggedNutrition Scale(LoggedNutrition logged, decimal factor) => new(
        Round(logged.Calories, factor),
        Round(logged.Protein, factor),
        Round(logged.Carbs, factor),
        Round(logged.Fat, factor),
        Round(logged.Fiber, factor));

    /// <summary>Scales the nutrition a row carries. The caller sets the new portion.</summary>
    public static void Apply(FoodDiaryEntry row, decimal factor)
    {
        var scaled = Scale(new LoggedNutrition(row.Calories, row.ProteinGrams, row.CarbsGrams, row.FatGrams, row.FiberGrams), factor);
        row.Calories = scaled.Calories;
        row.ProteinGrams = scaled.Protein;
        row.CarbsGrams = scaled.Carbs;
        row.FatGrams = scaled.Fat;
        row.FiberGrams = scaled.Fiber;
        row.ProteinCalorieRatio = Food.ComputeProteinCalorieRatio(row.Calories ?? 0, row.ProteinGrams ?? 0);
    }

    private static decimal? Round(decimal? value, decimal factor) => value is { } v ? Math.Round(v * factor, 2) : null;
}
