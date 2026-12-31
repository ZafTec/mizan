using MediatR;
using Microsoft.EntityFrameworkCore;
using Mizan.Application.Common;
using Mizan.Application.Interfaces;
using Mizan.Domain;

namespace Mizan.Application.Queries;

/// <summary>The best a person has done in an exercise in one measure (kg, reps in a set, metres or seconds).</summary>
public record ExerciseRecordDto(string Measure, decimal Value, DateOnly Date);

/// <summary>An exercise as one workout had it: the sets done, warm-ups included.</summary>
public record ExerciseSessionDto(Guid WorkoutId, string? WorkoutName, DateOnly Date, string? Notes, IReadOnlyList<WorkoutSetDto> Sets);

/// <summary>What to look at while doing an exercise again.</summary>
public record ExercisePerformanceDto(Guid ExerciseId)
{
    /// <summary>The last workout that had it: one entry for each time the exercise was in that workout, in order.</summary>
    public IReadOnlyList<ExerciseSessionDto> Last { get; init; } = [];

    /// <summary>The records to beat, one for each measure the person has used.</summary>
    public IReadOnlyList<ExerciseRecordDto> Records { get; init; } = [];
}

/// <summary>The last performance and the records of each exercise given that the person has done before.</summary>
public record GetExercisePerformanceQuery(IReadOnlyList<Guid> ExerciseIds) : IRequest<IReadOnlyList<ExercisePerformanceDto>>
{
    /// <summary>More than any session holds; the rest are not read.</summary>
    public const int MostExercises = 100;
}

public sealed class GetExercisePerformanceQueryHandler : IRequestHandler<GetExercisePerformanceQuery, IReadOnlyList<ExercisePerformanceDto>>
{
    private readonly IMizanDbContext _context; private readonly ICurrentUserService _currentUser;
    public GetExercisePerformanceQueryHandler(IMizanDbContext context, ICurrentUserService currentUser) { _context = context; _currentUser = currentUser; }

    public async Task<IReadOnlyList<ExercisePerformanceDto>> Handle(GetExercisePerformanceQuery request, CancellationToken ct)
    {
        var userId = _currentUser.UserId ?? throw new UnauthorizedAccessException();
        var ids = request.ExerciseIds.Distinct().Take(GetExercisePerformanceQuery.MostExercises).ToList();
        if (ids.Count == 0) return [];
        var bests = await WorkoutBests.ForUserAsync(_context, userId, ids, ct);
        var last = bests.GroupBy(best => best.ExerciseId).ToDictionary(
            group => group.Key,
            group => group.OrderByDescending(best => best.WorkoutDate).ThenByDescending(best => best.WorkoutCreatedAt).First().WorkoutId);
        var workoutIds = last.Values.Distinct().ToList();
        var sessions = (await ExerciseSessions.Of(_context, userId)
                .Where(e => workoutIds.Contains(e.WorkoutId) && ids.Contains(e.ExerciseId))
                .OrderBy(e => e.SortOrder).ToListAsync(ct))
            .Where(e => last[e.ExerciseId] == e.WorkoutId)
            .ToLookup(e => e.ExerciseId, e => e.Session);
        return bests.GroupBy(best => best.ExerciseId).Select(group => new ExercisePerformanceDto(group.Key)
        {
            Last = sessions[group.Key].ToList(),
            Records = ExerciseSessions.Records(group),
        }).ToList();
    }
}

/// <summary>One exercise: how it is done, and everything the person has done in it.</summary>
public record ExerciseHistoryDto(ExerciseDto Exercise)
{
    public IReadOnlyList<ExerciseRecordDto> Records { get; init; } = [];

    /// <summary>The best estimated one-rep max over every set (<see cref="Mizan.Domain.OneRepMax"/>); null without a weighted set.</summary>
    public ExerciseRecordDto? EstimatedOneRepMax { get; init; }

    /// <summary>One point for each workout that had it, oldest first.</summary>
    public IReadOnlyList<ExercisePoint> Points { get; init; } = [];

    /// <summary>The workouts that had it, newest first.</summary>
    public PagedResult<ExerciseSessionDto> Sessions { get; init; } = new();
}

public record GetExerciseHistoryQuery(Guid ExerciseId, int Page = 1, int PageSize = 20) : IRequest<ExerciseHistoryDto?>;

public sealed class GetExerciseHistoryQueryHandler : IRequestHandler<GetExerciseHistoryQuery, ExerciseHistoryDto?>
{
    private readonly IMizanDbContext _context; private readonly ICurrentUserService _currentUser;
    public GetExerciseHistoryQueryHandler(IMizanDbContext context, ICurrentUserService currentUser) { _context = context; _currentUser = currentUser; }

