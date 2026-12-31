using Microsoft.EntityFrameworkCore;
using Mizan.Application.Interfaces;
using Mizan.Domain;

namespace Mizan.Application.Common;

/// <summary>Reads each exercise's best per workout, for personal records.</summary>
public static class WorkoutBests
{
    /// <summary>
    /// One row per exercise and workout of the person's completed sets, warm-ups left out, with the measure
    /// <see cref="PersonalRecords.Best"/> picks. Only <paramref name="exerciseIds"/> when given.
    /// </summary>
    public static async Task<List<WorkoutBest>> ForUserAsync(
        IMizanDbContext context, Guid userId, IReadOnlyCollection<Guid>? exerciseIds, CancellationToken cancellationToken)
    {
        var sets = context.ExerciseSets.Where(set => set.WorkoutExercise.Workout.UserId == userId && set.Completed && set.Kind != SetKind.WarmUp);
        if (exerciseIds is not null) sets = sets.Where(set => exerciseIds.Contains(set.WorkoutExercise.ExerciseId));
        var rows = await sets
            .GroupBy(set => new
            {
                set.WorkoutExercise.ExerciseId,
                set.WorkoutExercise.WorkoutId,
                set.WorkoutExercise.Workout.WorkoutDate,
                set.WorkoutExercise.Workout.CreatedAt,
            })
            .Select(group => new
            {
                group.Key.ExerciseId,
                group.Key.WorkoutId,
                group.Key.WorkoutDate,
                group.Key.CreatedAt,
                WeightKg = group.Max(set => set.WeightKg),
                Reps = group.Max(set => set.Reps),
                DistanceMeters = group.Max(set => set.DistanceMeters),
                DurationSeconds = group.Max(set => set.DurationSeconds),
            })
            .ToListAsync(cancellationToken);
        return rows
            .Select(row => (row, best: PersonalRecords.Best(new SetMaxima(row.WeightKg, row.Reps, row.DistanceMeters, row.DurationSeconds))))
            .Where(item => item.best.HasValue)
            .Select(item => new WorkoutBest(item.row.ExerciseId, item.row.WorkoutId, item.row.WorkoutDate, item.row.CreatedAt,
                item.best!.Value.Measure, item.best.Value.Value))
            .ToList();
    }
}
