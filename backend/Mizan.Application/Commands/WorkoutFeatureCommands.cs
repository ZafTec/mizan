using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Mizan.Application.Exceptions;
using Mizan.Application.Interfaces;
using Mizan.Domain;
using Mizan.Domain.Entities;
using Mizan.Contracts.Workouts;

namespace Mizan.Application.Commands;

public record DeleteWorkoutCommand(Guid Id) : IRequest;
public sealed class DeleteWorkoutCommandHandler : IRequestHandler<DeleteWorkoutCommand>
{
    private readonly IMizanDbContext _context;
    private readonly ICurrentUserService _currentUser;
    public DeleteWorkoutCommandHandler(IMizanDbContext context, ICurrentUserService currentUser) { _context = context; _currentUser = currentUser; }
    public async Task Handle(DeleteWorkoutCommand request, CancellationToken ct)
    {
        var userId = _currentUser.UserId ?? throw new UnauthorizedAccessException();
        var workout = await _context.Workouts.FirstOrDefaultAsync(w => w.Id == request.Id && w.UserId == userId, ct)
            ?? throw new EntityNotFoundException("Workout not found");
        _context.Workouts.Remove(workout);
        await _context.SaveChangesAsync(ct);
    }
}

public record UpdateWorkoutCommand : WorkoutBody, IRequest
{
    public Guid Id { get; init; }
}

public sealed class UpdateWorkoutCommandValidator : WorkoutBodyValidator<UpdateWorkoutCommand>
{
    public UpdateWorkoutCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
    }
}

public sealed class UpdateWorkoutCommandHandler : IRequestHandler<UpdateWorkoutCommand>
{
    private readonly IMizanDbContext _context;
    private readonly ICurrentUserService _currentUser;
    public UpdateWorkoutCommandHandler(IMizanDbContext context, ICurrentUserService currentUser) { _context = context; _currentUser = currentUser; }
    public async Task Handle(UpdateWorkoutCommand request, CancellationToken ct)
    {
        var userId = _currentUser.UserId ?? throw new UnauthorizedAccessException();
        var workout = await _context.Workouts.Include(w => w.Exercises).ThenInclude(e => e.Sets)
            .FirstOrDefaultAsync(w => w.Id == request.Id && w.UserId == userId, ct)
            ?? throw new EntityNotFoundException("Workout not found");
        if (request.TemplateId.HasValue && !await _context.WorkoutTemplates.AnyAsync(
                t => t.Id == request.TemplateId && (t.IsBuiltIn || t.UserId == userId), ct))
            throw new DomainValidationException("Workout template is invalid or inaccessible");
        var ids = request.Exercises.Select(e => e.ExerciseId).Distinct().ToArray();
        var valid = await _context.Exercises.CountAsync(e => ids.Contains(e.Id) && (!e.IsCustom || e.CreatedByUserId == userId), ct);
        if (valid != ids.Length) throw new DomainValidationException("One or more exercises are invalid");

        // The old exercises (and their sets) are removed and the new ones added as rows of their own. Swapping
        // the navigation collection as well made EF delete the old rows twice, which failed every edit of a
        // workout that already had exercises.
        _context.WorkoutExercises.RemoveRange(workout.Exercises.ToList());
        workout.Name = request.Name;
        workout.WorkoutDate = request.WorkoutDate;
        workout.TemplateId = request.TemplateId;
        workout.BodyweightKg = request.BodyweightKg;
        workout.StartedAt = request.StartedAt;
        workout.CompletedAt = request.CompletedAt;
        workout.DurationMinutes = request.DurationMinutes ?? Mizan.Domain.WorkoutDuration.Minutes(request.StartedAt, request.CompletedAt);
        workout.CaloriesBurned = request.CaloriesBurned;
        workout.Notes = request.Notes;
        var replacement = request.Exercises.Select((exercise, index) => new WorkoutExercise
        {
            Id = Guid.NewGuid(),
            WorkoutId = workout.Id,
            ExerciseId = exercise.ExerciseId,
            SortOrder = index,
            Notes = exercise.Notes,
            SupersetWithNext = exercise.SupersetWithNext,
            Sets = exercise.Sets.Select((set, setIndex) => new ExerciseSet
            {
                Id = Guid.NewGuid(),
                SetNumber = setIndex + 1,
                Reps = set.Reps,
                WeightKg = set.WeightKg,
                DurationSeconds = set.DurationSeconds,
                DistanceMeters = set.DistanceMeters,
                ResistanceLevel = set.ResistanceLevel,
                InclinePercent = set.InclinePercent,
                Steps = set.Steps,
                Completed = set.Completed,
                Kind = set.Kind ?? SetKind.Working,
                Rpe = set.Rpe,
                CompletedAt = set.CompletedAt
            }).ToList()
        }).ToList();
        _context.WorkoutExercises.AddRange(replacement);
        await _context.SaveChangesAsync(ct);
    }
}

