using FluentAssertions;
using Mizan.Application.Commands;
using Mizan.Domain;
using Xunit;

namespace Mizan.Tests.Application;

public class WorkoutProgressionTests
{
    [Fact]
    public void IncreaseAllEvenly_AddsAmountToEverySet()
        => WorkoutProgression.Apply([50m, 55m, 60m], "IncreaseAllEvenly", 2.5m).Should().Equal(52.5m, 57.5m, 62.5m);

    [Theory]
    [InlineData("first", 52.5, 50, 60)]
    [InlineData("last", 50, 52.5, 60)]
    [InlineData("all", 52.5, 52.5, 60)]
    public void IncreaseLowestSet_UsesConfiguredStrategy(string strategy, decimal first, decimal second, decimal third)
        => WorkoutProgression.Apply([50m, 50m, 60m], "IncreaseLowestSet", 2.5m, strategy).Should().Equal(first, second, third);

    [Fact]
    public void PersonalRecords_CountsOnlyImprovementsInTheSameMeasure()
    {
        var exerciseId = Guid.NewGuid();
        WorkoutBest Best(int day, string measure, decimal value) =>
            new(exerciseId, Guid.NewGuid(), new DateOnly(2026, 1, day), new DateTime(2026, 1, day, 10, 0, 0, DateTimeKind.Utc), measure, value);
        var bests = new[]
        {
            Best(1, RecordMeasure.Weight, 100m),
            Best(8, RecordMeasure.Weight, 95m),
            Best(15, RecordMeasure.Weight, 102.5m),
            // Done without weight later: a record in reps, not a drop in weight.
            Best(20, RecordMeasure.Reps, 12m),
            Best(22, RecordMeasure.Reps, 10m),
        };

        PersonalRecords.Count(bests).Should().Be(3);
    }

    [Theory]
    [InlineData(80.0, 5, null, null, "Weight", 80.0)]
    [InlineData(null, 30, null, null, "Reps", 30.0)]
    [InlineData(0.0, 30, null, 45, "Reps", 30.0)]
    [InlineData(null, null, 5000.0, 1680, "Distance", 5000.0)]
    [InlineData(null, null, null, 45, "Time", 45.0)]
    public void PersonalRecordBest_PicksWeightThenRepsThenDistanceThenTime(
        double? weight, int? reps, double? metres, int? seconds, string measure, double value)
    {
        var best = PersonalRecords.Best(new SetMaxima((decimal?)weight, reps, (decimal?)metres, seconds));
        best.Should().Be((measure, (decimal)value));
    }

    [Fact]
    public void PersonalRecordBest_IsNoneForAnEmptySet()
        => PersonalRecords.Best(new SetMaxima(null, null, null, null)).Should().BeNull();

    [Theory]
    [InlineData("Strength", "Barbell", null, "Plank", "WeightReps")]
    [InlineData("Strength", "Bodyweight", null, "Sit-Up", "Reps")]
    [InlineData("Strength", "None", null, "Crunch", "Reps")]
    [InlineData("Strength", null, null, "Barbell Bench Press", "WeightReps")]
    [InlineData("Strength", "Bodyweight", "Time", "Plank", "Time")]
    [InlineData("Strength", "Bodyweight", null, "Plank", "Time")]
    [InlineData("Strength", "Bodyweight", null, "Wall Sit", "Time")]
    [InlineData("Cardio", "Treadmill", null, "Treadmill Run", "Distance")]
    [InlineData("Flexibility", "None", null, "Child Pose", "Time")]
    [InlineData("Bodyweight", null, null, "Push-ups", "Reps")]
    [InlineData("Strength", "Dumbbell", "Distance", "Farmer Carry", "Distance")]
    public void ExerciseTracking_FollowsTargetThenCategoryThenEquipment(string category, string? equipment, string? target, string name, string expected)
        => ExerciseTracking.For(category, equipment, target, name).Should().Be(expected);

