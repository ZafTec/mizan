using FluentAssertions;
using Mizan.Domain.Goals;
using Xunit;

namespace Mizan.Tests.GoalRules;

public class EnergyEstimateTests
{
    private static readonly EnergyEstimateInput Person = new("male", 30, 70, "kg", 175, null, null, "moderate");

    [Theory]
    [InlineData("male", "sedentary", 1979)]
    [InlineData("male", "light", 2267)]
    [InlineData("male", "moderate", 2556)]
    [InlineData("male", "active", 2844)]
    [InlineData("male", "extra", 3133)]
    [InlineData("female", "moderate", 2298)]
    public void TheEstimateFollowsSexAndActivity(string sex, string activity, int calories) =>
        Estimate(Person with { Sex = sex, Activity = activity }).Should().Be(calories);

    [Fact]
    public void PoundsFeetAndInchesGiveTheSameEstimate() =>
        Estimate(Person with { Weight = 154.3236m, WeightUnit = "lb", HeightCm = null, HeightFeet = 5, HeightInches = 8.8976m })
            .Should().Be(2556);

    [Fact]
    public void AnAgeCountsInWholeYears() =>
        Estimate(Person with { Age = 30.9m }).Should().Be(2556);

    public static TheoryData<EnergyEstimateInput> Unusable => new()
    {
        Person with { Age = null },
        Person with { Age = 0.5m },
        Person with { Age = 121 },
        Person with { Weight = null },
        Person with { Weight = -70 },
        Person with { Weight = decimal.MaxValue },
        Person with { HeightCm = null },
        Person with { HeightCm = decimal.MaxValue },
        Person with { HeightCm = null, HeightFeet = decimal.MaxValue },
        Person with { HeightCm = null, HeightFeet = 5, HeightInches = decimal.MaxValue },
        Person with { Sex = null },
        Person with { Activity = "sometimes" },
    };

    [Theory]
    [MemberData(nameof(Unusable))]
    public void AnIncompleteOrImpossibleInputGivesNoEstimate(EnergyEstimateInput input) =>
        Estimate(input).Should().BeNull();

    private static int? Estimate(EnergyEstimateInput input) => EnergyEstimate.For(input).CaloriesPerDay;
}