public record SaveWorkoutDraftCommand(string Payload) : IRequest;
public sealed class SaveWorkoutDraftCommandValidator : AbstractValidator<SaveWorkoutDraftCommand>
{
    public SaveWorkoutDraftCommandValidator() => RuleFor(x => x.Payload).NotEmpty().MaximumLength(1_000_000)
        .Custom((payload, context) => { if (ShapeProblem(payload) is { } problem) context.AddFailure(nameof(SaveWorkoutDraftCommand.Payload), problem); });

    /// <summary>
    /// The draft is the Mizan app's workout in progress, kept as JSON so the app can grow fields
    /// freely. Its frame is fixed: an object whose exercises are objects, each with an exerciseId
    /// and a list of set objects. Anything else could not be resumed, so it is refused here.
    /// </summary>
    internal static string? ShapeProblem(string? payload)
    {
        if (string.IsNullOrWhiteSpace(payload)) return null;
        System.Text.Json.JsonDocument document;
        try { document = System.Text.Json.JsonDocument.Parse(payload); }
        catch (System.Text.Json.JsonException) { return "Payload must be valid JSON."; }
        using (document)
        {
            var root = document.RootElement;
            if (root.ValueKind != System.Text.Json.JsonValueKind.Object) return "Payload must be a JSON object with an exercises list.";
            if (!root.TryGetProperty("exercises", out var exercises) || exercises.ValueKind != System.Text.Json.JsonValueKind.Array)
                return "Payload.exercises must be a list.";
            var index = 0;
            foreach (var exercise in exercises.EnumerateArray())
            {
                if (exercise.ValueKind != System.Text.Json.JsonValueKind.Object) return $"Payload.exercises[{index}] must be an object.";
                if (!exercise.TryGetProperty("exerciseId", out var id) || id.ValueKind != System.Text.Json.JsonValueKind.String || !Guid.TryParse(id.GetString(), out _))
                    return $"Payload.exercises[{index}].exerciseId must be an exercise id.";
                if (!exercise.TryGetProperty("sets", out var sets) || sets.ValueKind != System.Text.Json.JsonValueKind.Array)
                    return $"Payload.exercises[{index}].sets must be a list.";
                if (sets.EnumerateArray().Any(set => set.ValueKind != System.Text.Json.JsonValueKind.Object))
                    return $"Payload.exercises[{index}].sets must hold set objects.";
                index++;
            }
            return null;
        }
    }
}
public sealed class SaveWorkoutDraftCommandHandler : IRequestHandler<SaveWorkoutDraftCommand>
{
    private readonly IMizanDbContext _context; private readonly ICurrentUserService _currentUser;
    public SaveWorkoutDraftCommandHandler(IMizanDbContext context, ICurrentUserService currentUser) { _context = context; _currentUser = currentUser; }
    public async Task Handle(SaveWorkoutDraftCommand request, CancellationToken ct)
    {
        var userId = _currentUser.UserId ?? throw new UnauthorizedAccessException();
        var draft = await _context.WorkoutDrafts.FirstOrDefaultAsync(d => d.UserId == userId, ct);
        if (draft is null) _context.WorkoutDrafts.Add(new WorkoutDraft { UserId = userId, Payload = request.Payload, UpdatedAt = DateTime.UtcNow });
        else { draft.Payload = request.Payload; draft.UpdatedAt = DateTime.UtcNow; }
        await _context.SaveChangesAsync(ct);
    }
}

