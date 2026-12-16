using FluentAssertions;
using Mizan.Application.Planning;
using Mizan.Domain.Nutrition;
using Mizan.Domain.Planning;
using Mizan.Domain.Pricing;
using Xunit;

namespace Mizan.Tests.PlanningRules;

/// <summary>How a typed amount is stored and read on a shopping list (#224, #226), and the units the price book takes (#236).</summary>
public class ShoppingAmountsTests
{
    public static TheoryData<decimal?, string?, decimal?, decimal?, decimal?, string?> Typed => new()
    {
        // amount, unit, grams -> stored grams, amount, unit
        { 2m, "kg", null, 2000m, null, null },
        { 500m, "g", null, 500m, null, null },
        { 1m, "lb", null, 453.6m, null, null },
        { 8m, "oz", null, 226.8m, null, null },
        { 3m, "pieces", null, null, 3m, "pieces" },
        { 2m, "cups", null, null, 2m, "cups" },
        { null, null, 750m, 750m, null, null },
        { 2m, "kg", 300m, 300m, null, null },
        { null, "bunch", null, null, null, "bunch" },
    };

    [Theory]
    [MemberData(nameof(Typed))]
    public void ATypedWeightIsStoredAsGrams_AnyOtherUnitAsTyped(decimal? amount, string? unit, decimal? grams, decimal? storedGrams, decimal? storedAmount, string? storedUnit)
    {
        ShoppingAmounts.FromTyped(amount, unit, grams).Should().Be(new ShoppingAmount(storedGrams, storedAmount, storedUnit));
    }

    public static TheoryData<decimal?, decimal?, string?, bool, string?> Texts => new()
    {
        { 850m, null, null, false, "850 g" },
        { 1400m, null, null, false, "1.4 kg" },
        { 1050m, null, null, false, "1.05 kg" },
        { 340m, null, null, true, "12 oz" },
        { 100m, null, null, true, "3.5 oz" },
        { 1400m, null, null, true, "3.09 lb" },
        { null, 2m, "cups", false, "2 cups" },
        { 1200m, 2m, "cups", false, "1.2 kg + 2 cups" },
        { null, 3m, null, false, "3" },
        { null, null, null, false, null },
    };

    [Theory]
    [MemberData(nameof(Texts))]
    public void TheAmountReadsInKilogramsOrInPoundsInAUsRegion(decimal? grams, decimal? amount, string? unit, bool us, string? text)
    {
        ShoppingAmounts.Text(grams, amount, unit, us).Should().Be(text);
    }

    [Theory]
    [InlineData("US-SGF", true)]
    [InlineData("ET-AA", false)]
    [InlineData(null, false)]
    public void UsRegionsWeighInPounds(string? region, bool us) => ShoppingAmounts.UsesUsUnits(region).Should().Be(us);

    [Theory]
    [InlineData(1, "lb", "453.59237")]
    [InlineData(16, "oz", "453.59237")]
    [InlineData(1, "gal", "3785.411784")]
    [InlineData(8, "fl oz", "236.5882365")]
    [InlineData(1, "pound", "453.59237")]
    public void ThePriceBookTakesUsUnits(int quantity, string unit, string grams)
    {
        PriceUnits.IsValid(unit).Should().BeTrue();
        PriceUnits.Grams(quantity, unit, null).Should().Be(decimal.Parse(grams, System.Globalization.CultureInfo.InvariantCulture));
    }

    [Fact]
    public void ADozenIsTwelvePiecesOfTheFood() => PriceUnits.Grams(1, "doz", 50).Should().Be(600);
}

/// <summary>A logged row resized keeps its nutrition per gram or per serving (#234).</summary>
public class DiaryEntryScalingTests
{
    public static TheoryData<decimal?, decimal, decimal?, decimal?, decimal?, string?> Cases => new()
    {
        // old grams, old servings, new grams, new servings -> factor, problem
        { 150m, 1m, 300m, null, 2m, null },
        { null, 2m, null, 3m, 1.5m, null },
        { 150m, 1m, null, null, 1m, null },
        { null, 1m, 200m, null, null, "This entry was logged in servings. Change its servings instead." },
        { 150m, 1m, null, 2m, null, "This entry was logged in grams. Change its amount in grams instead." },
        { 150m, 1m, 0m, null, null, "The amount is 1 to 10000 g." },
    };

    [Theory]
    [MemberData(nameof(Cases))]
    public void ANewPortionScalesFromTheOldOne(decimal? oldGrams, decimal oldServings, decimal? newGrams, decimal? newServings, decimal? factor, string? problem)
    {
        DiaryEntryScaling.Factor(oldGrams, oldServings, newGrams, newServings).Should().Be((factor, problem));
    }

    [Fact]
    public void TheNutritionScalesWithTheFactor()
    {
        DiaryEntryScaling.Scale(new LoggedNutrition(548, 10.65m, 120, 1, null), 2m)
            .Should().Be(new LoggedNutrition(1096, 21.3m, 240, 2, null));
    }
}

/// <summary>A draft with no targets follows the goal (#220).</summary>
public class HoldToGoalTests
{
    [Fact]
    public void NoModeAndNoTargets_TakeTheGoalsCaloriesAndProtein()
    {
        var rules = new PlanRules();
        GenerateMealPlanCommandHandler.HoldToGoal(rules, new GoalTargets(2200, 160, 220, 70));
        (rules.TargetCalories, rules.TargetProtein, rules.MaxCarbs).Should().Be((2200m, 160m, (decimal?)null));
    }

    [Fact]
    public void ATypedTargetOrAModeWins()
    {
        var typed = new PlanRules { TargetCalories = 1800 };
        GenerateMealPlanCommandHandler.HoldToGoal(typed, new GoalTargets(2200, 160, null, null));
        (typed.TargetCalories, typed.TargetProtein).Should().Be((1800m, (decimal?)null));

        var keto = new PlanRules { MacroMode = MacroMode.Keto };
        GenerateMealPlanCommandHandler.HoldToGoal(keto, new GoalTargets(2200, 160, null, null));
        keto.TargetCalories.Should().BeNull();
    }
}
