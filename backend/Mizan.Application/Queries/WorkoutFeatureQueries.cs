using MediatR;
using Microsoft.EntityFrameworkCore;
using Mizan.Application.Common;
using Mizan.Application.Interfaces;
using Mizan.Domain;
using Mizan.Domain.Entities;
using Mizan.Domain.Ai;
using Mizan.Application.Exceptions;

namespace Mizan.Application.Queries;

public record GetWorkoutByIdQuery(Guid Id) : IRequest<WorkoutSummaryDto?>;
public sealed class GetWorkoutByIdQueryHandler : IRequestHandler<GetWorkoutByIdQuery, WorkoutSummaryDto?>
{
    private readonly IMizanDbContext _context; private readonly ICurrentUserService _currentUser;
    public GetWorkoutByIdQueryHandler(IMizanDbContext context, ICurrentUserService currentUser) { _context = context; _currentUser = currentUser; }
    public Task<WorkoutSummaryDto?> Handle(GetWorkoutByIdQuery request, CancellationToken ct)
    {
        var userId = _currentUser.UserId ?? throw new UnauthorizedAccessException();
        return _context.Workouts.Where(w => w.Id == request.Id && w.UserId == userId).Select(w => new WorkoutSummaryDto(
            w.Id, w.Name, w.WorkoutDate, w.TemplateId, w.BodyweightKg, w.StartedAt, w.CompletedAt, w.DurationMinutes,
            w.CaloriesBurned, w.Notes, w.CreatedAt,
            w.Exercises.OrderBy(e => e.SortOrder).Select(e => new WorkoutExerciseSummaryDto(e.Id, e.ExerciseId, e.Exercise.Name,
                e.Exercise.Category, e.Exercise.MuscleGroup, e.SortOrder, e.Notes, e.SupersetWithNext,
                e.Sets.OrderBy(s => s.SetNumber).Select(s => new WorkoutSetDto(s.SetNumber, s.Reps, s.WeightKg, s.DurationSeconds,
                    s.DistanceMeters, s.ResistanceLevel, s.InclinePercent, s.Steps, s.CompletedAt, s.Completed)
                { Kind = s.Kind, Rpe = s.Rpe }).ToList())
            { Equipment = e.Exercise.Equipment }).ToList())).FirstOrDefaultAsync(ct);
    }
}

public record WorkoutDraftDto(string Payload, DateTime UpdatedAt);
public record GetWorkoutDraftQuery : IRequest<WorkoutDraftDto?>;
public sealed class GetWorkoutDraftQueryHandler : IRequestHandler<GetWorkoutDraftQuery, WorkoutDraftDto?>
{
    private readonly IMizanDbContext _context; private readonly ICurrentUserService _currentUser;
    public GetWorkoutDraftQueryHandler(IMizanDbContext context, ICurrentUserService currentUser) { _context = context; _currentUser = currentUser; }
    public Task<WorkoutDraftDto?> Handle(GetWorkoutDraftQuery request, CancellationToken ct)
    {
        var userId = _currentUser.UserId ?? throw new UnauthorizedAccessException();
        return _context.WorkoutDrafts.Where(d => d.UserId == userId).Select(d => new WorkoutDraftDto(d.Payload, d.UpdatedAt)).FirstOrDefaultAsync(ct);
    }
}