public record DeleteWorkoutDraftCommand : IRequest;
public sealed class DeleteWorkoutDraftCommandHandler : IRequestHandler<DeleteWorkoutDraftCommand>
{
    private readonly IMizanDbContext _context; private readonly ICurrentUserService _currentUser;
    public DeleteWorkoutDraftCommandHandler(IMizanDbContext context, ICurrentUserService currentUser) { _context = context; _currentUser = currentUser; }
    public async Task Handle(DeleteWorkoutDraftCommand request, CancellationToken ct)
    {
        var userId = _currentUser.UserId ?? throw new UnauthorizedAccessException();
        await _context.WorkoutDrafts.Where(d => d.UserId == userId).ExecuteDeleteAsync(ct);
    }
}

public record WorkoutTemplateExerciseInput(
    Guid ExerciseId, int SortOrder, int Sets, int? RepsPerSet, decimal? TargetWeightKg,
    int? RestSecondsMin, int? RestSecondsMax, int? RestSecondsFailure, bool SupersetWithNext,
    string? Notes, string ProgressionType, string ProgressionStrategy, decimal? ProgressionAmountKg,
    string TargetType, int? TargetSeconds, decimal? TargetDistanceMeters);

public record SaveWorkoutTemplateCommand : IRequest<Guid>
{
    public Guid? Id { get; init; }
    public string Name { get; init; } = string.Empty;
    public string? ProgramName { get; init; }
    public int SessionOrder { get; init; }
    public string? Notes { get; init; }
    public int SortOrder { get; init; }
    public bool IsBuiltIn { get; init; }
    public List<WorkoutTemplateExerciseInput> Exercises { get; init; } = [];
}
public sealed class SaveWorkoutTemplateCommandValidator : AbstractValidator<SaveWorkoutTemplateCommand>
{
    public SaveWorkoutTemplateCommandValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Notes).MaximumLength(500);
        // A change that leaves out the exercises keeps the ones the template has.
        RuleFor(x => x.Exercises).NotEmpty().When(x => x.Id is null);
        RuleFor(x => x.Exercises).Must(x => x.Count <= 30);
        RuleForEach(x => x.Exercises).ChildRules(exercise =>
        {
            exercise.RuleFor(x => x.ExerciseId).NotEmpty();
            exercise.RuleFor(x => x.Sets).InclusiveBetween(1, 50);
            exercise.RuleFor(x => x.ProgressionType)
                .Must(value => new[] { "None", "IncreaseAllEvenly", "IncreaseLowestSet" }.Contains(value, StringComparer.OrdinalIgnoreCase));
            exercise.RuleFor(x => x.ProgressionStrategy)
                .Must(value => new[] { "first", "middle", "last", "all" }.Contains(value, StringComparer.OrdinalIgnoreCase));
            exercise.RuleFor(x => x.TargetType)
                .Must(value => TemplateTargets.Normalize(value) is not null)
                .WithMessage("targetType must be Reps, Time or Distance.");
            exercise.RuleFor(x => x.RepsPerSet).InclusiveBetween(1, 1_000).When(x => x.RepsPerSet.HasValue);
            exercise.RuleFor(x => x.TargetSeconds).NotNull().InclusiveBetween(1, 86_400)
                .When(x => string.Equals(x.TargetType, "Time", StringComparison.OrdinalIgnoreCase))
                .WithMessage("A Time target needs targetSeconds, 1 to 86,400.");
            exercise.RuleFor(x => x.TargetDistanceMeters).NotNull().InclusiveBetween(1, 1_000_000)
                .When(x => string.Equals(x.TargetType, "Distance", StringComparison.OrdinalIgnoreCase))
                .WithMessage("A Distance target needs targetDistanceMeters, 1 to 1,000,000.");
            exercise.RuleFor(x => x.TargetWeightKg).InclusiveBetween(0, 1_000).When(x => x.TargetWeightKg.HasValue);
            exercise.RuleFor(x => x.ProgressionAmountKg).InclusiveBetween(0, 100).When(x => x.ProgressionAmountKg.HasValue);
            exercise.RuleFor(x => x.RestSecondsMin).InclusiveBetween(0, 3_600).When(x => x.RestSecondsMin.HasValue);
            exercise.RuleFor(x => x.RestSecondsMax).InclusiveBetween(0, 3_600).When(x => x.RestSecondsMax.HasValue);
            exercise.RuleFor(x => x.RestSecondsFailure).InclusiveBetween(0, 3_600).When(x => x.RestSecondsFailure.HasValue);
            exercise.RuleFor(x => x).Must(x => x.RestSecondsMin <= x.RestSecondsMax)
                .When(x => x.RestSecondsMin.HasValue && x.RestSecondsMax.HasValue)
                .WithMessage("restSecondsMin must not be more than restSecondsMax.");
            exercise.RuleFor(x => x.Notes).MaximumLength(500);
        });
    }
}
public sealed class SaveWorkoutTemplateCommandHandler : IRequestHandler<SaveWorkoutTemplateCommand, Guid>
{
    private readonly IMizanDbContext _context; private readonly ICurrentUserService _currentUser;
    public SaveWorkoutTemplateCommandHandler(IMizanDbContext context, ICurrentUserService currentUser) { _context = context; _currentUser = currentUser; }
    public async Task<Guid> Handle(SaveWorkoutTemplateCommand request, CancellationToken ct)
    {
        var userId = _currentUser.UserId ?? throw new UnauthorizedAccessException();
        var exerciseIds = request.Exercises.Select(exercise => exercise.ExerciseId).Distinct().ToArray();
        var accessibleExerciseCount = await _context.Exercises.CountAsync(
            exercise => exerciseIds.Contains(exercise.Id) && (!exercise.IsCustom || exercise.CreatedByUserId == userId),
            ct);
        if (accessibleExerciseCount != exerciseIds.Length)
        {
            throw new DomainValidationException("One or more exercises are invalid or inaccessible");
        }

        WorkoutTemplate template;
        if (request.Id.HasValue)
        {
            template = await _context.WorkoutTemplates.Include(t => t.Exercises).FirstOrDefaultAsync(t => t.Id == request.Id && (t.UserId == userId || (_currentUser.IsInRole("admin") && t.IsBuiltIn)), ct)
                ?? throw new EntityNotFoundException("Template not found");
            if (request.Exercises.Count > 0)
            {
                // Remove the old rows and add the new ones explicitly: a new row with a key set
                // reads to EF Core as an existing row, so replacing the collection sent an UPDATE
                // for rows that did not exist (#179).
                _context.WorkoutTemplateExercises.RemoveRange(template.Exercises);
                _context.WorkoutTemplateExercises.AddRange(Ordered(request.Exercises).Select((e, i) => Map(template.Id, e, i)));
            }
        }
        else
        {
            template = new WorkoutTemplate { Id = Guid.NewGuid(), UserId = request.IsBuiltIn && _currentUser.IsInRole("admin") ? null : userId, CreatedAt = DateTime.UtcNow };
            _context.WorkoutTemplates.Add(template);
        }
        template.Name = request.Name; template.ProgramName = request.ProgramName; template.SessionOrder = request.SessionOrder;
        template.Notes = request.Notes; template.SortOrder = request.SortOrder; template.IsBuiltIn = request.IsBuiltIn && _currentUser.IsInRole("admin"); template.UpdatedAt = DateTime.UtcNow;
        if (!request.Id.HasValue)
            template.Exercises = Ordered(request.Exercises).Select((e, i) => Map(template.Id, e, i)).ToList();
        await _context.SaveChangesAsync(ct);
        return template.Id;
    }
    /// <summary>
    /// The exercises in the order they were sent, unless the caller numbered them: a list sent with
    /// every sortOrder at 0 (left out) keeps its own order instead of an arbitrary one.
    /// </summary>
    private static IEnumerable<WorkoutTemplateExerciseInput> Ordered(List<WorkoutTemplateExerciseInput> exercises) =>
        exercises.Select((e, i) => (e, i)).OrderBy(x => x.e.SortOrder).ThenBy(x => x.i).Select(x => x.e);

