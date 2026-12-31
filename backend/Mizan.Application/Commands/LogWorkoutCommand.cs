using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Mizan.Application.Common;
using Mizan.Application.Exceptions;
using Mizan.Application.Interfaces;
using Mizan.Domain;
using Mizan.Domain.Body;
using Mizan.Domain.Entities;
using Mizan.Domain.Nutrition;
using Mizan.Contracts.Workouts;

namespace Mizan.Application.Commands;

public record LogWorkoutCommand : LogWorkoutRequest, IRequest<LogWorkoutResult>;

/// <summary>
/// A new best for an exercise. <paramref name="Measure"/> is Weight (kg), Reps (in one set),
/// Distance (metres) or Time (seconds); <paramref name="PreviousBest"/> is the earlier best in it.
/// </summary>
public record PersonalRecordResult(Guid ExerciseId, string ExerciseName, string Measure, decimal Value, decimal? PreviousBest);

public record LogWorkoutResult
{
    public Guid Id { get; init; }
    public string Message { get; init; } = string.Empty;
    public int TotalExercises { get; init; }
    public int TotalSets { get; init; }
    public StreakUpdate? Streak { get; init; }
    public IReadOnlyList<UnlockedAchievement> UnlockedAchievements { get; init; } = [];
    public IReadOnlyList<PersonalRecordResult> PersonalRecords { get; init; } = [];

    /// <summary>The workout's post on the person's feed; null when it was kept off the feed.</summary>
    public Guid? FeedItemId { get; init; }

    /// <summary>Why a workout that was meant for the feed is not on it. The workout is logged either way.</summary>
    public string? FeedNote { get; init; }
}

public sealed class LogWorkoutCommandValidator : WorkoutBodyValidator<LogWorkoutCommand> { }

public abstract class WorkoutBodyValidator<T> : AbstractValidator<T> where T : WorkoutBody
{
    protected WorkoutBodyValidator()
    {
        RuleFor(x => x.WorkoutDate).NotEmpty();
        RuleFor(x => x.WorkoutDate)
            .Must(date => DiaryDates.Problem(date, DateOnly.FromDateTime(DateTime.UtcNow), DiaryDates.Workout) is null)
            .When(x => x.WorkoutDate != default)
            .WithMessage(x => DiaryDates.Problem(x.WorkoutDate, DateOnly.FromDateTime(DateTime.UtcNow), DiaryDates.Workout) ?? string.Empty);
        RuleFor(x => x.Name).MaximumLength(100);
        RuleFor(x => x.Notes).MaximumLength(500);
        RuleFor(x => x.DurationMinutes).InclusiveBetween(1, 1_440).When(x => x.DurationMinutes.HasValue);
        RuleFor(x => x.CaloriesBurned).InclusiveBetween(0, 20_000).When(x => x.CaloriesBurned.HasValue);
        RuleFor(x => x.BodyweightKg).Within(BodyRanges.Weight);
        RuleFor(x => x.Exercises).NotEmpty().Must(x => x.Count <= 30);
        RuleForEach(x => x.Exercises).ChildRules(exercise =>
        {
            exercise.RuleFor(x => x.ExerciseId).NotEmpty();
            exercise.RuleFor(x => x.Notes).MaximumLength(500);
            exercise.RuleFor(x => x.Sets).NotEmpty().Must(x => x.Count <= 50);
            exercise.RuleForEach(x => x.Sets).ChildRules(set =>
            {
                set.RuleFor(x => x.Reps).InclusiveBetween(0, 1_000).When(x => x.Reps.HasValue);
                set.RuleFor(x => x.WeightKg).InclusiveBetween(0, 1_000).When(x => x.WeightKg.HasValue);
                set.RuleFor(x => x.DurationSeconds).InclusiveBetween(0, 86_400).When(x => x.DurationSeconds.HasValue);
                set.RuleFor(x => x.DistanceMeters).InclusiveBetween(0, 1_000_000).When(x => x.DistanceMeters.HasValue);
                set.RuleFor(x => x.Steps).InclusiveBetween(0, 200_000).When(x => x.Steps.HasValue);
                set.RuleFor(x => x.Kind).Must(kind => kind is null || SetKind.All.Contains(kind))
                    .WithMessage($"Kind must be one of {string.Join(", ", SetKind.All)}.");
                set.RuleFor(x => x.Rpe).Must(rpe => rpe is null || Effort.IsValid(rpe.Value))
                    .WithMessage("Rpe must be from 1 to 10 in half steps.");
            });
        });
    }
}

