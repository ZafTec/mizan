namespace Mizan.Domain.Entities;

public class ExerciseSet
{
    public Guid Id { get; set; }
    public Guid WorkoutExerciseId { get; set; }
    public int SetNumber { get; set; }
    public int? Reps { get; set; }
    public decimal? WeightKg { get; set; }
    public int? DurationSeconds { get; set; }
    public decimal? DistanceMeters { get; set; }
    public decimal? ResistanceLevel { get; set; }
    public decimal? InclinePercent { get; set; }
    public int? Steps { get; set; }
    public DateTime? CompletedAt { get; set; }
    public bool Completed { get; set; }
    /// <summary>One of <see cref="SetKind"/>.</summary>
    public string Kind { get; set; } = SetKind.Working;
    /// <summary>Rate of perceived exertion (<see cref="Effort"/>), when the person noted it.</summary>
    public decimal? Rpe { get; set; }

    // Navigation property
    public virtual WorkoutExercise WorkoutExercise { get; set; } = null!;
}