    private static WorkoutTemplateExercise Map(Guid templateId, WorkoutTemplateExerciseInput e, int position) => new()
    {
        Id = Guid.NewGuid(),
        TemplateId = templateId,
        ExerciseId = e.ExerciseId,
        SortOrder = position,
        Sets = e.Sets,
        RepsPerSet = e.RepsPerSet,
        TargetWeightKg = e.TargetWeightKg,
        RestSecondsMin = e.RestSecondsMin,
        RestSecondsMax = e.RestSecondsMax,
        RestSecondsFailure = e.RestSecondsFailure,
        SupersetWithNext = e.SupersetWithNext,
        Notes = e.Notes,
        ProgressionType = new[] { "None", "IncreaseAllEvenly", "IncreaseLowestSet" }.First(t => t.Equals(e.ProgressionType, StringComparison.OrdinalIgnoreCase)),
        ProgressionStrategy = e.ProgressionStrategy.ToLowerInvariant(),
        ProgressionAmountKg = e.ProgressionAmountKg,
        TargetType = TemplateTargets.Normalize(e.TargetType) ?? "Reps",
        TargetSeconds = e.TargetSeconds,
        TargetDistanceMeters = e.TargetDistanceMeters
    };
}

public record DeleteWorkoutTemplateCommand(Guid Id) : IRequest;
public sealed class DeleteWorkoutTemplateCommandHandler : IRequestHandler<DeleteWorkoutTemplateCommand>
{
    private readonly IMizanDbContext _context; private readonly ICurrentUserService _currentUser;
    public DeleteWorkoutTemplateCommandHandler(IMizanDbContext context, ICurrentUserService currentUser) { _context = context; _currentUser = currentUser; }
    public async Task Handle(DeleteWorkoutTemplateCommand request, CancellationToken ct)
    {
        var userId = _currentUser.UserId ?? throw new UnauthorizedAccessException();
        var template = await _context.WorkoutTemplates.FirstOrDefaultAsync(t => t.Id == request.Id && (t.UserId == userId || (_currentUser.IsInRole("admin") && t.IsBuiltIn)), ct)
            ?? throw new EntityNotFoundException("Template not found");
        _context.WorkoutTemplates.Remove(template); await _context.SaveChangesAsync(ct);
    }
}

