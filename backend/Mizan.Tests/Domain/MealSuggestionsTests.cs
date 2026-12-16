using FluentAssertions;
using Mizan.Domain.Nutrition;
using Xunit;

namespace Mizan.Tests.NutritionRules;

public class MealSuggestionsTests
{
    private static readonly DateOnly Monday = new(2026, 12, 14);

    private static LoggedItem Log(string key, int day, string meal, int hour, decimal amount = 100) =>
        new(key, Monday.AddDays(day), meal, Monday.AddDays(day).ToDateTime(new TimeOnly(hour, 0)), amount);

    // Lunches: yogurt + chicken twice, chicken + rice once; breakfast is eggs and coffee; one dinner of rice.
    private static readonly LoggedItem[] Week =
    [
        Log("yogurt", 0, "LUNCH", 12, 150), Log("chicken", 0, "LUNCH", 12, 200),
        Log("yogurt", 1, "LUNCH", 13, 170), Log("chicken", 1, "LUNCH", 13, 200),
        Log("chicken", 2, "LUNCH", 12, 250), Log("rice", 2, "LUNCH", 12, 180),
        Log("eggs", 0, "BREAKFAST", 8), Log("coffee", 0, "BREAKFAST", 8),
        Log("eggs", 1, "breakfast", 8), Log("coffee", 1, "BREAKFAST", 8),
        Log("rice", 1, "DINNER", 19),
    ];

    public static TheoryData<string, string, int, (string, int, decimal)[]> QuickCases => new()
    {
        {
            "the slot's most logged first, at the amount last logged; a tie goes to the most recent",
            "LUNCH", 3, [("chicken", 3, 250m), ("yogurt", 2, 170m), ("rice", 1, 180m)]
        },
        {
            "the slot matches whatever its case; a short slot is filled from every slot",
            "Breakfast", 3, [("coffee", 2, 100m), ("eggs", 2, 100m), ("chicken", 3, 250m)]
        },
        {
            "a slot with no history offers what is logged most anywhere",
            "SNACK", 2, [("chicken", 3, 250m), ("rice", 2, 180m)]
        },
    };

    [Theory]
    [MemberData(nameof(QuickCases))]
    public void Quick_OffersWhatThePersonLogsMostInThisSlot(string story, string meal, int count, (string, int, decimal)[] expected) =>
        MealSuggestions.Quick(Week, meal, count).Select(s => (s.Key, s.Times, s.LastAmount)).Should().Equal(expected, story);

    public static TheoryData<string, string[], (string, int)[]> PairedCases => new()
    {
        { "yogurt came with chicken twice", ["yogurt"], [("chicken", 2)] },
        { "chicken came with yogurt twice and rice once, counted per meal", ["chicken"], [("yogurt", 2), ("rice", 1)] },
        { "what is already in the meal is never offered", ["chicken", "yogurt"], [("rice", 1)] },
        { "rice at dinner pairs with nothing, at lunch with chicken", ["rice"], [("chicken", 1)] },
        { "an empty meal has no pairs", [], [] },
        { "something never logged has no pairs", ["tea"], [] },
    };

    [Theory]
    [MemberData(nameof(PairedCases))]
    public void Paired_OffersWhatWasLoggedInTheSameMealAsWhatIsInIt(string story, string[] inMeal, (string, int)[] expected) =>
        MealSuggestions.Paired(Week, inMeal, 4).Select(s => (s.Key, s.Times)).Should().Equal(expected, story);
}