    [Fact]
    public void ExerciseTracking_ReadsALoggedExerciseFromItsSets()
    {
        ExerciseTracking.ForLogged("Strength", "Bodyweight", [(10m, 8, null, null)]).Should().Be("WeightReps");
        ExerciseTracking.ForLogged("Strength", "Bodyweight", [(null, null, 45, null)]).Should().Be("Time");
        ExerciseTracking.ForLogged("Strength", "Bodyweight", [(null, 30, null, null)]).Should().Be("Reps");
        ExerciseTracking.ForLogged("Cardio", null, [(null, null, 1500, 5000m)]).Should().Be("Distance");
    }

    [Theory]
    [InlineData("2026-12-16T10:00:00Z", "2026-12-16T10:52:20Z", 52)]
    [InlineData("2026-12-16T10:00:00Z", "2026-12-16T10:00:10Z", null)]
    [InlineData("2026-12-15T10:00:00Z", "2026-12-16T12:00:00Z", null)]
    public void WorkoutDuration_IsTheMinutesFromStartToFinish(string start, string end, int? minutes)
        => WorkoutDuration.Minutes(DateTime.Parse(start).ToUniversalTime(), DateTime.Parse(end).ToUniversalTime()).Should().Be(minutes);

    [Theory]
    [InlineData("strength", "Strength", null, null)]
    [InlineData("Bodyweight", "Strength", null, "Bodyweight")]
    [InlineData("bodyweight", "Strength", "Mat", "Mat")]
    [InlineData("Yoga", null, null, null)]
    public void ExerciseCategories_TakeBodyweightAsStrengthWithBodyweightEquipment(string given, string? category, string? equipment, string? kept)
    {
        ExerciseCategories.Normalize(given).Should().Be(category);
        ExerciseCategories.Equipment(given, equipment).Should().Be(kept);
    }

    [Fact]
    public void LogWorkoutValidator_RejectsEmptyWorkout()
    {
        var result = new LogWorkoutCommandValidator().Validate(new LogWorkoutCommand { WorkoutDate = DateOnly.FromDateTime(DateTime.UtcNow) });
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(error => error.PropertyName == "Exercises");
    }

    [Fact]
    public void WorkoutTemplateValidator_RejectsUnknownProgressionStrategy()
    {
        var command = new SaveWorkoutTemplateCommand
        {
            Name = "Invalid strategy",
            Exercises =
            [
                new WorkoutTemplateExerciseInput(
                    Guid.NewGuid(), 0, 3, 5, 50m, 60, 120, 180, false,
                    null, "IncreaseLowestSet", "weird", 2.5m, "Reps", null, null)
            ]
        };

        var result = new SaveWorkoutTemplateCommandValidator().Validate(command);

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(error => error.PropertyName.EndsWith("ProgressionStrategy"));
    }

    [Theory]
    [InlineData("Weird", 10, null, 60, 120, "TargetType")]
    [InlineData("Reps", 0, null, 60, 120, "RepsPerSet")]
    [InlineData("Time", null, null, 60, 120, "TargetSeconds")]
    [InlineData("Reps", 10, null, 120, 60, "restSecondsMin")]
    public void WorkoutTemplateValidator_RejectsTargetsThatCannotBeLogged(string target, int? reps, int? seconds, int restMin, int restMax, string field)
    {
        var command = new SaveWorkoutTemplateCommand
        {
            Name = "Checks",
            Exercises = [new WorkoutTemplateExerciseInput(Guid.NewGuid(), 0, 3, reps, null, restMin, restMax, null, false,
                null, "None", "all", null, target, seconds, null)],
        };

        var result = new SaveWorkoutTemplateCommandValidator().Validate(command);

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(error => error.PropertyName.Contains(field) || error.ErrorMessage.Contains(field));
    }

    [Fact]
    public void PublishFeedItemValidator_RequiresTypeSpecificReference()
    {
        var result = new PublishFeedItemCommandValidator().Validate(
            new PublishFeedItemCommand("WorkoutCompleted", null, null, null, null));

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(error => error.PropertyName == "WorkoutId");
    }
}
