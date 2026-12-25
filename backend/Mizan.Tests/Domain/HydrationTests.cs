using CsCheck;
using FluentAssertions;
using Mizan.Domain.Nutrition;
using Xunit;

namespace Mizan.Tests.NutritionRules;

/// <summary>The hydration log's rules (#88): limits, the target, resizing, and a drink typed as words.</summary>
public class HydrationTests
{
    [Theory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    [InlineData(5000, true)]
    [InlineData(5001, false)]
    [InlineData(-250, false)]
    public void OneDrink_IsBetweenAMillilitreAndFiveLitres(int volume, bool allowed) =>
        (Hydration.VolumeProblem(volume) is null).Should().Be(allowed);

    [Theory]
    // Water, and what comes to nothing, stays out of the meal log.
    [InlineData(0, 0, 0, 0, false)]
    [InlineData(0.4, 0, 0, 0, false)]
    [InlineData(1, 0, 0, 0, true)]
    [InlineData(0, 0, 10.6, 0, true)]
    [InlineData(139, 0, 35, 0, true)]
    public void OnlyADrinkWithNutrition_BelongsInTheMealLog(decimal kcal, decimal protein, decimal carbs, decimal fat, bool meal) =>
        Hydration.HasNutrition(kcal, protein, carbs, fat).Should().Be(meal);

    [Theory]
    [InlineData(null, null)]
    [InlineData(0.0, null)]
    [InlineData(-5.0, null)]
    [InlineData(330.4, 330)]
    [InlineData(9000.0, null)]
    public void AnEstimateWithoutAPlausibleVolume_HasNone(double? estimated, int? volume) =>
        Hydration.EstimatedVolume((decimal?)estimated).Should().Be(volume);

    [Theory]
    [InlineData("300", 300, null)]
    [InlineData("0.5 l", 500, null)]
    [InlineData("0,5L", 500, null)]
    [InlineData("1.5 litres of water", 1500, "water")]
    [InlineData("33cl coke", 330, "coke")]
    [InlineData("330 ml black coffee", 330, "black coffee")]
    [InlineData("2 glasses", 500, null)]
    [InlineData("1 glass of milk", 250, "milk")]
    [InlineData("300 lemonade", 300, "lemonade")]
    [InlineData("250ml ሻይ", 250, "ሻይ")]
    public void ADrinkInWords_IsRead(string text, int volume, string? name) =>
        DrinkText.Parse(text).Should().Be((volume, name));

    [Theory]
    [InlineData("")]
    [InlineData("a glass")]
    // Two of what? Litres and millilitres are both likely, so the person is asked.
    [InlineData("2")]
    [InlineData("0")]
    [InlineData("9 l")]
    [InlineData("12345678 ml")]
    [InlineData("-300")]
    public void AnAmountThatCannotBeTold_IsNotGuessed(string text) => DrinkText.Parse(text).Should().BeNull();

    [Fact]
    public void TheDay_IsNeverShownAsReachedBeforeItIs() =>
        Gen.Select(Gen.Int[0, 20_000], Gen.Int[Hydration.MinTargetMl, Hydration.MaxTargetMl]).Sample((total, target) =>
        {
            var percent = Hydration.Percent(total, target);
            var left = Hydration.Remaining(total, target);
            return percent is >= 0 and <= 100 && left >= 0 && (percent == 100) == (total >= target) && (left == 0) == (total >= target);
        });

    [Fact]
    public void ResizingADrink_StaysInsideTheLimits_AndBackAgainIsWhereItStarted() =>
        Gen.Select(Gen.Int[100, 1000], Gen.Int[100, 1000]).Sample((from, to) =>
        {
            var resized = Hydration.Scale(from, (decimal)to / from);
            return resized == to && Hydration.Scale(resized, (decimal)from / to) == from;
        });
}
