using MediatR;
using Microsoft.EntityFrameworkCore;
using Mizan.Application.Interfaces;
using Mizan.Contracts.Nutrition;
using Mizan.Domain.Entities;
using Mizan.Domain.Nutrition;

namespace Mizan.Application.Drinks;

/// <summary>One day's drinks against the target; today when no date is given.</summary>
public sealed record GetHydrationDayQuery(DateOnly? Date = null) : IRequest<HydrationDayDto>;

public sealed class GetHydrationDayQueryHandler(HydrationDays days, ICurrentUserService currentUser, IUserClock clock)
    : IRequestHandler<GetHydrationDayQuery, HydrationDayDto>
{
    public async Task<HydrationDayDto> Handle(GetHydrationDayQuery request, CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedAccessException();
        return await days.ReadAsync(userId, request.Date ?? await clock.TodayAsync(userId, cancellationToken), cancellationToken);
    }
}

/// <summary>
/// The one reader of a hydration day, and what keeps a drink in step with the meal row that holds its
/// nutrition: whatever changes, moves or removes the row does the same to the drink
/// (docs/ARCHITECTURE.md#hydration).
/// </summary>
public sealed class HydrationDays
{
    private readonly IMizanDbContext _context;

    public HydrationDays(IMizanDbContext context) => _context = context;

    public async Task<HydrationDayDto> ReadAsync(Guid userId, DateOnly date, CancellationToken cancellationToken)
    {
        var drinks = await _context.DrinkEntries.AsNoTracking()
            .Where(d => d.UserId == userId && d.EntryDate == date)
            .OrderBy(d => d.LoggedAt).ThenBy(d => d.Id)
            .Select(d => new DrinkDto(d.Id, d.Name, d.VolumeMl, d.EntryDate, d.LoggedAt, d.DiaryEntryId))
            .ToListAsync(cancellationToken);
        var target = await _context.Users.AsNoTracking()
            .Where(u => u.Id == userId).Select(u => u.WaterTargetMl).FirstOrDefaultAsync(cancellationToken) ?? Hydration.DefaultTargetMl;
        var total = drinks.Sum(d => d.VolumeMl);
        return new HydrationDayDto(date, total, target, Hydration.Remaining(total, target), Hydration.Percent(total, target), drinks);
    }

    /// <summary>The drinks of these meal rows, tracked, for a change that must reach both.</summary>
    public Task<List<DrinkEntry>> OfRowsAsync(Guid userId, IReadOnlyCollection<Guid> diaryEntryIds, CancellationToken cancellationToken) =>
        _context.DrinkEntries
            .Where(d => d.UserId == userId && d.DiaryEntryId != null && diaryEntryIds.Contains(d.DiaryEntryId.Value))
            .ToListAsync(cancellationToken);
}
