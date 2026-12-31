using FluentAssertions;
using Mizan.Domain.Nutrition;
using Xunit;

namespace Mizan.Tests.NutritionRules;

public class DailyHabitsTests
{
    [Theory]
    // Meals: whatever the case they were stored in, and a snack is none of the three.
    [InlineData("", 0, null, 0, null, "")]
    [InlineData("breakfast,SNACK", 100, null, 5, null, "breakfast")]
    [InlineData("Breakfast,LUNCH,dinner", 100, null, 5, null, "breakfast,lunch,dinner")]
    // Calories: the bounds of a day on target.
    [InlineData("", 1599, 2000, 0, null, "")]
    [InlineData("", 1600, 2000, 0, null, "calories")]
    [InlineData("", 2160, 2000, 0, null, "calories")]
    [InlineData("", 2161, 2000, 0, null, "")]
    // Protein: enough, and more is fine.
    [InlineData("", 0, null, 119, 150, "")]
    [InlineData("", 0, null, 120, 150, "protein")]
    [InlineData("", 0, null, 400, 150, "protein")]
    public void SaysWhatIsDone(string meals, int calories, int? targetCalories, int protein, int? targetProtein, string done)
    {
        var habits = DailyHabits.Of(
            meals.Split(',', StringSplitOptions.RemoveEmptyEntries), calories, targetCalories, protein, targetProtein);

        string.Join(',', habits.Where(habit => habit.Done).Select(habit => habit.Key)).Should().Be(done);
    }

    [Fact]
    public void ATargetNobodySetIsNoHabit()
    {
        DailyHabits.Of([], 1800, null, 90, 0).Select(habit => habit.Key).Should().Equal("breakfast", "lunch", "dinner");
        DailyHabits.Of([], 1800, 2000, 90, 150).Should().HaveCount(5);
    }
}
