using System.Linq.Expressions;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Mizan.Application.Common;
using Mizan.Application.Interfaces;
using Mizan.Domain;
using Mizan.Domain.Entities;

namespace Mizan.Application.Queries;

public record GetWorkoutsQuery : IRequest<PagedResult<WorkoutSummaryDto>>, IPagedQuery, ISortableQuery
{
    public Guid UserId { get; init; }
    public DateOnly? From { get; init; }
    public DateOnly? To { get; init; }
    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 20;
    public string? SortBy { get; init; }
    public string? SortOrder { get; init; }
}

public record WorkoutSummaryDto(
    Guid Id,
    string? Name,
    DateOnly WorkoutDate,
    Guid? TemplateId,
    decimal? BodyweightKg,
    DateTime? StartedAt,
    DateTime? CompletedAt,
    int? DurationMinutes,
    int? CaloriesBurned,
    string? Notes,
    DateTime CreatedAt,
    List<WorkoutExerciseSummaryDto> Exercises
)
{
    /// <summary>Sets ticked as done; a warm-up, or a set planned but not done, is not counted.</summary>
    public int CompletedSets => Exercises.Sum(exercise => exercise.Sets.Count(set => SetKind.Counts(set.Completed, set.Kind)));

    /// <summary>Weight times reps over the sets <see cref="CompletedSets"/> counts, kg.</summary>
    public decimal VolumeKg => Exercises.Sum(exercise => exercise.Sets.Where(set => SetKind.Counts(set.Completed, set.Kind)).Sum(set => (set.WeightKg ?? 0) * (set.Reps ?? 0)));
}

public record WorkoutExerciseSummaryDto(
    Guid Id,
    Guid ExerciseId,
    string ExerciseName,
    string Category,
    string? MuscleGroup,
    int SortOrder,
    string? Notes,
    bool SupersetWithNext,
    List<WorkoutSetDto> Sets
)
{
    public string? Equipment { get; init; }

    /// <summary>How the sets were recorded: WeightReps, Reps, Time or Distance (<see cref="Mizan.Domain.ExerciseTracking"/>).</summary>
    public string Tracking => Mizan.Domain.ExerciseTracking.ForLogged(Category, Equipment,
        Sets.Select(set => (set.WeightKg, set.Reps, set.DurationSeconds, set.DistanceMeters)), ExerciseName);
}

public record WorkoutSetDto(
    int SetNumber,
    int? Reps,
    decimal? WeightKg,
    int? DurationSeconds,
    decimal? DistanceMeters,
    decimal? ResistanceLevel,
    decimal? InclinePercent,
    int? Steps,
    DateTime? CompletedAt,
    bool Completed
)
{
    /// <summary>Working, WarmUp, Drop or Failure (<see cref="SetKind"/>).</summary>
    public string Kind { get; init; } = SetKind.Working;

    /// <summary>How hard it was, 1 to 10 (RPE), when the person noted it.</summary>
    public decimal? Rpe { get; init; }
}

public class GetWorkoutsQueryHandler : IRequestHandler<GetWorkoutsQuery, PagedResult<WorkoutSummaryDto>>
{
    private static readonly Dictionary<string, Expression<Func<Workout, object>>> SortMappings = new(StringComparer.OrdinalIgnoreCase)
    {
        ["date"] = w => w.WorkoutDate,
        ["duration"] = w => w.DurationMinutes!,
        ["calories"] = w => w.CaloriesBurned!,
        ["name"] = w => w.Name!,
    };

    private readonly IMizanDbContext _context;

    public GetWorkoutsQueryHandler(IMizanDbContext context)
    {
        _context = context;
    }

    public async Task<PagedResult<WorkoutSummaryDto>> Handle(GetWorkoutsQuery request, CancellationToken cancellationToken)
    {
        var query = _context.Workouts
            .Where(w => w.UserId == request.UserId);
        if (request.From.HasValue) query = query.Where(w => w.WorkoutDate >= request.From.Value);
        if (request.To.HasValue) query = query.Where(w => w.WorkoutDate <= request.To.Value);

        var totalCount = await query.CountAsync(cancellationToken);

        var sortedQuery = query.ApplySorting(
            request,
            SortMappings,
            defaultSort: w => w.WorkoutDate,
            defaultDescending: true);

        var workouts = await sortedQuery
            .ThenByDescending(w => w.CreatedAt)
            .ThenBy(w => w.Id)
            .ApplyPaging(request)
            .Include(w => w.Exercises)
                .ThenInclude(we => we.Exercise)
            .Include(w => w.Exercises)
                .ThenInclude(we => we.Sets)
            .Select(w => new WorkoutSummaryDto(
                w.Id,
                w.Name,
                w.WorkoutDate,
                w.TemplateId,
                w.BodyweightKg,
                w.StartedAt,
                w.CompletedAt,
                w.DurationMinutes,
                w.CaloriesBurned,
                w.Notes,
                w.CreatedAt,
                w.Exercises.OrderBy(we => we.SortOrder).Select(we => new WorkoutExerciseSummaryDto(
                    we.Id,
                    we.ExerciseId,
                    we.Exercise.Name,
                    we.Exercise.Category,
                    we.Exercise.MuscleGroup,
                    we.SortOrder,
                    we.Notes,
                    we.SupersetWithNext,
                    we.Sets.OrderBy(s => s.SetNumber).Select(s => new WorkoutSetDto(
                        s.SetNumber,
                        s.Reps,
                        s.WeightKg,
                        s.DurationSeconds,
                        s.DistanceMeters,
                        s.ResistanceLevel,
                        s.InclinePercent,
                        s.Steps,
                        s.CompletedAt,
                        s.Completed
                    )
                    { Kind = s.Kind, Rpe = s.Rpe }).ToList()
                )
                { Equipment = we.Exercise.Equipment }).ToList()
            ))
            .ToListAsync(cancellationToken);

        return new PagedResult<WorkoutSummaryDto>
        {
            Items = workouts,
            TotalCount = totalCount,
            Page = request.Page,
            PageSize = request.PageSize
        };
    }
}
