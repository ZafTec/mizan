using FluentAssertions;
using Mizan.Domain.Nutrition;
using Xunit;

namespace Mizan.Tests.NutritionRules;

/// <summary>How a day reads against its calorie target, and which days an average is taken over (#439).</summary>
public class LoggedDaysTests
{
    [Theory]
    [InlineData(1599, 2000, false, LoggedDays.Under)]
    [InlineData(1600, 2000, false, LoggedDays.OnTarget)]
    [InlineData(2160, 2000, false, LoggedDays.OnTarget)]
    [InlineData(2161, 2000, false, LoggedDays.Over)]
    [InlineData(5000, 2000, true, LoggedDays.InProgress)]
    [InlineData(1800, 0, false, LoggedDays.Logged)]
    [InlineData(1800, null, false, LoggedDays.Logged)]
    public void ADay_IsJudgedWhenItIsOverAndHasATarget(int calories, int? target, bool today, string standing) =>
        LoggedDays.Standing(calories, target, today).Should().Be(standing);

    [Theory]
    [InlineData(new[] { 1800, 2200 }, 400, 2000)]
    [InlineData(new int[0], 400, 400)]
    [InlineData(new[] { 1800, 2200 }, null, 2000)]
    [InlineData(new int[0], null, null)]
    public void Today_CountsInTheAverageOnlyWhenItIsAlone(int[] before, int? today, int? average)
    {
        var days = before.Select(kcal => (Kcal: kcal, Today: false)).ToList();
        if (today is { } soFar) days.Add((soFar, true));

        LoggedDays.Average(LoggedDays.ToAverage(days, day => day.Today).Select(day => (decimal)day.Kcal)).Should().Be(average);
    }
}
