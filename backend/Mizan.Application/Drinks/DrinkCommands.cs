using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Hybrid;
using Mizan.Application.Common;
using Mizan.Application.Exceptions;
using Mizan.Application.Interfaces;
using Mizan.Contracts.Nutrition;
using Mizan.Domain.Entities;
using Mizan.Domain.Nutrition;

namespace Mizan.Application.Drinks;

/// <summary>Logs water, or a drink without nutrition. The web, a photo, Telegram and agents share it.</summary>
public sealed record LogDrinkCommand : LogDrinkRequest, IRequest<DrinkResult>;

/// <summary>Corrects a drink. One that is also a meal row takes the row with it: its portion and nutrition scale, and it moves to the same day.</summary>
public sealed record UpdateDrinkCommand(Guid Id, UpdateDrinkRequest Change) : IRequest<DrinkResult>;

/// <summary>Takes a drink out of the hydration log. A meal row with its nutrition stays; deleting that row removes both.</summary>
public sealed record DeleteDrinkCommand(Guid Id) : IRequest<HydrationDayDto>;

/// <summary>The person's daily target; null goes back to the default.</summary>
public sealed record SetHydrationTargetCommand(int? TargetMl) : IRequest<HydrationDayDto>;

public sealed class LogDrinkCommandValidator : AbstractValidator<LogDrinkCommand>
{
    public LogDrinkCommandValidator()
    {
        RuleFor(c => c.VolumeMl).Must(v => Hydration.VolumeProblem(v) is null).WithMessage(c => Hydration.VolumeProblem(c.VolumeMl) ?? string.Empty);
        RuleFor(c => c.Name).MaximumLength(Hydration.MaxNameLength);
        RuleFor(c => c.Date).Must(date => DrinkDates.Problem(date!.Value) is null).When(c => c.Date.HasValue)
            .WithMessage(c => DrinkDates.Problem(c.Date!.Value) ?? string.Empty);
        RuleFor(c => c.LoggedAt).LessThanOrEqualTo(_ => DateTime.UtcNow.AddMinutes(5)).When(c => c.LoggedAt.HasValue)
            .WithMessage("LoggedAt cannot be in the future");
    }
}

public sealed class UpdateDrinkCommandValidator : AbstractValidator<UpdateDrinkCommand>
{
    public UpdateDrinkCommandValidator()
    {
        RuleFor(c => c.Change).NotNull();
        RuleFor(c => c.Change).Must(c => c.VolumeMl.HasValue || c.Name is not null || c.Date.HasValue)
            .WithMessage("Give a new amount, name or date.");
        RuleFor(c => c.Change.VolumeMl).Must(v => Hydration.VolumeProblem(v!.Value) is null).When(c => c.Change.VolumeMl.HasValue)
            .WithMessage(c => Hydration.VolumeProblem(c.Change.VolumeMl!.Value) ?? string.Empty);
        RuleFor(c => c.Change.Name).NotEmpty().MaximumLength(Hydration.MaxNameLength).When(c => c.Change.Name is not null);
        RuleFor(c => c.Change.Date).Must(date => DrinkDates.Problem(date!.Value) is null).When(c => c.Change.Date.HasValue)
            .WithMessage(c => DrinkDates.Problem(c.Change.Date!.Value) ?? string.Empty);
    }
}

public sealed class SetHydrationTargetCommandValidator : AbstractValidator<SetHydrationTargetCommand>
{
    public SetHydrationTargetCommandValidator()
    {
        RuleFor(c => c.TargetMl).Must(t => Hydration.TargetProblem(t!.Value) is null).When(c => c.TargetMl.HasValue)
            .WithMessage(c => Hydration.TargetProblem(c.TargetMl!.Value) ?? string.Empty);
    }
}

internal static class DrinkDates
{
    public static string? Problem(DateOnly date) => DiaryDates.Problem(date, DateOnly.FromDateTime(DateTime.UtcNow), Hydration.Drink);
}

