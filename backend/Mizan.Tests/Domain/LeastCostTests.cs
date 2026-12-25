using FluentAssertions;
using Mizan.Domain.Planning;
using Xunit;
using static Mizan.Domain.Planning.BudgetRepair;

namespace Mizan.Tests.PlanningRules;

/// <summary>What a budget is judged against, and the words a person reads.</summary>
public class LeastCostTests
{
    private static readonly Option Tilapia = Food("Tilapia", 0.96m, 0.20m, 0m, 0.90m);
    private static readonly Option Soy = Food("Soy chunks", 3.45m, 0.52m, 0.33m, 0.06m);
    private static readonly Option Teff = Food("Teff", 3.67m, 0.13m, 0.73m, 0.12m);

    public static TheoryData<string, Option[], Targets, double?> Cases => new()
    {
        { "calories alone come from the cheapest calories, a tenth under the target", [Teff, Tilapia], new Targets(1000m, null, null), 900 * 0.12 / 3.67 },
        { "protein alone comes from the cheapest protein, a tenth under the target", [Soy, Tilapia], new Targets(null, 100m, null), 90 * 0.06 / 0.52 },
        { "nobody eats more than 500 g of one food", [Teff], new Targets(2500m, null, null), null },
        { "a carb ceiling that no food can keep has no answer", [Teff], new Targets(1000m, null, 20m), null },
        // 200 g of the plain one and 350 g of the other: a gram of protein is worth 100 here, far above any price per calorie (#354).
        { "foods almost equal in protein per calorie still make a day", [Food("Plain", 1m, 0.1m, 0m, 0.01m), Food("Richer", 1m, 0.1001m, 0m, 0.02m)], new Targets(500m, 61.15m, null), 9.0 },
        // 45 g of protein is all that 500 g of the second food holds.
        { "a day that needs exactly the most of a food is a day", [Food("Starch", 3.38m, 0m, 0.62m, 1.14m), Food("Seeds", 4.86m, 0.09m, 0.09m, 1.49m)], new Targets(2600m, 50m, 280m), 745.0 },
        { "protein no mix can reach has no answer", [Food("Plain", 1m, 0.1m, 0m, 0.01m), Food("Richer", 1m, 0.1001m, 0m, 0.02m)], new Targets(500m, 61.2m, null), null },
        { "no target, nothing to reach", [Teff], new Targets(null, null, null), null },
        { "no price, nothing to eat", [], new Targets(2000m, null, null), null },
    };

    [Theory]
    [MemberData(nameof(Cases))]
    public void TheCheapestDay(string story, Option[] options, Targets targets, double? expected)
    {
        var cost = LeastCost.PerDay(options, targets);
        if (expected is null) cost.Should().BeNull(story);
        else ((double)cost!.Value).Should().BeApproximately(expected.Value, 0.001, story);
    }

    [Theory]
    [InlineData(null, 900d, "unknown")]
    [InlineData(1000d, null, "unknown")]
    [InlineData(899d, 900d, "short")]
    [InlineData(900d, 900d, "tight")]
    [InlineData(1125d, 900d, "enough")]
    public void ABudget_IsJudgedAgainstTheLeast(double? budget, double? least, string expected) =>
        BudgetVerdict.Of(Dec.Of(budget), Dec.Of(least)).Should().Be(expected);

    [Theory]
    [InlineData("short", 500d, 900d, 2000d, 120d, 2, 9, "ETB 500.00 a week is not enough: 2,000 kcal and 120 g protein a day for 2 people costs at least ETB 900.00 a week with the cheapest foods priced here.")]
    [InlineData("enough", 1500d, 900d, 2000d, null, 1, 9, "ETB 1,500.00 a week covers it: 2,000 kcal a day costs at least ETB 900.00 a week.")]
    [InlineData("unknown", 500d, null, null, null, 1, 9, "Set a daily calorie or protein target to see whether a budget covers it.")]
    [InlineData("unknown", 500d, null, 2000d, null, 1, 0, "No food has a price in your region yet, so a budget cannot be checked.")]
    [InlineData("unknown", 500d, null, 2000d, null, 1, 2, "The foods with a price cannot reach 2,000 kcal a day, so a budget cannot be checked yet.")]
    public void TheVerdict_IsSaidWithItsAmounts(string verdict, double? budget, double? least, double? kcal, double? protein, int people, int priced, string expected) =>
        BudgetVerdict.Say(verdict, Dec.Of(budget), Dec.Of(least), Dec.Of(kcal), Dec.Of(protein), people, priced, "ETB").Should().Be(expected);

    private static Option Food(string name, decimal kcal, decimal protein, decimal carbs, decimal cost) =>
        new(ItemKind.Food, Guid.NewGuid(), name, new(kcal, protein, carbs, 0m, 0m), cost);
}
