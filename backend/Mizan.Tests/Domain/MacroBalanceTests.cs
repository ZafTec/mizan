using FluentAssertions;
using Mizan.Domain.Nutrition;
using Xunit;

namespace Mizan.Tests.NutritionRules;

public class MacroBalanceTests
{
    public static TheoryData<string, decimal, decimal, decimal, EnergyShares?> Shares => new()
    {
        // 145 g protein (580 kcal), 86 g carbs (344), 44 g fat (396): 1,320 kcal.
        { "the mockup's lunch splits by energy, not by grams", 145m, 86m, 44m, new EnergyShares(44, 26, 30) },
        { "thirds that do not divide evenly still add up to 100, the first taking the spare point", 9m, 9m, 4m, new EnergyShares(34, 33, 33) },
        { "a meal of only fat is all fat", 0m, 0m, 20m, new EnergyShares(0, 0, 100) },
        { "nothing yet has no balance", 0m, 0m, 0m, null },
        { "a negative figure counts as nothing", -5m, 10m, 0m, new EnergyShares(0, 100, 0) },
    };

    [Theory]
    [MemberData(nameof(Shares))]
    public void Of_SplitsTheMealsEnergyIntoWholePercent(string story, decimal protein, decimal carbs, decimal fat, EnergyShares? expected)
    {
        var shares = MacroBalance.Of(protein, carbs, fat);
        shares.Should().Be(expected, story);
        if (shares is { } s) (s.Protein + s.Carbs + s.Fat).Should().Be(100, story);
    }

    [Theory]
    [InlineData(50, 145, 34)]
    [InlineData(145, 145, 100)]
    [InlineData(10, 0, 0)]
    [InlineData(200, 100, 100)]
    [InlineData(0.4, 100, 0)]
    public void ShareOf_IsAWholePercentOfTheWhole(decimal part, decimal whole, int expected) =>
        MacroBalance.ShareOf(part, whole).Should().Be(expected);
}
