using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Mizan.Application.Exceptions;
using Mizan.Application.Interfaces;
using Mizan.Domain;

namespace Mizan.Application.Commands;

/// <summary>
/// Changes an exercise. A value left out keeps the stored one, on every surface (#184); an empty text clears it.
/// </summary>
public record UpdateExerciseCommand(
    Guid Id,
    string? Name = null,
    string? Category = null,
    string? MuscleGroup = null,
    string? Equipment = null,
    string? Description = null,
    string? VideoUrl = null,
    string? ImageUrl = null) : IRequest;

public sealed class UpdateExerciseCommandValidator : AbstractValidator<UpdateExerciseCommand>
{
    public UpdateExerciseCommandValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(100).When(x => x.Name is not null);
        RuleFor(x => x.Category).Must(value => ExerciseCategories.Normalize(value) is not null)
            .When(x => x.Category is not null).WithMessage(ExerciseCategories.Problem);
        RuleFor(x => x.Description).MaximumLength(2000);
    }
}

public sealed class UpdateExerciseCommandHandler : IRequestHandler<UpdateExerciseCommand>
{
    private readonly IMizanDbContext _context; private readonly ICurrentUserService _currentUser;
    public UpdateExerciseCommandHandler(IMizanDbContext context, ICurrentUserService currentUser) { _context = context; _currentUser = currentUser; }
    public async Task Handle(UpdateExerciseCommand request, CancellationToken ct)
    {
        var userId = _currentUser.UserId ?? throw new UnauthorizedAccessException();
        var exercise = await _context.Exercises.FirstOrDefaultAsync(e => e.Id == request.Id && (e.CreatedByUserId == userId || _currentUser.IsInRole("admin")), ct)
            ?? throw new EntityNotFoundException("Exercise not found");

        if (request.Name is { } name)
        {
            if (!exercise.IsCustom) await SharedExercises.EnsureNameFreeAsync(_context, name, exercise.Id, ct);
            exercise.Name = name.Trim();
        }
        if (request.Category is { } category)
        {
            exercise.Category = ExerciseCategories.Normalize(category)!;
            exercise.Equipment = ExerciseCategories.Equipment(category, exercise.Equipment);
        }
        if (request.Equipment is { } equipment) exercise.Equipment = ExerciseCategories.Equipment(request.Category, equipment);
        exercise.MuscleGroup = Changed(request.MuscleGroup, exercise.MuscleGroup);
        exercise.Description = Changed(request.Description, exercise.Description);
        exercise.VideoUrl = Changed(request.VideoUrl, exercise.VideoUrl);
        exercise.ImageUrl = Changed(request.ImageUrl, exercise.ImageUrl);
        await _context.SaveChangesAsync(ct);
    }

    private static string? Changed(string? given, string? stored) =>
        given is null ? stored : string.IsNullOrWhiteSpace(given) ? null : given.Trim();
}

/// <summary>A shared exercise's name is its own: two of one name split a person's history in two (#189).</summary>
internal static class SharedExercises
{
    public static async Task EnsureNameFreeAsync(IMizanDbContext context, string name, Guid except, CancellationToken ct)
    {
        var wanted = name.Trim().ToLower();
        if (await context.Exercises.AnyAsync(e => !e.IsCustom && e.Id != except && e.Name.ToLower() == wanted, ct))
            throw new ConflictException($"The shared catalogue already has an exercise called {name.Trim()}. Use that one, or give this a different name.");
    }
}

public record DeleteExerciseCommand(Guid Id) : IRequest;
public sealed class DeleteExerciseCommandHandler : IRequestHandler<DeleteExerciseCommand>
{
    private readonly IMizanDbContext _context; private readonly ICurrentUserService _currentUser;
    public DeleteExerciseCommandHandler(IMizanDbContext context, ICurrentUserService currentUser) { _context = context; _currentUser = currentUser; }
    public async Task Handle(DeleteExerciseCommand request, CancellationToken ct)
    {
        var userId = _currentUser.UserId ?? throw new UnauthorizedAccessException();
        var exercise = await _context.Exercises.FirstOrDefaultAsync(e => e.Id == request.Id && (e.CreatedByUserId == userId || _currentUser.IsInRole("admin")), ct)
            ?? throw new EntityNotFoundException("Exercise not found");
        if (await _context.WorkoutExercises.AnyAsync(e => e.ExerciseId == request.Id, ct))
            throw new ConflictException("This exercise is in workouts you logged, so it stays.");
        var templates = await _context.WorkoutTemplateExercises.Where(e => e.ExerciseId == request.Id)
            .Select(e => e.Template.Name).Distinct().OrderBy(name => name).ToListAsync(ct);
        if (templates.Count > 0)
            throw new ConflictException($"This exercise is in your template{(templates.Count == 1 ? "" : "s")} {string.Join(", ", templates)}. Take it out of {(templates.Count == 1 ? "that template" : "those templates")} first.");
        _context.Exercises.Remove(exercise); await _context.SaveChangesAsync(ct);
    }
}

public record PromoteExerciseCommand(Guid Id) : IRequest;
public sealed class PromoteExerciseCommandHandler : IRequestHandler<PromoteExerciseCommand>
{
    private readonly IMizanDbContext _context; private readonly ICurrentUserService _currentUser;
    public PromoteExerciseCommandHandler(IMizanDbContext context, ICurrentUserService currentUser) { _context = context; _currentUser = currentUser; }
    public async Task Handle(PromoteExerciseCommand request, CancellationToken ct)
    {
        if (!_currentUser.IsInRole("admin")) throw new UnauthorizedAccessException();
        var exercise = await _context.Exercises.FirstOrDefaultAsync(e => e.Id == request.Id, ct) ?? throw new EntityNotFoundException("Exercise not found");
        await SharedExercises.EnsureNameFreeAsync(_context, exercise.Name, exercise.Id, ct);
        exercise.IsCustom = false; exercise.IsApproved = true; exercise.CreatedByUserId = null;
        await _context.SaveChangesAsync(ct);
    }
}

/// <summary>
/// Attaches the 3D figure to an exercise, or removes it. Only a file this application stored may be
/// named, so a model can never point somewhere else on the internet.
/// </summary>
public record SetExerciseModelCommand(Guid Id, string? ModelUrl) : IRequest;

public sealed class SetExerciseModelCommandHandler : IRequestHandler<SetExerciseModelCommand>
{
    private readonly IMizanDbContext _context;
    private readonly IStorageService _storage;

    public SetExerciseModelCommandHandler(IMizanDbContext context, IStorageService storage)
    {
        _context = context;
        _storage = storage;
    }

    public async Task Handle(SetExerciseModelCommand request, CancellationToken ct)
    {
        var exercise = await _context.Exercises.FirstOrDefaultAsync(e => e.Id == request.Id, ct)
            ?? throw new EntityNotFoundException("Exercise not found");

        if (!string.IsNullOrWhiteSpace(request.ModelUrl)
            && (await _storage.TryGetKeyAsync(request.ModelUrl, ct) is not { } key || !key.StartsWith("models/", StringComparison.Ordinal)))
            throw new DomainValidationException("The model must be a file uploaded through the models endpoint.");

        exercise.ModelUrl = string.IsNullOrWhiteSpace(request.ModelUrl) ? null : request.ModelUrl;
        await _context.SaveChangesAsync(ct);
    }
}