    public async Task<ExerciseHistoryDto?> Handle(GetExerciseHistoryQuery request, CancellationToken ct)
    {
        var userId = _currentUser.UserId ?? throw new UnauthorizedAccessException();
        // A shared template can bring in another person's exercise, so one the person has logged is theirs to look at too.
        var exercise = await _context.Exercises
            .Where(e => e.Id == request.ExerciseId
                && ((!e.IsCustom && e.IsApproved) || e.CreatedByUserId == userId
                    || _context.WorkoutExercises.Any(w => w.ExerciseId == e.Id && w.Workout.UserId == userId)))
            .Select(ExerciseDto.From(userId))
            .FirstOrDefaultAsync(ct);
        if (exercise is null) return null;

        var bests = await WorkoutBests.ForUserAsync(_context, userId, [exercise.Id], ct);
        var sets = await _context.ExerciseSets
            .Where(s => s.WorkoutExercise.ExerciseId == exercise.Id && s.WorkoutExercise.Workout.UserId == userId
                && s.Completed && s.Kind != SetKind.WarmUp)
            .Select(s => new CountedSet(exercise.Id, s.WorkoutExercise.WorkoutId, s.WorkoutExercise.Workout.WorkoutDate,
                s.WorkoutExercise.Workout.CreatedAt, s.WeightKg, s.Reps))
            .ToListAsync(ct);
        var points = ExercisePoint.For(sets, bests);
        var strongest = points.Where(point => point.EstimatedOneRepMax > 0)
            .OrderByDescending(point => point.EstimatedOneRepMax).ThenBy(point => point.Date).FirstOrDefault();

        var page = Math.Max(1, request.Page);
        var pageSize = Math.Clamp(request.PageSize, 1, 100);
        var sessions = ExerciseSessions.Of(_context, userId).Where(e => e.ExerciseId == exercise.Id);
        return new ExerciseHistoryDto(exercise)
        {
            Records = ExerciseSessions.Records(bests),
            EstimatedOneRepMax = strongest is null
                ? null
                : new ExerciseRecordDto(RecordMeasure.Weight, strongest.EstimatedOneRepMax, strongest.Date),
            Points = points,
            Sessions = new PagedResult<ExerciseSessionDto>
            {
                Items = (await sessions
                    .OrderByDescending(e => e.Date).ThenByDescending(e => e.CreatedAt).ThenBy(e => e.WorkoutId).ThenBy(e => e.SortOrder)
                    .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct)).Select(e => e.Session).ToList(),
                TotalCount = await sessions.CountAsync(ct),
                Page = page,
                PageSize = pageSize,
            },
        };
    }
}

/// <summary>A counted set with the workout it belongs to.</summary>
public sealed record CountedSet(Guid ExerciseId, Guid WorkoutId, DateOnly WorkoutDate, DateTime WorkoutCreatedAt, decimal? WeightKg, int? Reps);

internal sealed class ExerciseSessionRow
{
    public Guid ExerciseId { get; init; }
    public Guid WorkoutId { get; init; }
    public DateOnly Date { get; init; }
    public DateTime CreatedAt { get; init; }
    public int SortOrder { get; init; }
    public required ExerciseSessionDto Session { get; init; }
}

internal static class ExerciseSessions
{
    /// <summary>Each time the person did an exercise, with the sets they ticked. One with none ticked is left out.</summary>
    public static IQueryable<ExerciseSessionRow> Of(IMizanDbContext context, Guid userId) =>
        context.WorkoutExercises.Where(e => e.Workout.UserId == userId && e.Sets.Any(s => s.Completed))
            .Select(e => new ExerciseSessionRow
            {
                ExerciseId = e.ExerciseId,
                WorkoutId = e.WorkoutId,
                Date = e.Workout.WorkoutDate,
                CreatedAt = e.Workout.CreatedAt,
                SortOrder = e.SortOrder,
                Session = new ExerciseSessionDto(e.WorkoutId, e.Workout.Name, e.Workout.WorkoutDate, e.Notes,
                    e.Sets.Where(s => s.Completed).OrderBy(s => s.SetNumber).Select(s => new WorkoutSetDto(s.SetNumber, s.Reps, s.WeightKg,
                        s.DurationSeconds, s.DistanceMeters, s.ResistanceLevel, s.InclinePercent, s.Steps, s.CompletedAt, s.Completed)
                    { Kind = s.Kind, Rpe = s.Rpe }).ToList()),
            });

    /// <summary>The record standing in each measure: the last one that beat all before it.</summary>
    public static IReadOnlyList<ExerciseRecordDto> Records(IEnumerable<WorkoutBest> bests) =>
        PersonalRecords.Find(bests).GroupBy(record => record.Measure)
            .Select(group => group.MaxBy(record => record.Value)!)
            .OrderByDescending(record => record.WorkoutDate)
            .Select(record => new ExerciseRecordDto(record.Measure, record.Value, record.WorkoutDate)).ToList();
}
