using FluentValidation;
using MediatR;
using Mizan.Application.Common;
using Mizan.Application.Interfaces;
using Mizan.Domain.Body;

namespace Mizan.Application.Commands;

public record CreateBodyMeasurementCommand : IRequest<CreateBodyMeasurementResult>
{
    public DateOnly MeasurementDate { get; init; }
    public decimal? WeightKg { get; init; }
    public decimal? BodyFatPercentage { get; init; }
    public decimal? MuscleMassKg { get; init; }
    public decimal? WaistCm { get; init; }
    public decimal? HipsCm { get; init; }
    public decimal? ChestCm { get; init; }
    public decimal? LeftArmCm { get; init; }
    public decimal? RightArmCm { get; init; }
    public decimal? LeftThighCm { get; init; }
    public decimal? RightThighCm { get; init; }
    public string? Notes { get; init; }
}

public record CreateBodyMeasurementResult
{
    public Guid Id { get; init; }
    public DateOnly MeasurementDate { get; init; }
    public bool Success { get; init; }
}

public class CreateBodyMeasurementCommandValidator : AbstractValidator<CreateBodyMeasurementCommand>
{
    public CreateBodyMeasurementCommandValidator()
    {
        RuleFor(x => x.MeasurementDate).NotEmpty();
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

public class CreateBodyMeasurementCommandHandler : IRequestHandler<CreateBodyMeasurementCommand, CreateBodyMeasurementResult>
{
    private readonly IMizanDbContext _context;
    private readonly ICurrentUserService _currentUser;

    public CreateBodyMeasurementCommandHandler(IMizanDbContext context, ICurrentUserService currentUser)
    {
        _context = context;
        _currentUser = currentUser;
    }

    public async Task<CreateBodyMeasurementResult> Handle(CreateBodyMeasurementCommand request, CancellationToken cancellationToken)
    {
        if (!_currentUser.UserId.HasValue)
        {
            throw new UnauthorizedAccessException("User must be authenticated");
        }

        var measurement = await BodyMeasurementRecorder.SaveAsync(
            _context,
            _currentUser.UserId.Value,
            request.MeasurementDate,
            new BodyMeasurementValues(request.WeightKg, request.BodyFatPercentage, request.MuscleMassKg,
                request.WaistCm, request.HipsCm, request.ChestCm, request.LeftArmCm, request.RightArmCm,
                request.LeftThighCm, request.RightThighCm),
            request.Notes,
            cancellationToken);

        return new CreateBodyMeasurementResult
        {
            Id = measurement.Id,
            MeasurementDate = measurement.MeasurementDate,
            Success = true
        };
    }
}
