namespace Mizan.Domain.Nutrition;

/// <summary>
/// One thing the person logged once: a food or a recipe (<paramref name="Key"/> names which), in a meal of a day,
/// at a time, with the amount they logged (grams of a food, servings of a recipe).
/// </summary>
public sealed record LoggedItem(string Key, DateOnly Date, string MealType, DateTime LoggedAt, decimal Amount);

/// <summary>An item to offer, how often it was logged where it counted, and the amount it was last logged at.</summary>
public sealed record SuggestedItem(string Key, int Times, decimal LastAmount);

/// <summary>
/// What to offer while a meal is being built, from the person's own log. The quick list is what they log most in
/// this meal slot, most often first and then most recent; when the slot has fewer than asked, the rest come from
/// every slot. The paired list is what they logged in the same meal of the same day as anything already in the
/// meal, counted once per meal, leaving out what is already in it.
/// </summary>
public static class MealSuggestions
{
    public static IReadOnlyList<SuggestedItem> Quick(IReadOnlyCollection<LoggedItem> log, string mealType, int count)
    {
        var slot = Ranked(log.Where(l => string.Equals(l.MealType, mealType, StringComparison.OrdinalIgnoreCase)));
        if (slot.Count >= count) return slot.Take(count).ToList();
        var taken = slot.Select(s => s.Key).ToHashSet();
        return slot.Concat(Ranked(log).Where(s => !taken.Contains(s.Key))).Take(count).ToList();
    }

    public static IReadOnlyList<SuggestedItem> Paired(IReadOnlyCollection<LoggedItem> log, IReadOnlyCollection<string> inMeal, int count)
    {
        if (inMeal.Count == 0) return [];
        var withIt = log
            .GroupBy(l => (l.Date, Meal: l.MealType.ToUpperInvariant()))
            .Where(meal => meal.Any(l => inMeal.Contains(l.Key)))
            .SelectMany(meal => meal.Where(l => !inMeal.Contains(l.Key))
                .GroupBy(l => l.Key)
                .Select(same => same.OrderByDescending(l => l.LoggedAt).First()));
        return Ranked(withIt).Take(count).ToList();
    }

    private static List<SuggestedItem> Ranked(IEnumerable<LoggedItem> items) => items
        .GroupBy(l => l.Key)
        .Select(same =>
        {
            var latest = same.OrderByDescending(l => l.LoggedAt).First();
            return (Item: new SuggestedItem(same.Key, same.Count(), latest.Amount), Latest: latest.LoggedAt);
        })
        .OrderByDescending(x => x.Item.Times)
        .ThenByDescending(x => x.Latest)
        .ThenBy(x => x.Item.Key, StringComparer.Ordinal)
        .Select(x => x.Item)
        .ToList();
}
