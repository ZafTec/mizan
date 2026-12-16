namespace Mizan.Domain;

/// <summary>What a personal record of an exercise is measured in.</summary>
public static class RecordMeasure
{
    public const string Weight = "Weight";
    public const string Reps = "Reps";
    public const string Distance = "Distance";
    public const string Time = "Time";
}

/// <summary>An exercise's best in one workout, in the measure that workout used.</summary>
public sealed record WorkoutBest(
    Guid ExerciseId,
    Guid WorkoutId,
    DateOnly WorkoutDate,
    DateTime WorkoutCreatedAt,
    string Measure,
    decimal Value);

/// <summary>The largest values among an exercise's completed sets in one workout.</summary>
public readonly record struct SetMaxima(decimal? WeightKg, int? Reps, decimal? DistanceMeters, int? DurationSeconds);

public static class PersonalRecords
{
    /// <summary>
    /// The measure and value of an exercise's best in a workout: the heaviest set when any set had a
    /// weight, else the most reps in a set, else the longest distance, else the longest time.
    /// A bodyweight exercise is measured in reps and a plank in seconds, so both can set records.
    /// </summary>
    public static (string Measure, decimal Value)? Best(SetMaxima maxima)
    {
        if (maxima.WeightKg is > 0 and var kg) return (RecordMeasure.Weight, kg);
        if (maxima.Reps is > 0 and var reps) return (RecordMeasure.Reps, reps);
        if (maxima.DistanceMeters is > 0 and var metres) return (RecordMeasure.Distance, metres);
        if (maxima.DurationSeconds is > 0 and var seconds) return (RecordMeasure.Time, seconds);
        return null;
    }

    public static int Count(IEnumerable<WorkoutBest> workoutBests) => Find(workoutBests).Count;

    /// <summary>
    /// Each workout best that beat every earlier best of the same exercise in the same measure.
    /// The first workout in a measure counts as a record.
    /// </summary>
    public static IReadOnlyList<WorkoutBest> Find(IEnumerable<WorkoutBest> workoutBests)
    {
        var records = new List<WorkoutBest>();
        foreach (var history in workoutBests.GroupBy(item => (item.ExerciseId, item.Measure)))
        {
            decimal? priorBest = null;
            foreach (var best in history
                .OrderBy(item => item.WorkoutDate)
                .ThenBy(item => item.WorkoutCreatedAt)
                .ThenBy(item => item.WorkoutId))
            {
                if (!priorBest.HasValue || best.Value > priorBest.Value)
                {
                    records.Add(best);
                    priorBest = best.Value;
                }
            }
        }
        return records;
    }
}
