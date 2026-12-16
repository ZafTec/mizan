using MediatR;
using Microsoft.EntityFrameworkCore;
using Mizan.Application.Interfaces;
using Mizan.Domain.Constants;
using Mizan.Domain.Planning;

namespace Mizan.Application.Queries;

public record GetFoodDiaryQuery : IRequest<FoodDiaryResult>
{
    public DateOnly Date { get; init; } = DateOnly.FromDateTime(DateTime.UtcNow);
}

public record FoodDiaryResult
{
    public DateOnly Date { get; init; }
    public List<FoodDiaryEntryDto> Entries { get; init; } = new();
    public DailyTotalsDto Totals { get; init; } = new();

    /// <summary>Each meal type that has entries, in diary order, with its total.</summary>
    public List<DiaryMealTotalsDto> Meals { get; init; } = new();

    /// <summary>Each logged recipe (entries sharing a <c>GroupId</c>) with its total.</summary>
    public List<DiaryGroupTotalsDto> Groups { get; init; } = new();
}

/// <summary>One meal type's entries added up by the server, rounded like a plan slot.</summary>
public record DiaryMealTotalsDto(string MealType, DailyTotalsDto Totals);

/// <summary>One logged recipe's ingredient rows added up by the server, rounded like a plan slot.</summary>
public record DiaryGroupTotalsDto(Guid GroupId, DailyTotalsDto Totals);

public record FoodDiaryEntryDto
{
    public Guid Id { get; init; }
    public Guid? FoodId { get; init; }
    public Guid? RecipeId { get; init; }
    public Guid? GroupId { get; init; }
    public string? GroupName { get; init; }
    public decimal? AmountGrams { get; init; }
    public string MealType { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public decimal Servings { get; init; }
    public decimal? Calories { get; init; }
    public decimal? ProteinGrams { get; init; }
    public decimal? CarbsGrams { get; init; }
    public decimal? FatGrams { get; init; }
    public decimal? FiberGrams { get; init; }
    public decimal? ProteinCalorieRatio { get; init; }
    public DateTime LoggedAt { get; init; }
}

public record DailyTotalsDto
{
    public decimal Calories { get; init; }
    public decimal Protein { get; init; }
    public decimal Carbs { get; init; }
    public decimal Fat { get; init; }
    public decimal Fiber { get; init; }

    /// <summary>
    /// Entries in this total with no fiber value. <see cref="Fiber"/> counts only the others,
    /// so a total with any is not complete (#177).
    /// </summary>
    public int EntriesWithoutFiber { get; init; }
}

public class GetFoodDiaryQueryHandler : IRequestHandler<GetFoodDiaryQuery, FoodDiaryResult>
{
    private readonly IMizanDbContext _context;
    private readonly ICurrentUserService _currentUser;

    public GetFoodDiaryQueryHandler(IMizanDbContext context, ICurrentUserService currentUser)
    {
        _context = context;
        _currentUser = currentUser;
    }

    public async Task<FoodDiaryResult> Handle(GetFoodDiaryQuery request, CancellationToken cancellationToken)
    {
        if (!_currentUser.UserId.HasValue)
        {
            return new FoodDiaryResult { Date = request.Date };
        }

        var entries = await _context.FoodDiaryEntries
            .Include(e => e.Food)
            .Include(e => e.Recipe)
            .Where(e => e.UserId == _currentUser.UserId && e.EntryDate == request.Date)
            .OrderBy(e => e.LoggedAt)
            .Select(e => new FoodDiaryEntryDto
            {
                Id = e.Id,
                FoodId = e.FoodId,
                RecipeId = e.RecipeId,
                GroupId = e.GroupId,
                GroupName = e.GroupName,
                AmountGrams = e.AmountGrams,
                MealType = e.MealType,
                Name = !string.IsNullOrEmpty(e.Name) ? e.Name : (e.Food != null ? e.Food.Name : (e.Recipe != null ? e.Recipe.Title : "Unknown")),
                Servings = e.Servings,
                Calories = e.Calories,
                ProteinGrams = e.ProteinGrams,
                CarbsGrams = e.CarbsGrams,
                FatGrams = e.FatGrams,
                FiberGrams = e.FiberGrams,
                ProteinCalorieRatio = e.ProteinCalorieRatio,
                LoggedAt = e.LoggedAt
            })
            .ToListAsync(cancellationToken);

        var totals = new DailyTotalsDto
        {
            Calories = entries.Sum(e => e.Calories ?? 0),
            Protein = entries.Sum(e => e.ProteinGrams ?? 0),
            Carbs = entries.Sum(e => e.CarbsGrams ?? 0),
            Fat = entries.Sum(e => e.FatGrams ?? 0),
            Fiber = entries.Sum(e => e.FiberGrams ?? 0),
            EntriesWithoutFiber = entries.Count(e => e.FiberGrams is null),
        };

        return new FoodDiaryResult
        {
            Date = request.Date,
            Entries = entries,
            Totals = totals,
            Meals = entries
                .GroupBy(e => MealTypes.Normalize(e.MealType))
                .Select(g => new DiaryMealTotalsDto(g.Key, Sum(g.ToList())))
                .ToList(),
            Groups = entries
                .Where(e => e.GroupId.HasValue)
                .GroupBy(e => e.GroupId!.Value)
                .Select(g => new DiaryGroupTotalsDto(g.Key, Sum(g.ToList())))
                .ToList(),
        };
    }

    private static DailyTotalsDto Sum(IReadOnlyCollection<FoodDiaryEntryDto> entries)
    {
        var total = EntryNutrition.Sum(entries.Select(e => new EntryNutrition(
            e.Calories ?? 0, e.ProteinGrams ?? 0, e.CarbsGrams ?? 0, e.FatGrams ?? 0, e.FiberGrams ?? 0)));
        return new DailyTotalsDto
        {
            Calories = total.Calories,
            Protein = total.ProteinGrams,
            Carbs = total.CarbsGrams,
            Fat = total.FatGrams,
            Fiber = total.FiberGrams,
            EntriesWithoutFiber = entries.Count(e => e.FiberGrams is null),
        };
    }
}