public record WorkoutTemplateExerciseDto(Guid Id, Guid ExerciseId, string ExerciseName, string Category, string? MuscleGroup,
    int SortOrder, int Sets, int? RepsPerSet, decimal? TargetWeightKg, int? RestSecondsMin, int? RestSecondsMax,
    int? RestSecondsFailure, bool SupersetWithNext, string? Notes, string ProgressionType, string ProgressionStrategy,
    decimal? ProgressionAmountKg, string TargetType, int? TargetSeconds, decimal? TargetDistanceMeters)
{
    public string? Equipment { get; init; }

    /// <summary>How a set is recorded: WeightReps, Reps, Time or Distance.</summary>
    public string Tracking => ExerciseTracking.For(Category, Equipment, TargetType, ExerciseName);
}
public record WorkoutTemplateDto(Guid Id, Guid? UserId, string Name, string? ProgramName, int SessionOrder, string? Notes,
    bool IsBuiltIn, int SortOrder, IReadOnlyList<WorkoutTemplateExerciseDto> Exercises)
{
    /// <summary>The day the person last logged a workout from it.</summary>
    public DateOnly? LastLoggedOn { get; init; }

    /// <summary>
    /// The session of its program that comes next: the one after the session logged last, or the
    /// first. A template outside a program is always next.
    /// </summary>
    public bool IsNext { get; init; }
}
public record GetWorkoutTemplatesQuery : IRequest<IReadOnlyList<WorkoutTemplateDto>>;
public sealed class GetWorkoutTemplatesQueryHandler : IRequestHandler<GetWorkoutTemplatesQuery, IReadOnlyList<WorkoutTemplateDto>>
{
    private readonly IMizanDbContext _context; private readonly ICurrentUserService _currentUser;
    public GetWorkoutTemplatesQueryHandler(IMizanDbContext context, ICurrentUserService currentUser) { _context = context; _currentUser = currentUser; }
    public async Task<IReadOnlyList<WorkoutTemplateDto>> Handle(GetWorkoutTemplatesQuery request, CancellationToken ct)
    {
        var userId = _currentUser.UserId ?? throw new UnauthorizedAccessException();
        var templates = await _context.WorkoutTemplates.Where(t => t.IsBuiltIn || t.UserId == userId).OrderBy(t => t.SortOrder).ThenBy(t => t.Name)
            .Select(t => new WorkoutTemplateDto(t.Id, t.UserId, t.Name, t.ProgramName, t.SessionOrder, t.Notes, t.IsBuiltIn, t.SortOrder,
                t.Exercises.OrderBy(e => e.SortOrder).Select(e => new WorkoutTemplateExerciseDto(e.Id, e.ExerciseId, e.Exercise.Name,
                    e.Exercise.Category, e.Exercise.MuscleGroup, e.SortOrder, e.Sets, e.RepsPerSet, e.TargetWeightKg,
                    e.RestSecondsMin, e.RestSecondsMax, e.RestSecondsFailure, e.SupersetWithNext, e.Notes,
                    e.ProgressionType, e.ProgressionStrategy, e.ProgressionAmountKg, e.TargetType, e.TargetSeconds,
                    e.TargetDistanceMeters)
                { Equipment = e.Exercise.Equipment }).ToList())).ToListAsync(ct);
        var ids = templates.Select(t => t.Id).ToList();
        var logged = await _context.Workouts.AsNoTracking()
            .Where(w => w.UserId == userId && w.TemplateId != null && ids.Contains(w.TemplateId.Value))
            .GroupBy(w => w.TemplateId!.Value)
            .Select(g => new { TemplateId = g.Key, Last = g.Max(w => w.WorkoutDate), LastCreated = g.Max(w => w.CreatedAt) })
            .ToDictionaryAsync(x => x.TemplateId, ct);
        var next = templates
            .GroupBy(t => (t.IsBuiltIn, Program: t.ProgramName?.Trim().ToLowerInvariant()))
            .Where(g => g.Key.Program is not null)
            .Select(g => ProgramRotation.Next(
                g.Select(t => (t.Id, t.SessionOrder)).ToList(),
                g.Where(t => logged.ContainsKey(t.Id))
                    .OrderByDescending(t => logged[t.Id].Last).ThenByDescending(t => logged[t.Id].LastCreated)
                    .Select(t => (Guid?)t.Id).FirstOrDefault()))
            .Where(id => id.HasValue).Select(id => id!.Value).ToHashSet();
        return templates.Select(t => t with
        {
            LastLoggedOn = logged.TryGetValue(t.Id, out var last) ? last.Last : null,
            IsNext = string.IsNullOrWhiteSpace(t.ProgramName) || next.Contains(t.Id),
        }).ToList();
    }
}

/// <summary>Where a planned weight comes from.</summary>
public static class PlannedWeightSource
{
    /// <summary>The last workout logged with the template, with the template's progression applied.</summary>
    public const string LastSession = "last_session";
    /// <summary>An earlier workout of the template, because the last one has no weight for the exercise.</summary>
    public const string EarlierSession = "earlier_session";
    public const string TemplateTarget = "template_target";
    public const string None = "none";
}