public record DuplicateWorkoutTemplateCommand(Guid Id) : IRequest<Guid>;
public sealed class DuplicateWorkoutTemplateCommandHandler : IRequestHandler<DuplicateWorkoutTemplateCommand, Guid>
{
    private readonly IMizanDbContext _context; private readonly ICurrentUserService _currentUser;
    public DuplicateWorkoutTemplateCommandHandler(IMizanDbContext context, ICurrentUserService currentUser) { _context = context; _currentUser = currentUser; }
    public async Task<Guid> Handle(DuplicateWorkoutTemplateCommand request, CancellationToken ct)
    {
        var userId = _currentUser.UserId ?? throw new UnauthorizedAccessException();
        var source = await _context.WorkoutTemplates.AsNoTracking().Include(t => t.Exercises).FirstOrDefaultAsync(t => t.Id == request.Id && (t.IsBuiltIn || t.UserId == userId), ct)
            ?? throw new EntityNotFoundException("Template not found");
        var copy = new WorkoutTemplate { Id = Guid.NewGuid(), UserId = userId, Name = $"{source.Name} Copy", ProgramName = source.ProgramName, SessionOrder = source.SessionOrder, Notes = source.Notes, CreatedAt = DateTime.UtcNow, UpdatedAt = DateTime.UtcNow };
        copy.Exercises = source.Exercises.Select(e => new WorkoutTemplateExercise { Id = Guid.NewGuid(), TemplateId = copy.Id, ExerciseId = e.ExerciseId, SortOrder = e.SortOrder, Sets = e.Sets, RepsPerSet = e.RepsPerSet, TargetWeightKg = e.TargetWeightKg, RestSecondsMin = e.RestSecondsMin, RestSecondsMax = e.RestSecondsMax, RestSecondsFailure = e.RestSecondsFailure, SupersetWithNext = e.SupersetWithNext, Notes = e.Notes, ProgressionType = e.ProgressionType, ProgressionStrategy = e.ProgressionStrategy, ProgressionAmountKg = e.ProgressionAmountKg, TargetType = e.TargetType, TargetSeconds = e.TargetSeconds, TargetDistanceMeters = e.TargetDistanceMeters }).ToList();
        _context.WorkoutTemplates.Add(copy); await _context.SaveChangesAsync(ct); return copy.Id;
    }
}
