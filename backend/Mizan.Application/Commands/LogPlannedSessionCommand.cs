using MediatR;
using Mizan.Application.Exceptions;
using Mizan.Application.Interfaces;
using Mizan.Application.Queries;
using Mizan.Contracts.Workouts;

namespace Mizan.Application.Commands;

/// <summary>
/// Logs a template's next session as done exactly as planned, on the person's today: every set at its
/// planned weight and reps, time or distance. For a quick "did it" from Telegram.
/// </summary>
/// <param name="Publish">Whether it goes to the feed; the person's own setting when null.</param>
public sealed record LogPlannedSessionCommand(Guid TemplateId, bool? Publish = null) : IRequest<LogWorkoutResult>;

public sealed class LogPlannedSessionCommandHandler : IRequestHandler<LogPlannedSessionCommand, LogWorkoutResult>
{
    private readonly ISender _sender;
    private readonly ICurrentUserService _currentUser;
    private readonly IUserClock _clock;

    public LogPlannedSessionCommandHandler(ISender sender, ICurrentUserService currentUser, IUserClock clock)
    {
        _sender = sender;
        _currentUser = currentUser;
        _clock = clock;
    }

    public async Task<LogWorkoutResult> Handle(LogPlannedSessionCommand request, CancellationToken cancellationToken)
    {
        var userId = _currentUser.UserId ?? throw new UnauthorizedAccessException();
        var session = await _sender.Send(new GetNextTemplateSessionQuery(request.TemplateId), cancellationToken)
            ?? throw new EntityNotFoundException("Workout template not found");
        var now = DateTime.UtcNow;
        return await _sender.Send(new LogWorkoutCommand
        {
            Name = session.Name,
            WorkoutDate = await _clock.TodayAsync(userId, cancellationToken),
            TemplateId = session.TemplateId,
            CompletedAt = now,
            Publish = request.Publish,
            Exercises = session.Exercises.Select(exercise => new WorkoutExerciseDto
            {
                ExerciseId = exercise.ExerciseId,
                Notes = exercise.Notes,
                SupersetWithNext = exercise.SupersetWithNext,
                Sets = exercise.Sets.Select(set => new ExerciseSetDto
                {
                    Reps = set.TargetReps,
                    WeightKg = set.WeightKg > 0 ? set.WeightKg : null,
                    DurationSeconds = set.TargetSeconds,
                    DistanceMeters = set.TargetDistanceMeters,
                    Completed = true,
                    CompletedAt = now,
                }).ToList(),
            }).ToList(),
        }, cancellationToken);
    }
}
