using MediatR;
using FluentValidation;
using Mizan.Application.Common;
using Mizan.Application.Interfaces;
using Mizan.Application.Notifications;
using Mizan.Domain.Body;

namespace Mizan.Application.Commands;

public record LogBodyMeasurementCommand(
    Guid UserId,
    DateTime Date,
    decimal? WeightKg,
    decimal? BodyFatPercentage,
    decimal? MuscleMassKg,
    decimal? WaistCm,
    decimal? HipsCm,
    decimal? ChestCm,
    decimal? LeftArmCm,
    decimal? RightArmCm,
    decimal? LeftThighCm,
    decimal? RightThighCm,
    string? Notes
) : IRequest<LogBodyMeasurementResult>;

public record LogBodyMeasurementResult
{
    public Guid Id { get; init; }
    public IReadOnlyList<UnlockedAchievement> UnlockedAchievements { get; init; } = [];
}

public sealed class LogBodyMeasurementCommandValidator : AbstractValidator<LogBodyMeasurementCommand>
{
    public LogBodyMeasurementCommandValidator()
    {
        RuleFor(x => x.UserId).NotEmpty();
        RuleFor(x => x.Date).NotEmpty();
        RuleFor(x => x).Must(x => new[] { x.WeightKg, x.BodyFatPercentage, x.MuscleMassKg,
                x.WaistCm, x.HipsCm, x.ChestCm, x.LeftArmCm, x.RightArmCm, x.LeftThighCm, x.RightThighCm }.Any(v => v.HasValue))
            .WithMessage("Enter at least one body measurement");
        RuleFor(x => x.WeightKg).Within(BodyRanges.Weight);
        RuleFor(x => x.BodyFatPercentage).Within(BodyRanges.BodyFat);
        RuleFor(x => x.MuscleMassKg).Within(BodyRanges.MuscleMass);
        RuleFor(x => x.WaistCm).Within(BodyRanges.Waist);
        RuleFor(x => x.HipsCm).Within(BodyRanges.Hips);
        RuleFor(x => x.ChestCm).Within(BodyRanges.Chest);
        RuleFor(x => x.LeftArmCm).Within(BodyRanges.LeftArm);
        RuleFor(x => x.RightArmCm).Within(BodyRanges.RightArm);
        RuleFor(x => x.LeftThighCm).Within(BodyRanges.LeftThigh);
        RuleFor(x => x.RightThighCm).Within(BodyRanges.RightThigh);
        RuleFor(x => x.Notes).MaximumLength(1000);
    }
}

public class LogBodyMeasurementCommandHandler : IRequestHandler<LogBodyMeasurementCommand, LogBodyMeasurementResult>
{
    private readonly IMizanDbContext _context;
    private readonly IAchievementEvaluator _achievements;
    private readonly GoalReachedNotifications _goals;

    public LogBodyMeasurementCommandHandler(IMizanDbContext context, IAchievementEvaluator achievements, GoalReachedNotifications goals)
    {
        _context = context;
        _achievements = achievements;
        _goals = goals;
    }

    public async Task<LogBodyMeasurementResult> Handle(LogBodyMeasurementCommand request, CancellationToken cancellationToken)
    {
        // One measurement a day: a second write that day updates it.
        var measurement = await BodyMeasurementRecorder.SaveAsync(
            _context,
            request.UserId,
            DateOnly.FromDateTime(request.Date),
            new BodyMeasurementValues(request.WeightKg, request.BodyFatPercentage, request.MuscleMassKg,
                request.WaistCm, request.HipsCm, request.ChestCm, request.LeftArmCm, request.RightArmCm,
                request.LeftThighCm, request.RightThighCm),
            request.Notes,
            cancellationToken);

        var unlocked = await _achievements.EvaluateAsync(cancellationToken, ["body_measurements_logged"]);
        await _goals.NotifyAsync(measurement, cancellationToken);

        return new LogBodyMeasurementResult
        {
            Id = measurement.Id,
            UnlockedAchievements = unlocked
        };
    }
}