public class LogWorkoutCommandHandler : IRequestHandler<LogWorkoutCommand, LogWorkoutResult>
{
    private readonly IMizanDbContext _context;
    private readonly ICurrentUserService _currentUser;
    private readonly IStreakService _streakService;
    private readonly IAchievementEvaluator _achievements;
    private readonly ISender _sender;
    private readonly ILogger<LogWorkoutCommandHandler> _logger;

    public LogWorkoutCommandHandler(
        IMizanDbContext context,
        ICurrentUserService currentUser,
        IStreakService streakService,
        IAchievementEvaluator achievements,
        ISender sender,
        ILogger<LogWorkoutCommandHandler> logger)
    {
        _context = context;
        _currentUser = currentUser;
        _streakService = streakService;
        _achievements = achievements;
        _sender = sender;
        _logger = logger;
    }

    public async Task<LogWorkoutResult> Handle(LogWorkoutCommand request, CancellationToken cancellationToken)
    {
        if (!_currentUser.UserId.HasValue)
        {
            throw new UnauthorizedAccessException("User must be authenticated");
        }

        if (request.TemplateId.HasValue && !await _context.WorkoutTemplates.AnyAsync(
                t => t.Id == request.TemplateId && (t.IsBuiltIn || t.UserId == _currentUser.UserId), cancellationToken))
            throw new DomainValidationException("Workout template is invalid or inaccessible");

        var exerciseIds = request.Exercises.Select(e => e.ExerciseId).Distinct().ToList();
        var existingExercises = await _context.Exercises
            .Where(e => exerciseIds.Contains(e.Id) && (!e.IsCustom || e.CreatedByUserId == _currentUser.UserId))
            .Select(e => new { e.Id, e.Name })
            .ToListAsync(cancellationToken);
        if (existingExercises.Count != exerciseIds.Count)
        {
            throw new DomainValidationException("One or more exercises are invalid or inaccessible");
        }

        var exerciseNames = existingExercises.ToDictionary(exercise => exercise.Id, exercise => exercise.Name);
        var previousBests = (await WorkoutBests.ForUserAsync(_context, _currentUser.UserId.Value, exerciseIds, cancellationToken))
            .GroupBy(best => (best.ExerciseId, best.Measure))
            .ToDictionary(group => group.Key, group => group.Max(best => best.Value));
        var personalRecords = request.Exercises
            .GroupBy(exercise => exercise.ExerciseId)
            .Select(group =>
            {
                var done = group.SelectMany(exercise => exercise.Sets).Where(set => SetKind.Counts(set.Completed, set.Kind ?? SetKind.Working)).ToList();
                return (ExerciseId: group.Key, Best: PersonalRecords.Best(new SetMaxima(
                    done.Max(set => set.WeightKg), done.Max(set => set.Reps), done.Max(set => set.DistanceMeters), done.Max(set => set.DurationSeconds))));
            })
            .Where(item => item.Best.HasValue)
            .Select(item =>
            {
                var (measure, value) = item.Best!.Value;
                decimal? previous = previousBests.TryGetValue((item.ExerciseId, measure), out var prior) ? prior : null;
                return new PersonalRecordResult(item.ExerciseId, exerciseNames[item.ExerciseId], measure, value, previous);
            })
            .Where(record => record.PreviousBest is null || record.Value > record.PreviousBest)
            .ToList();

        var workout = new Workout
        {
            Id = Guid.NewGuid(),
            UserId = _currentUser.UserId.Value,
            Name = request.Name ?? $"Workout on {request.WorkoutDate:MMM dd}",
            WorkoutDate = request.WorkoutDate,
            TemplateId = request.TemplateId,
            BodyweightKg = request.BodyweightKg,
            StartedAt = request.StartedAt,
            CompletedAt = request.CompletedAt ?? DateTime.UtcNow,
            DurationMinutes = request.DurationMinutes ?? WorkoutDuration.Minutes(request.StartedAt, request.CompletedAt ?? DateTime.UtcNow),
            CaloriesBurned = request.CaloriesBurned,
            Notes = request.Notes,
            CreatedAt = DateTime.UtcNow
        };

        int totalSets = 0;
        for (int i = 0; i < request.Exercises.Count; i++)
        {
            var exerciseDto = request.Exercises[i];
            var workoutExercise = new WorkoutExercise
            {
                Id = Guid.NewGuid(),
                WorkoutId = workout.Id,
                ExerciseId = exerciseDto.ExerciseId,
                SortOrder = i,
                Notes = exerciseDto.Notes,
                SupersetWithNext = exerciseDto.SupersetWithNext
            };

            for (int j = 0; j < exerciseDto.Sets.Count; j++)
            {
                var setDto = exerciseDto.Sets[j];
                workoutExercise.Sets.Add(new ExerciseSet
                {
                    Id = Guid.NewGuid(),
                    WorkoutExerciseId = workoutExercise.Id,
                    SetNumber = j + 1,
                    Reps = setDto.Reps,
                    WeightKg = setDto.WeightKg,
                    DurationSeconds = setDto.DurationSeconds,
                    DistanceMeters = setDto.DistanceMeters,
                    ResistanceLevel = setDto.ResistanceLevel,
                    InclinePercent = setDto.InclinePercent,
                    Steps = setDto.Steps,
                    CompletedAt = setDto.CompletedAt,
                    Completed = setDto.Completed,
                    Kind = setDto.Kind ?? SetKind.Working,
                    Rpe = setDto.Rpe
                });
                totalSets++;
            }

            workout.Exercises.Add(workoutExercise);
        }

        var logged = await _context.ExecuteInTransactionAsync(async ct =>
        {
            _context.Workouts.Add(workout);
            if (request.BodyweightKg.HasValue)
            {
                // The day's weight, not a second row beside the one log_day or the form wrote.
                await BodyMeasurementRecorder.SaveAsync(
                    _context,
                    _currentUser.UserId.Value,
                    request.WorkoutDate,
                    new BodyMeasurementValues(WeightKg: request.BodyweightKg),
                    notes: null,
                    ct,
                    noteForNewDay: "Workout bodyweight");
            }
            else
            {
                await _context.SaveChangesAsync(ct);
            }

            var streak = await _streakService.RecordActivityAsync("workout", request.WorkoutDate, ct);
            var unlocked = await _achievements.EvaluateAsync(ct,
                            ["workouts_logged", "total_volume_kg", "template_completed_count", "pr_count", "streak_workout"]);

            return new LogWorkoutResult
            {
                Id = workout.Id,
                Message = $"Logged workout: {workout.Name}",
                TotalExercises = request.Exercises.Count,
                TotalSets = totalSets,
                Streak = streak,
                UnlockedAchievements = unlocked,
                PersonalRecords = personalRecords
            };
        }, cancellationToken);

        var (feedItemId, feedNote) = await PublishAsync(request.Publish, workout, cancellationToken);
        return logged with { FeedItemId = feedItemId, FeedNote = feedNote };
    }

    /// <summary>
    /// Puts the workout on the person's feed when the caller asked for it, or, when the caller did not say,
    /// when their social profile publishes workouts by itself. It runs after the workout is saved and never
    /// fails the call: a caller told that logging failed would log the workout twice.
    /// </summary>
    private async Task<(Guid? FeedItemId, string? Note)> PublishAsync(bool? publish, Workout workout, CancellationToken ct)
    {
        if (publish == false) return (null, null);
        try
        {
            if (publish is null && !await _context.SocialProfiles.AnyAsync(p => p.UserId == workout.UserId && p.DefaultPublishWorkouts, ct))
                return (null, null);
            return (await _sender.Send(new PublishFeedItemCommand("WorkoutCompleted", workout.Id, null, null, null), ct), null);
        }
        catch (Exception ex) when (ex is DomainValidationException or FeatureDisabledException)
        {
            // Someone who only left the setting on is not told each time that the feed is off.
            return (null, publish is null ? null : $"Logged, but not shared: {ex.Message}");
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning(ex, "Workout {WorkoutId} was logged but not published", workout.Id);
            return (null, "Logged, but it could not be shared to the feed.");
        }
    }
}