/// <param name="WeightKg">Null when nothing says which weight to use; never a made-up 0.</param>
public record PlannedSetDto(int SetNumber, int? TargetReps, decimal? WeightKg, int? TargetSeconds, decimal? TargetDistanceMeters);
public record NextSessionExerciseDto(Guid ExerciseId, string Name, string Category, string? Notes, bool SupersetWithNext,
    int? RestSecondsMin, int? RestSecondsMax, int? RestSecondsFailure, IReadOnlyList<PlannedSetDto> Sets)
{
    public string TargetType { get; init; } = "Reps";
    public string? MuscleGroup { get; init; }

    /// <summary>How a set is recorded: WeightReps, Reps, Time or Distance.</summary>
    public string Tracking { get; init; } = ExerciseTracking.WeightReps;

    /// <summary>Where the weights come from: last_session, earlier_session, template_target or none.</summary>
    public string WeightSource { get; init; } = PlannedWeightSource.None;
}
public record NextSessionDto(Guid TemplateId, string Name, string? ProgramName, IReadOnlyList<NextSessionExerciseDto> Exercises)
{
    /// <summary>Names the lifts that have no weight to plan with and says what to do; null when every lift has one.</summary>
    public string? WeightNote
    {
        get
        {
            var names = Exercises.Where(e => e.Tracking == ExerciseTracking.WeightReps && e.WeightSource == PlannedWeightSource.None)
                .Select(e => e.Name).Distinct().ToList();
            return names.Count == 0
                ? null
                : $"No weight is known yet for {string.Join(", ", names)}. Choose one before the first set, or set a target weight in the template.";
        }
    }
}
public record GetNextTemplateSessionQuery(Guid Id) : IRequest<NextSessionDto?>;
public sealed class GetNextTemplateSessionQueryHandler : IRequestHandler<GetNextTemplateSessionQuery, NextSessionDto?>
{
    private readonly IMizanDbContext _context; private readonly ICurrentUserService _currentUser;
    public GetNextTemplateSessionQueryHandler(IMizanDbContext context, ICurrentUserService currentUser) { _context = context; _currentUser = currentUser; }
    public async Task<NextSessionDto?> Handle(GetNextTemplateSessionQuery request, CancellationToken ct)
    {
        var userId = _currentUser.UserId ?? throw new UnauthorizedAccessException();
        var template = await _context.WorkoutTemplates.AsNoTracking().Include(t => t.Exercises).ThenInclude(e => e.Exercise)
            .FirstOrDefaultAsync(t => t.Id == request.Id && (t.IsBuiltIn || t.UserId == userId), ct);
        if (template is null) return null;
        var last = await _context.Workouts.AsNoTracking().Include(w => w.Exercises).ThenInclude(e => e.Sets)
            .Where(w => w.UserId == userId && w.TemplateId == template.Id).OrderByDescending(w => w.WorkoutDate).ThenByDescending(w => w.CreatedAt).FirstOrDefaultAsync(ct);
        var earlier = last is null ? [] : await EarlierAsync(userId, template, last, ct);
        var result = new List<NextSessionExerciseDto>();
        // An exercise can appear more than once in a template (a move early and again as a cool-down).
        // The nth copy in the template follows the nth copy in the last workout.
        var seen = new Dictionary<Guid, int>();
        foreach (var exercise in template.Exercises.OrderBy(e => e.SortOrder))
        {
            var occurrence = seen.TryGetValue(exercise.ExerciseId, out var count) ? count : 0;
            seen[exercise.ExerciseId] = occurrence + 1;
            var fromLast = Lifted(last, exercise.ExerciseId, occurrence);
            var previous = fromLast ?? earlier.Select(w => Lifted(w, exercise.ExerciseId, occurrence)).FirstOrDefault(e => e is not null);
            var source = fromLast is not null ? PlannedWeightSource.LastSession
                : previous is not null ? PlannedWeightSource.EarlierSession
                : exercise.TargetWeightKg.HasValue ? PlannedWeightSource.TemplateTarget
                : PlannedWeightSource.None;
            var weights = Weights(exercise, previous);
            result.Add(new NextSessionExerciseDto(exercise.ExerciseId, exercise.Exercise.Name, exercise.Exercise.Category, exercise.Notes,
                exercise.SupersetWithNext, exercise.RestSecondsMin, exercise.RestSecondsMax, exercise.RestSecondsFailure,
                Enumerable.Range(0, exercise.Sets).Select(index => new PlannedSetDto(index + 1, exercise.RepsPerSet, weights?[index], exercise.TargetSeconds, exercise.TargetDistanceMeters)).ToList())
            {
                TargetType = exercise.TargetType,
                MuscleGroup = exercise.Exercise.MuscleGroup,
                Tracking = ExerciseTracking.For(exercise.Exercise.Category, exercise.Exercise.Equipment, exercise.TargetType, exercise.Exercise.Name),
                WeightSource = source,
            });
        }
        return new NextSessionDto(template.Id, template.Name, template.ProgramName, result);
    }

