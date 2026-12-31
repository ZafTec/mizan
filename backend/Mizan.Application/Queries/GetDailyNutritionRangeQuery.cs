using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Hybrid;
using Mizan.Application.Common;
using Mizan.Application.Interfaces;
using Mizan.Domain.Nutrition;

namespace Mizan.Application.Queries;

public record GetDailyNutritionRangeQuery : IRequest<DailyNutritionRangeResult>
{
    public int Days { get; init; } = 7;
    public DateOnly? EndDate { get; init; }
}

public record DailyNutritionRangeResult
{
    /// <summary>The days with something logged, oldest first.</summary>
    public List<DailyNutritionSummaryDto> Days { get; init; } = new();
    public decimal? TargetCalories { get; init; }
    public decimal? TargetProteinGrams { get; init; }

    /// <summary>Per logged day. Today is left out while other days were logged, because it is not over.</summary>
    public decimal? AverageCalories { get; init; }
    public decimal? AverageProteinGrams { get; init; }
    public bool AverageLeavesOutToday { get; init; }

    /// <summary>The logged days that reached the protein target. Null without a target.</summary>
    public int? ProteinTargetDays { get; init; }
}

public record DailyNutritionSummaryDto
{
    public DateOnly Date { get; init; }
    public decimal Calories { get; init; }
    public decimal Protein { get; init; }
    public decimal Carbs { get; init; }
    public decimal Fat { get; init; }
    public decimal Fiber { get; init; }

    /// <summary>The day's calories against the target: OnTarget, Over or Under; InProgress for today, and Logged without a target.</summary>
    public string Standing { get; init; } = LoggedDays.Logged;
}

public class GetDailyNutritionRangeQueryHandler : IRequestHandler<GetDailyNutritionRangeQuery, DailyNutritionRangeResult>
{
    private static readonly HybridCacheEntryOptions CacheOptions = new()
    {
        Expiration = TimeSpan.FromHours(24),
        LocalCacheExpiration = TimeSpan.FromMinutes(5)
    };

    private readonly IMizanDbContext _context;
    private readonly ICurrentUserService _currentUser;
    private readonly HybridCache _cache;
    private readonly IUserClock _clock;
    private readonly ISender _sender;

    public GetDailyNutritionRangeQueryHandler(IMizanDbContext context, ICurrentUserService currentUser, HybridCache cache, IUserClock clock, ISender sender)
    {
        _context = context;
        _currentUser = currentUser;
        _cache = cache;
        _clock = clock;
        _sender = sender;
    }

    public async Task<DailyNutritionRangeResult> Handle(GetDailyNutritionRangeQuery request, CancellationToken cancellationToken)
    {
        if (!_currentUser.UserId.HasValue)
        {
            return new DailyNutritionRangeResult();
        }

        var userId = _currentUser.UserId.Value;
        var today = await _clock.TodayAsync(userId, cancellationToken);
        var endDate = request.EndDate ?? today;

        var logged = await _cache.GetOrCreateAsync(
            $"nutrition:range-days:{userId}:{request.Days}:{endDate:yyyy-MM-dd}",
            (UserId: userId, request.Days, EndDate: endDate),
            LoadAsync,
            CacheOptions,
            tags: [CacheTags.Nutrition(userId)],
            cancellationToken: cancellationToken);
        // The goal and the date change without a new entry, so what follows from them is not kept with the totals.
        return Judge(logged, await _sender.Send(new GetUserGoalQuery(), cancellationToken), today);
    }

    private static DailyNutritionRangeResult Judge(List<DailyNutritionSummaryDto> logged, UserGoalDto? goal, DateOnly today)
    {
        var calories = goal?.TargetCalories is > 0 ? goal.TargetCalories : null;
        var protein = goal?.TargetProteinGrams is > 0 ? goal.TargetProteinGrams : null;
        var averaged = LoggedDays.ToAverage(logged, day => day.Date == today);
        return new DailyNutritionRangeResult
        {
            Days = logged.ConvertAll(day => day with { Standing = LoggedDays.Standing(day.Calories, calories, day.Date == today) }),
            TargetCalories = calories,
            TargetProteinGrams = protein,
            AverageCalories = LoggedDays.Average(averaged.Select(day => day.Calories)),
            AverageProteinGrams = LoggedDays.Average(averaged.Select(day => day.Protein)),
            AverageLeavesOutToday = averaged.Count < logged.Count,
            ProteinTargetDays = protein is null ? null : logged.Count(day => day.Protein >= protein),
        };
    }

    private async ValueTask<List<DailyNutritionSummaryDto>> LoadAsync(
        (Guid UserId, int Days, DateOnly EndDate) state, CancellationToken cancellationToken)
    {
        var startDate = state.EndDate.AddDays(-(state.Days - 1));

        return await _context.FoodDiaryEntries
            .Where(e => e.UserId == state.UserId && e.EntryDate >= startDate && e.EntryDate <= state.EndDate)
            .GroupBy(e => e.EntryDate)
            .Select(g => new DailyNutritionSummaryDto
            {
                Date = g.Key,
                Calories = g.Sum(e => e.Calories ?? 0),
                Protein = g.Sum(e => e.ProteinGrams ?? 0),
                Carbs = g.Sum(e => e.CarbsGrams ?? 0),
                Fat = g.Sum(e => e.FatGrams ?? 0),
                Fiber = g.Sum(e => e.FiberGrams ?? 0)
            })
            .OrderBy(d => d.Date)
            .ToListAsync(cancellationToken);
    }
}