public sealed class DrinkCommandHandlers :
    IRequestHandler<LogDrinkCommand, DrinkResult>,
    IRequestHandler<UpdateDrinkCommand, DrinkResult>,
    IRequestHandler<DeleteDrinkCommand, HydrationDayDto>,
    IRequestHandler<SetHydrationTargetCommand, HydrationDayDto>
{
    private readonly IMizanDbContext _context;
    private readonly ICurrentUserService _currentUser;
    private readonly IUserClock _clock;
    private readonly HydrationDays _days;
    private readonly HybridCache _cache;

    public DrinkCommandHandlers(IMizanDbContext context, ICurrentUserService currentUser, IUserClock clock, HydrationDays days, HybridCache cache)
    {
        _context = context;
        _currentUser = currentUser;
        _clock = clock;
        _days = days;
        _cache = cache;
    }

    public async Task<DrinkResult> Handle(LogDrinkCommand request, CancellationToken cancellationToken)
    {
        var userId = CurrentUser();
        var drink = new DrinkEntry
        {
            Id = Guid.CreateVersion7(),
            UserId = userId,
            EntryDate = request.Date ?? await _clock.TodayAsync(userId, cancellationToken),
            Name = Hydration.Name(request.Name),
            VolumeMl = request.VolumeMl,
            LoggedAt = request.LoggedAt?.ToUniversalTime() ?? DateTime.UtcNow,
        };
        _context.DrinkEntries.Add(drink);
        await _context.SaveChangesAsync(cancellationToken);
        return await ResultAsync(drink, cancellationToken);
    }

    public async Task<DrinkResult> Handle(UpdateDrinkCommand request, CancellationToken cancellationToken)
    {
        var drink = await OwnAsync(request.Id, cancellationToken);
        var change = request.Change;
        var row = drink.DiaryEntryId is { } rowId
            ? await _context.FoodDiaryEntries.FirstOrDefaultAsync(e => e.Id == rowId && e.UserId == drink.UserId, cancellationToken)
            : null;

        if (change.VolumeMl is { } volume && volume != drink.VolumeMl)
        {
            if (row is not null)
            {
                // The same drink, so its portion and nutrition follow its volume.
                var factor = (decimal)volume / drink.VolumeMl;
                DiaryEntryScaling.Apply(row, factor);
                if (row.AmountGrams is { } grams) row.AmountGrams = Math.Round(grams * factor, 4);
                else row.Servings = Math.Max(0.01m, Math.Round(row.Servings * factor, 2));
            }
            drink.VolumeMl = volume;
        }
        if (change.Name is { } name)
        {
            drink.Name = Hydration.Name(name);
            if (row is { FoodId: null }) row.Name = drink.Name;
        }
        if (change.Date is { } date)
        {
            drink.EntryDate = date;
            if (row is not null) row.EntryDate = date;
        }

        await _context.SaveChangesAsync(cancellationToken);
        if (row is not null) await _cache.RemoveByTagAsync(CacheTags.Nutrition(drink.UserId), cancellationToken);
        return await ResultAsync(drink, cancellationToken);
    }

    public async Task<HydrationDayDto> Handle(DeleteDrinkCommand request, CancellationToken cancellationToken)
    {
        var drink = await OwnAsync(request.Id, cancellationToken);
        _context.DrinkEntries.Remove(drink);
        await _context.SaveChangesAsync(cancellationToken);
        return await _days.ReadAsync(drink.UserId, drink.EntryDate, cancellationToken);
    }

    public async Task<HydrationDayDto> Handle(SetHydrationTargetCommand request, CancellationToken cancellationToken)
    {
        var userId = CurrentUser();
        var user = await _context.Users.FirstOrDefaultAsync(u => u.Id == userId, cancellationToken)
            ?? throw new EntityNotFoundException("User", userId);
        user.WaterTargetMl = request.TargetMl;
        await _context.SaveChangesAsync(cancellationToken);
        return await _days.ReadAsync(userId, await _clock.TodayAsync(userId, cancellationToken), cancellationToken);
    }

    private Guid CurrentUser() => _currentUser.UserId ?? throw new UnauthorizedAccessException();

    private async Task<DrinkEntry> OwnAsync(Guid id, CancellationToken cancellationToken)
    {
        var userId = CurrentUser();
        return await _context.DrinkEntries.FirstOrDefaultAsync(d => d.Id == id && d.UserId == userId, cancellationToken)
            ?? throw new EntityNotFoundException("Drink", id);
    }

    private async Task<DrinkResult> ResultAsync(DrinkEntry drink, CancellationToken cancellationToken) => new(
        new DrinkDto(drink.Id, drink.Name, drink.VolumeMl, drink.EntryDate, drink.LoggedAt, drink.DiaryEntryId),
        await _days.ReadAsync(drink.UserId, drink.EntryDate, cancellationToken));
}