    /// <summary>The nth copy of the exercise in a workout, when a weight was logged for it.</summary>
    private static WorkoutExercise? Lifted(Workout? workout, Guid exerciseId, int occurrence) =>
        workout?.Exercises.Where(e => e.ExerciseId == exerciseId).OrderBy(e => e.SortOrder).ElementAtOrDefault(occurrence) is { } copy
        && Planned(copy).Any(s => s.WeightKg > 0) ? copy : null;

    /// <summary>The sets the next session follows: a warm-up or a drop was not part of the plan.</summary>
    private static List<ExerciseSet> Planned(WorkoutExercise exercise) =>
        exercise.Sets.Where(s => SetKind.IsPlanned(s.Kind)).OrderBy(s => s.SetNumber).ToList();

    /// <summary>One weight for each planned set, or null when there is nothing to take one from.</summary>
    private static decimal[]? Weights(WorkoutTemplateExercise exercise, WorkoutExercise? previous)
    {
        if (previous is null)
            return exercise.TargetWeightKg is { } target ? Enumerable.Repeat(target, exercise.Sets).ToArray() : null;

        var sets = Planned(previous);
        var logged = sets.Select(s => s.WeightKg ?? exercise.TargetWeightKg ?? 0).ToArray();
        var weights = Enumerable.Range(0, exercise.Sets).Select(i => logged[Math.Min(i, logged.Length - 1)]).ToArray();
        var succeeded = sets.Count == exercise.Sets && sets.All(s => s.Completed && (!exercise.RepsPerSet.HasValue || s.Reps >= exercise.RepsPerSet));
        return succeeded ? WorkoutProgression.Apply(weights, exercise.ProgressionType, exercise.ProgressionAmountKg ?? 0, exercise.ProgressionStrategy).ToArray() : weights;
    }

    /// <summary>
    /// Earlier workouts of the template, newest first, that logged a weight for an exercise the last one has no weight
    /// for (#194). Only the newest <see cref="EarlierWorkouts"/> are read.
    /// </summary>
    private async Task<List<Workout>> EarlierAsync(Guid userId, WorkoutTemplate template, Workout last, CancellationToken ct)
    {
        var missing = template.Exercises.GroupBy(e => e.ExerciseId)
            .Where(g => Lifted(last, g.Key, g.Count() - 1) is null)
            .Select(g => g.Key).ToList();
        if (missing.Count == 0) return [];
        return await _context.Workouts.AsNoTracking().Include(w => w.Exercises).ThenInclude(e => e.Sets)
            .Where(w => w.UserId == userId && w.TemplateId == template.Id && w.Id != last.Id
                && w.Exercises.Any(e => missing.Contains(e.ExerciseId) && e.Sets.Any(s => s.WeightKg > 0 && s.Kind != SetKind.WarmUp && s.Kind != SetKind.Drop)))
            .OrderByDescending(w => w.WorkoutDate).ThenByDescending(w => w.CreatedAt)
            .Take(EarlierWorkouts).ToListAsync(ct);
    }

    private const int EarlierWorkouts = 20;
}

