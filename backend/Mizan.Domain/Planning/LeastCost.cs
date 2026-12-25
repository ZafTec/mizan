using System.Globalization;
using Mizan.Domain.Pricing;

namespace Mizan.Domain.Planning;

/// <summary>
/// The least a day can cost and still reach the targets with the priced foods and recipes at hand
/// (docs/PLANNING.md#budget). It is a small linear program: how much of each item to eat, at the least cost, with the
/// calories within a tenth of the target, the protein no more than a tenth under it and the carbs under their ceiling.
/// So that the answer is a day a person could eat, no item gives more than a third of the calories when there are enough
/// items to choose from, and none more than <see cref="MostGrams"/> or <see cref="MostServings"/>.
/// Pure. It is a floor: a real plan costs this much or more.
/// </summary>
public static class LeastCost
{
    /// <summary>The most of one food in a day, in grams.</summary>
    public const decimal MostGrams = 500m;

    /// <summary>The most servings of one recipe in a day.</summary>
    public const decimal MostServings = 3m;

    /// <summary>With at least this many items, none gives more than a third of the calories.</summary>
    public const int ItemsForVariety = 6;

    private const double Tolerance = (double)PlanRuleCheck.Tolerance;

    /// <summary>
    /// What a limit gives way by, in kcal or grams. A day that needs exactly the most of a food sits on its limit, and
    /// without a hair the last digit of a double decides whether it can be reached.
    /// </summary>
    private const double Hair = 1e-6;

    /// <summary>The cost of the cheapest such day, or null when there is no calorie or protein target or these items cannot reach them.</summary>
    public static decimal? PerDay(IReadOnlyList<BudgetRepair.Option> options, BudgetRepair.Targets targets)
    {
        var kcal = targets.Calories is > 0 ? (double)targets.Calories.Value : (double?)null;
        var protein = targets.Protein is > 0 ? (double)targets.Protein.Value * (1 - Tolerance) - Hair : 0;
        var carbs = targets.MaxCarbs is { } ceiling ? (double)Math.Max(0, ceiling) + Hair : (double?)null;
        if (kcal is null && protein == 0) return null;

        var share = options.Count >= ItemsForVariety && kcal is { } k ? k / 3 : double.PositiveInfinity;
        // Amounts are in units of the item: grams of a food, servings of a recipe.
        var items = options
            .Where(o => o.CostPerUnit > 0 && o.PerUnit.Calories > 0)
            .Select(o => new Item(
                (double)o.CostPerUnit, (double)o.PerUnit.Calories, (double)o.PerUnit.ProteinGrams, (double)o.PerUnit.CarbsGrams,
                Math.Min((double)(o.Kind == BudgetRepair.ItemKind.Food ? MostGrams : MostServings), share / (double)o.PerUnit.Calories)))
            .ToArray();
        if (items.Length == 0) return null;

        var low = Math.Max(0, (kcal ?? 0) * (1 - Tolerance) - Hair);
        var high = kcal is { } top ? top * (1 + Tolerance) : double.PositiveInfinity;
        if (items.Sum(i => i.Most * i.Calories) < low) return null;

        // The dual: a price on protein that is missing and on carbs that are over. For given prices the best day is found
        // by taking the cheapest calories first, and the highest value over all prices is the cost of the real best day.
        // No value is above the cost of a real day, so one above the cost of eating everything means that no day meets the
        // targets. The prices have no edge of their own: foods close in protein per calorie need a very high one (#354).
        var start = items.Max(i => i.Cost / i.Calories);
        var everything = items.Sum(i => i.Most * i.Cost);
        var allCarbs = items.Sum(i => i.Most * i.Carbs);
        double Value(double proteinPrice, double carbPrice) =>
            CheapestDay(items, low, high, proteinPrice, carbPrice) + proteinPrice * protein - carbPrice * (carbs ?? 0);
        double BestProtein(double carbPrice) =>
            protein == 0 ? Value(0, carbPrice) : Highest(p => Value(p, carbPrice), start, everything + carbPrice * allCarbs);
        var best = carbs is null ? BestProtein(0) : Highest(BestProtein, start, everything);
        return double.IsPositiveInfinity(best) ? null : Math.Round((decimal)Math.Max(0, best), 4);
    }

