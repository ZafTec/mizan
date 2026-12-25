using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Hybrid;
using Mizan.Application.Common;
using Mizan.Application.Exceptions;
using Mizan.Application.Drinks;
using Mizan.Application.Interfaces;
using Mizan.Contracts.Meals;
using Mizan.Domain.Constants;
using Mizan.Domain.Entities;
using Mizan.Domain.Nutrition;

namespace Mizan.Application.Commands;

/// <summary>
/// Changes one logged row in place (#234): its portion, which scales the nutrition it was logged
/// with (<see cref="DiaryEntryScaling"/>), and its meal or date, which move every row of a logged
/// recipe together. The web, MCP and Telegram share this command.
/// </summary>
public record UpdateFoodDiaryEntryCommand(Guid Id, UpdateMealEntryRequest Change) : IRequest<UpdateMealEntryResult>;

public class UpdateFoodDiaryEntryCommandValidator : AbstractValidator<UpdateFoodDiaryEntryCommand>
{
    public UpdateFoodDiaryEntryCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Change).NotNull();
        RuleFor(x => x.Change)
            .Must(c => c.AmountGrams.HasValue || c.Servings.HasValue || c.MealType is not null || c.EntryDate.HasValue)
            .WithMessage("Give a new amount, servings, meal or date.");
        RuleFor(x => x.Change)
            .Must(c => !(c.AmountGrams.HasValue && c.Servings.HasValue))
            .WithMessage("Give an amount in grams or servings, not both.");
        RuleFor(x => x.Change.MealType)
            .Must(m => MealTypes.IsValid(m))
            .When(x => x.Change.MealType is not null)
            .WithMessage($"Meal type must be one of: {string.Join(", ", MealTypes.All)}");
        RuleFor(x => x.Change.EntryDate)
            .Must(date => DiaryDates.Problem(date!.Value, DateOnly.FromDateTime(DateTime.UtcNow)) is null)
            .When(x => x.Change.EntryDate.HasValue)
            .WithMessage(x => DiaryDates.Problem(x.Change.EntryDate!.Value, DateOnly.FromDateTime(DateTime.UtcNow)) ?? string.Empty);
    }
}

public class UpdateFoodDiaryEntryCommandHandler : IRequestHandler<UpdateFoodDiaryEntryCommand, UpdateMealEntryResult>
{
    private readonly IMizanDbContext _context;
    private readonly ICurrentUserService _currentUser;
    private readonly HybridCache _cache;
    private readonly HydrationDays _hydration;

    public UpdateFoodDiaryEntryCommandHandler(IMizanDbContext context, ICurrentUserService currentUser, HybridCache cache, HydrationDays hydration)
    {
        _hydration = hydration;
        _context = context;
        _currentUser = currentUser;
        _cache = cache;
    }

    public async Task<UpdateMealEntryResult> Handle(UpdateFoodDiaryEntryCommand request, CancellationToken cancellationToken)
    {
        var userId = _currentUser.UserId ?? throw new UnauthorizedAccessException("User must be authenticated");
        var entry = await _context.FoodDiaryEntries.FirstOrDefaultAsync(e => e.Id == request.Id && e.UserId == userId, cancellationToken)
            ?? throw new EntityNotFoundException("Diary entry", request.Id);
        var change = request.Change;
        var now = DateTime.UtcNow;

        var (factor, problem) = DiaryEntryScaling.Factor(entry.AmountGrams, entry.Servings, change.AmountGrams, change.Servings);
        if (problem is not null) throw new DomainValidationException(problem);
        if (factor is { } f && f != 1m)
        {
            DiaryEntryScaling.Apply(entry, f);
            if (change.AmountGrams is { } grams) entry.AmountGrams = grams;
            if (change.Servings is { } servings) entry.Servings = servings;
            entry.UpdatedAt = now;
        }

        // A recipe logged as its ingredients is one meal: moving a row moves them all.
        var rows = entry.GroupId is { } groupId && (change.MealType is not null || change.EntryDate.HasValue)
            ? await _context.FoodDiaryEntries.Where(e => e.GroupId == groupId && e.UserId == userId).ToListAsync(cancellationToken)
            : [entry];
        foreach (var row in rows)
        {
            if (change.MealType is { } meal) row.MealType = MealTypes.Normalize(meal);
            if (change.EntryDate is { } date) row.EntryDate = date;
            if (change.MealType is not null || change.EntryDate.HasValue) row.UpdatedAt = now;
        }

        // A drink's volume is resized and moved with its row (docs/ARCHITECTURE.md#hydration).
        foreach (var drink in await _hydration.OfRowsAsync(userId, rows.Select(r => r.Id).ToList(), cancellationToken))
        {
            if (drink.DiaryEntryId == entry.Id && factor is { } resized) drink.VolumeMl = Hydration.Scale(drink.VolumeMl, resized);
            if (change.EntryDate is { } day) drink.EntryDate = day;
        }

        await _context.SaveChangesAsync(cancellationToken);
        await _cache.RemoveByTagAsync(CacheTags.Nutrition(userId), cancellationToken);
        return new UpdateMealEntryResult(entry.Id, entry.AmountGrams, entry.Servings, entry.MealType, entry.EntryDate,
            entry.Calories, entry.ProteinGrams, change.MealType is not null || change.EntryDate.HasValue ? rows.Count : 0);
    }
}
