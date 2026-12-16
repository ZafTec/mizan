namespace Mizan.Domain.Nutrition;

/// <summary>Each macro's share of a meal's energy, in whole percent that add up to 100.</summary>
public readonly record struct EnergyShares(int Protein, int Carbs, int Fat);

/// <summary>
/// How a meal's energy splits between protein, carbs and fat (4, 4 and 9 kcal a gram), and how
/// big one part is next to a whole. The logging sheet's balance bar and ledger rows show these
/// numbers; no client divides anything.
/// </summary>
public static class MacroBalance
{
    private const decimal ProteinKcal = 4m;
    private const decimal CarbsKcal = 4m;
    private const decimal FatKcal = 9m;

    /// <summary>
    /// The shares of the energy that the three macros carry, rounded by largest remainder so they
    /// add up to exactly 100. Null when the macros carry no energy (nothing yet, or only figures
    /// typed without macros).
    /// </summary>
    public static EnergyShares? Of(decimal proteinGrams, decimal carbsGrams, decimal fatGrams)
    {
        var parts = new[]
        {
            Math.Max(0m, proteinGrams) * ProteinKcal,
            Math.Max(0m, carbsGrams) * CarbsKcal,
            Math.Max(0m, fatGrams) * FatKcal,
        };
        var energy = parts.Sum();
        if (energy <= 0) return null;

        var exact = parts.Select(p => p / energy * 100m).ToArray();
        var whole = exact.Select(e => (int)Math.Floor(e)).ToArray();
        var short_ = 100 - whole.Sum();
        foreach (var index in exact
                     .Select((value, i) => (Remainder: value - Math.Floor(value), Index: i))
                     .OrderByDescending(x => x.Remainder)
                     .ThenBy(x => x.Index)
                     .Take(short_)
                     .Select(x => x.Index))
            whole[index]++;
        return new EnergyShares(whole[0], whole[1], whole[2]);
    }

    /// <summary>A part as a whole percent of the whole, 0 to 100. Zero when the whole is nothing.</summary>
    public static int ShareOf(decimal part, decimal whole) =>
        whole <= 0 ? 0 : (int)Math.Round(Math.Clamp(part / whole, 0m, 1m) * 100m, MidpointRounding.AwayFromZero);
}