    /// <summary>The least cost, at these prices on protein and carbs, of a day with calories between the two bounds.</summary>
    private static double CheapestDay(Item[] items, double low, double high, double proteinPrice, double carbPrice)
    {
        var order = new (double PerKcal, double Kcal)[items.Length];
        for (var i = 0; i < items.Length; i++)
        {
            var item = items[i];
            var net = item.Cost - proteinPrice * item.Protein + carbPrice * item.Carbs;
            order[i] = (net / item.Calories, item.Most * item.Calories);
        }
        Array.Sort(order, (a, b) => a.PerKcal.CompareTo(b.PerKcal));

        double cost = 0, eaten = 0;
        foreach (var (perKcal, most) in order)
        {
            // Past the lower bound only an item that pays for itself is worth eating.
            var room = (perKcal < 0 ? high : low) - eaten;
            if (room <= 0) break;
            var kcal = Math.Min(most, room);
            cost += kcal * perKcal;
            eaten += kcal;
        }
        return cost;
    }

    /// <summary>
    /// The highest value of a concave function from 0 up. The range grows from <paramref name="to"/> until the function no
    /// longer rises at its end; a value above <paramref name="most"/>, which no real day costs, is infinity.
    /// </summary>
    private static double Highest(Func<double, double> value, double to, double most)
    {
        var limit = most * (1 + 1e-9) + 1e-9;
        var start = to;
        var before = value(0);
        for (var end = value(to); ; end = value(to))
        {
            if (before > limit || end > limit) return double.PositiveInfinity;
            if (end <= before) break;
            before = end;
            to *= 4;
            if (!double.IsFinite(to)) return double.PositiveInfinity;
        }

        // The prices foods sell at set how fine the answer has to be, however far the range had to grow.
        var fine = start * 1e-9;
        double from = 0;
        for (var i = 0; i < 160 && to - from > fine; i++)
        {
            var third = (to - from) / 3;
            if (value(from + third) < value(to - third)) from += third;
            else to -= third;
        }
        return Math.Max(value(0), value((from + to) / 2));
    }

    private readonly record struct Item(double Cost, double Calories, double Protein, double Carbs, double Most);
}

/// <summary>What a budget is worth against the least the targets cost. Stable names for clients.</summary>
public static class BudgetVerdict
{
    /// <summary>The budget cannot reach the targets, even with the cheapest foods.</summary>
    public const string Short = "short";

    /// <summary>It can, with little to spare: within a quarter of the least.</summary>
    public const string Tight = "tight";
    public const string Enough = "enough";

    /// <summary>There is no budget, no target, or no price to judge by.</summary>
    public const string Unknown = "unknown";

    public static string Of(decimal? budget, decimal? least) =>
        budget is not { } have || least is not { } need ? Unknown
        : have < need ? Short
        : have < need * 1.25m ? Tight
        : Enough;

    /// <summary>The verdict in a sentence, with the amounts it rests on.</summary>
    /// <param name="comparable">False when the budget is in another currency than the prices.</param>
    public static string Say(
        string verdict, decimal? budget, decimal? least, decimal? calories, decimal? protein, int people, int pricedItems, string currency, bool comparable = true)
    {
        var targets = string.Join(" and ", new[]
        {
            calories is { } kcal ? string.Create(CultureInfo.InvariantCulture, $"{kcal:#,0} kcal") : null,
            protein is { } grams and > 0 ? string.Create(CultureInfo.InvariantCulture, $"{grams:0} g protein") : null,
        }.Where(t => t is not null));
        if (targets.Length == 0) return "Set a daily calorie or protein target to see whether a budget covers it.";
        if (pricedItems == 0) return "No food has a price in your region yet, so a budget cannot be checked.";
        if (least is not { } need) return $"The foods with a price cannot reach {targets} a day, so a budget cannot be checked yet.";

        var eaters = people > 1 ? string.Create(CultureInfo.InvariantCulture, $" for {people} people") : string.Empty;
        var floor = $"{targets} a day{eaters} costs at least {Money.Format(need, currency)} a week";
        if (!comparable) return $"{floor} here. Your budget is in another currency, so it is not compared.";
        return verdict switch
        {
            Short => $"{Money.Format(budget ?? 0, currency)} a week is not enough: {floor} with the cheapest foods priced here.",
            Tight => $"{Money.Format(budget ?? 0, currency)} a week is tight: {floor}, so expect plain meals.",
            Enough => $"{Money.Format(budget ?? 0, currency)} a week covers it: {floor}.",
            _ => $"{floor} with the cheapest foods priced here.",
        };
    }
}
