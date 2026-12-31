using Mizan.Domain.Constants;

namespace Mizan.Domain.Nutrition;

/// <summary>One habit of a day. Only calories and protein have an amount and a target.</summary>
public sealed record DailyHabit(string Key, bool Done, decimal? Amount = null, decimal? Target = null);

/// <summary>The day's check-in: the three meals logged, and the targets met as far as a finished day in the history needs. A target nobody set is not a habit.</summary>
public static class DailyHabits
{
    public const string Breakfast = "breakfast";
    public const string Lunch = "lunch";
    public const string Dinner = "dinner";
    public const string Calories = "calories";
    public const string Protein = "protein";

    public static IReadOnlyList<DailyHabit> Of(
        IEnumerable<string> loggedMeals, decimal calories, decimal? targetCalories, decimal protein, decimal? targetProtein)
    {
        var meals = loggedMeals.Select(MealTypes.Normalize).ToHashSet();
        var habits = new List<DailyHabit>
        {
            new(Breakfast, meals.Contains(MealTypes.Breakfast)),
            new(Lunch, meals.Contains(MealTypes.Lunch)),
            new(Dinner, meals.Contains(MealTypes.Dinner)),
        };
        if (targetCalories is > 0)
            habits.Add(new(Calories, LoggedDays.Standing(calories, targetCalories, isToday: false) == LoggedDays.OnTarget, calories, targetCalories));
        if (targetProtein is > 0)
            habits.Add(new(Protein, protein >= targetProtein * LoggedDays.LeastOfTarget, protein, targetProtein));
        return habits;
    }
}