/// <summary>
/// One workout of an exercise: its heaviest set, estimated one-rep max, and its best in the measure
/// <see cref="PersonalRecords.Best"/> picks (kg, reps in a set, metres or seconds).
/// </summary>
public record ExercisePoint(DateOnly Date, decimal TopWeightKg, decimal EstimatedOneRepMax, bool IsPersonalRecord)
{
    public string Measure { get; init; } = RecordMeasure.Weight;
    public decimal Best { get; init; }

    /// <summary>
    /// The points of one exercise, oldest first. <paramref name="history"/> is the person's whole history in it,
    /// so that a record is judged against workouts outside <paramref name="sets"/> too.
    /// </summary>
    public static IReadOnlyList<ExercisePoint> For(IEnumerable<CountedSet> sets, IEnumerable<WorkoutBest> history)
    {
        var bests = history.ToDictionary(best => best.WorkoutId);
        var records = PersonalRecords.Find(bests.Values).Select(best => best.WorkoutId).ToHashSet();
        return sets.GroupBy(set => (set.WorkoutDate, set.WorkoutCreatedAt, set.WorkoutId)).OrderBy(workout => workout.Key).Select(workout =>
        {
            var best = bests.GetValueOrDefault(workout.Key.WorkoutId);
            return new ExercisePoint(workout.Key.WorkoutDate, workout.Max(set => set.WeightKg ?? 0),
                Mizan.Domain.OneRepMax.Best(workout.Select(set => (set.WeightKg, set.Reps))), records.Contains(workout.Key.WorkoutId))
            {
                Measure = best?.Measure ?? RecordMeasure.Weight,
                Best = best?.Value ?? 0,
            };
        }).ToList();
    }
}
public record ExerciseStatsDto(Guid ExerciseId, string Name, IReadOnlyList<ExercisePoint> Points)
{
    public string? MuscleGroup { get; init; }
}
public record HeaviestLiftDto(Guid ExerciseId, string Name, decimal WeightKg, DateOnly Date);

