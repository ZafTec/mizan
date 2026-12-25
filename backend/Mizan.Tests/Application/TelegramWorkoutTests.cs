extern alias telegram;
using FluentAssertions;
using telegram::Mizan.Telegram.Bot;
using Xunit;

namespace Mizan.Tests.Application;

public class TelegramWorkoutTests
{
    private static WorkoutHandler.PlannedSet Set(int? reps, decimal kg = 0, int? seconds = null, decimal? metres = null) => new(1, reps, kg, seconds, metres);

    [Theory]
    [InlineData("WeightReps", 3, 10, 60.0, null, null, "3 × 10 @ 60 kg")]
    [InlineData("Reps", 1, 30, 0.0, null, null, "1 × 30")]
    [InlineData("Time", 3, null, 0.0, 45, null, "3 × 45 s")]
    [InlineData("Distance", 1, null, 0.0, null, 5000.0, "1 × 5 km")]
    public void ASessionCardDescribesEachExerciseByHowItIsTracked(string tracking, int count, int? reps, double kg, int? seconds, double? metres, string expected)
    {
        var exercise = new WorkoutHandler.SessionExercise("Move", tracking,
            Enumerable.Range(0, count).Select(_ => Set(reps, (decimal)kg, seconds, (decimal?)metres)).ToList());
        WorkoutHandler.Sets(exercise).Should().Be(expected);
    }

    [Fact]
    public void SetsThatDifferAreListedOneByOne()
        => WorkoutHandler.Sets(new WorkoutHandler.SessionExercise("Bench", "WeightReps", [Set(8, 60), Set(8, 62.5m)]))
            .Should().Be("8 @ 60 kg, 8 @ 62.5 kg");

    [Fact]
    public void NextUpListsYourOwnNextSessionsBeforeBuiltInOnes()
    {
        var templates = new List<WorkoutHandler.TemplateRow>
        {
            new(Guid.NewGuid(), "PPL Push", "Push Pull Legs", true, true, null),
            new(Guid.NewGuid(), "Day 2", "Split", false, true, new DateOnly(2026, 12, 1)),
            new(Guid.NewGuid(), "Day 1", "Split", false, false, new DateOnly(2026, 12, 14)),
            new(Guid.NewGuid(), "The Dirty 30 (core)", null, false, true, null),
        };

        WorkoutHandler.NextUp(templates).Select(t => t.Name).Should().Equal("Day 2", "The Dirty 30 (core)");
        WorkoutHandler.NextUp(templates.Where(t => t.IsBuiltIn).ToList()).Select(t => t.Name).Should().Equal("PPL Push");
    }

    [Fact]
    public void TheLoggedCardNamesEachNewBest()
        => WorkoutHandler.LoggedCard(new WorkoutHandler.LoggedRow(Guid.NewGuid(), 2, 4, [new("Sit-Up", "Reps", 32), new("Plank", "Time", 60)]))
            .Should().Be("Logged: 2 exercises, 4 sets.\nNew best: Sit-Up, 32 reps\nNew best: Plank, 60 s");

    [Fact]
    public void SomeoneWhoSharesWorkoutsMayKeepOneOffTheFeed()
    {
        var id = Guid.NewGuid();
        WorkoutHandler.SessionKeyboard(id, shares: false).InlineKeyboard.SelectMany(row => row).Select(b => (b.Text, b.CallbackData))
            .Should().Equal(("Log it as planned", $"wl:{id:N}"));
        WorkoutHandler.SessionKeyboard(id, shares: true).InlineKeyboard.SelectMany(row => row).Select(b => (b.Text, b.CallbackData))
            .Should().Equal(("Log it and share it", $"wl:{id:N}"), ("Log it, don't share", $"wq:{id:N}"));

        WorkoutHandler.LoggedCard(new WorkoutHandler.LoggedRow(id, 1, 1, [], FeedItemId: Guid.NewGuid()))
            .Should().Be("Logged: 1 exercise, 1 set.\nIt is on your feed.");
    }
}
