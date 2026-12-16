using FluentAssertions;
using Mizan.Application.Prices;
using Mizan.Contracts.Nutrition;
using Xunit;

namespace Mizan.Tests.Application;

public class StarterFoodsTests
{
    [Fact]
    public void EveryStarterFood_HasAFiberValue_SoATotalNeverHidesAnUnknown()
    {
        StarterFoods.All.Should().OnlyContain(food => food.Fiber != null);
    }

    [Theory]
    [InlineData("300", "2.4", "0.8")]
    [InlineData("50", "1.5", "3")]
    [InlineData("100", null, null)]
    public void AnEstimate_GivesItsFiberPer100g_FromThePortion(string grams, string? fiber, string? per100g)
    {
        static decimal? D(string? value) => value is null ? null : decimal.Parse(value, System.Globalization.CultureInfo.InvariantCulture);
        var food = new RecognizedFood { Name = "Food", PortionGrams = D(grams)!.Value, Calories = 100, Fiber = D(fiber) };

        food.Per100g!.FiberGrams.Should().Be(D(per100g));
    }
}