/// <summary>Completed sets of a muscle group, warm-ups left out: in the whole range, and a week on average.</summary>
public record MuscleGroupSetsDto(string MuscleGroup, int Sets)
{
    public decimal SetsPerWeek { get; init; }
}
public record WorkoutStatsDto(decimal WorkoutsPerWeek, decimal SetsPerWeek, decimal AverageSessionMinutes, decimal TotalVolumeKg,
    int PersonalRecordCount, HeaviestLiftDto? HeaviestLift, decimal MaxSessionVolume, IReadOnlyList<ExerciseStatsDto> PerExercise,
    IReadOnlyList<MuscleGroupSetsDto> PerMuscleGroup)
{
    public DateOnly From { get; init; }
    public DateOnly To { get; init; }
}
public record GetWorkoutStatsQuery(DateOnly? From = null, DateOnly? To = null) : IRequest<WorkoutStatsDto>;
public sealed class GetWorkoutStatsQueryHandler : IRequestHandler<GetWorkoutStatsQuery, WorkoutStatsDto>
{
    private readonly IMizanDbContext _context; private readonly ICurrentUserService _currentUser;
    public GetWorkoutStatsQueryHandler(IMizanDbContext context, ICurrentUserService currentUser) { _context = context; _currentUser = currentUser; }
    public async Task<WorkoutStatsDto> Handle(GetWorkoutStatsQuery request, CancellationToken ct)
    {
        var userId = _currentUser.UserId ?? throw new UnauthorizedAccessException();
        var to = request.To ?? DateOnly.FromDateTime(DateTime.UtcNow); var from = request.From ?? to.AddDays(-89);
        var workouts = await _context.Workouts.AsNoTracking().Where(w => w.UserId == userId && w.WorkoutDate >= from && w.WorkoutDate <= to)
            .Include(w => w.Exercises).ThenInclude(e => e.Exercise).Include(w => w.Exercises).ThenInclude(e => e.Sets).ToListAsync(ct);
        var days = Math.Max(1, to.DayNumber - from.DayNumber + 1); var weeks = Math.Max(1m, days / 7m);
        var allSets = workouts.SelectMany(w => w.Exercises.SelectMany(e => e.Sets.Select(s => (w, e, s)))).Where(x => SetKind.Counts(x.s.Completed, x.s.Kind)).ToList();
        var volume = allSets.Sum(x => (x.s.WeightKg ?? 0) * (x.s.Reps ?? 0));
        var heaviest = allSets.Where(x => x.s.WeightKg > 0).OrderByDescending(x => x.s.WeightKg).Select(x => new HeaviestLiftDto(x.e.ExerciseId, x.e.Exercise.Name, x.s.WeightKg!.Value, x.w.WorkoutDate)).FirstOrDefault();

        // Records are judged against the whole history, so a best set before the range still counts as the bar.
        var exerciseIds = allSets.Select(x => x.e.ExerciseId).Distinct().ToList();
        var history = await WorkoutBests.ForUserAsync(_context, userId, exerciseIds, ct);
        var records = PersonalRecords.Find(history).Select(best => (best.ExerciseId, best.WorkoutId, best.Measure)).ToHashSet();
        var inRange = workouts.Select(w => w.Id).ToHashSet();
        var personalRecordCount = records.Count(record => inRange.Contains(record.WorkoutId));

        var perExercise = allSets.GroupBy(x => new { x.e.ExerciseId, x.e.Exercise.Name, x.e.Exercise.MuscleGroup }).Select(group =>
        {
            var points = ExercisePoint.For(
                group.Select(x => new CountedSet(x.e.ExerciseId, x.w.Id, x.w.WorkoutDate, x.w.CreatedAt, x.s.WeightKg, x.s.Reps)),
                history.Where(best => best.ExerciseId == group.Key.ExerciseId));
            return new ExerciseStatsDto(group.Key.ExerciseId, group.Key.Name, points) { MuscleGroup = group.Key.MuscleGroup };
        }).OrderByDescending(exercise => exercise.Points.Count).ThenBy(exercise => exercise.Name).ToList();
        var muscle = allSets.Where(x => !string.IsNullOrWhiteSpace(x.e.Exercise.MuscleGroup)).GroupBy(x => x.e.Exercise.MuscleGroup!)
            .Select(g => new MuscleGroupSetsDto(g.Key, g.Count()) { SetsPerWeek = Math.Round(g.Count() / weeks, 1) })
            .OrderByDescending(g => g.Sets).ToList();
        var maxSession = workouts.Select(w => w.Exercises.SelectMany(e => e.Sets).Where(s => SetKind.Counts(s.Completed, s.Kind)).Sum(s => (s.WeightKg ?? 0) * (s.Reps ?? 0))).DefaultIfEmpty(0).Max();
        // A session without a duration says nothing about length, so it is left out of the average.
        var timed = workouts.Where(w => w.DurationMinutes is > 0).ToList();
        return new WorkoutStatsDto(Math.Round(workouts.Count / weeks, 2), Math.Round(allSets.Count / weeks, 2),
            timed.Count == 0 ? 0 : Math.Round((decimal)timed.Average(w => w.DurationMinutes!.Value), 1),
            volume, personalRecordCount, heaviest, maxSession, perExercise, muscle)
        { From = from, To = to };
    }
}

public record GetClientWorkoutsQuery(Guid ClientId, int Page = 1, int PageSize = 20) : IRequest<Common.PagedResult<WorkoutSummaryDto>>;
public sealed class GetClientWorkoutsQueryHandler : IRequestHandler<GetClientWorkoutsQuery, Common.PagedResult<WorkoutSummaryDto>>
{
    private readonly ITrainerAuthorizationService _authorization;
    private readonly IResourceAccess _access;
    private readonly IMediator _mediator;

    public GetClientWorkoutsQueryHandler(ITrainerAuthorizationService authorization, IResourceAccess access, IMediator mediator)
    {
        _authorization = authorization;
        _access = access;
        _mediator = mediator;
    }

    public async Task<Common.PagedResult<WorkoutSummaryDto>> Handle(GetClientWorkoutsQuery request, CancellationToken ct)
    {
        var relationship = await _authorization.GetRelationshipForCurrentTrainerAndClientAsync(request.ClientId, true, ct);
        await _access.EnsureCoachReadsAsync(relationship.TrainerId, request.ClientId, DataAxis.Training, "Workout access is disabled", ct);
        return await _mediator.Send(new GetWorkoutsQuery { UserId = request.ClientId, Page = request.Page, PageSize = request.PageSize }, ct);
    }
}
