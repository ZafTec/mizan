using MediatR;
using Microsoft.EntityFrameworkCore;
using Mizan.Application.Common;
using Mizan.Application.Interfaces;
using Mizan.Contracts.Meals;
using Mizan.Domain.Constants;
using Mizan.Domain.Nutrition;
using Mizan.Domain.Planning;

namespace Mizan.Application.Queries;

/// <summary>
/// GET /api/Meals/suggestions. The logging sheet's quick list for a meal slot and the foods and recipes the person
/// pairs with what is already in the meal (<see cref="MealSuggestions"/>), from their last 90 days of logging. Each
/// is offered at the amount last logged, with what that comes to by today's food and recipe figures. Foods and
/// recipes the person can no longer log are left out.
/// </summary>
public record GetMealSuggestionsQuery : IRequest<MealLogSuggestionsResult>
{
    public DateOnly Date { get; init; }
    public string MealType { get; init; } = MealTypes.Snack;
    public IReadOnlyList<Guid> FoodIds { get; init; } = [];
    public IReadOnlyList<Guid> RecipeIds { get; init; } = [];

    /// <summary>How many quick items, 1 to 12. Pairs are at most 4.</summary>
    public int Count { get; init; } = 6;
}

public class GetMealSuggestionsQueryHandler : IRequestHandler<GetMealSuggestionsQuery, MealLogSuggestionsResult>
{
    private const int Days = 90;
    private const int MaxPairs = 4;
    private readonly IMizanDbContext _context;
    private readonly ICurrentUserService _currentUser;

    public GetMealSuggestionsQueryHandler(IMizanDbContext context, ICurrentUserService currentUser)
    {
        _context = context;
        _currentUser = currentUser;
    }

    public async Task<MealLogSuggestionsResult> Handle(GetMealSuggestionsQuery request, CancellationToken cancellationToken)
    {
        var userId = _currentUser.UserId ?? throw new UnauthorizedAccessException("User must be authenticated");
        var mealType = MealTypes.Normalize(request.MealType);
        var from = request.Date.AddDays(-Days);

        var rows = await _context.FoodDiaryEntries.AsNoTracking()
            .Where(e => e.UserId == userId && e.EntryDate >= from && e.EntryDate <= request.Date
                        && (e.FoodId != null || e.RecipeId != null))
            .Select(e => new
            {
                e.FoodId,
                e.RecipeId,
                e.GroupId,
                e.EntryDate,
                e.MealType,
                e.LoggedAt,
                e.AmountGrams,
                e.Calories,
                VolumeMl = _context.DrinkEntries.Where(d => d.DiaryEntryId == e.Id).Select(d => (int?)d.VolumeMl).FirstOrDefault()
            })
            .ToListAsync(cancellationToken);

        // A logged recipe is several rows under one group; it counts once, at the calories of the whole group.
        var recipeLogs = rows.Where(r => r.RecipeId != null && r.GroupId != null)
            .GroupBy(r => r.GroupId)
            .Select(g => (RecipeId: g.First().RecipeId!.Value, g.First().EntryDate, g.First().MealType, LoggedAt: g.Max(r => r.LoggedAt),
                Calories: g.Sum(r => r.Calories ?? 0)))
            .ToList();
        var foodLogs = rows.Where(r => r.FoodId != null && r.GroupId == null && r.AmountGrams is > 0).ToList();

        // A coffee or a juice is offered as the drink it was last time, so one tap counts in hydration again.
        var lastVolume = foodLogs.GroupBy(r => r.FoodId!.Value).ToDictionary(g => g.Key, g => g.MaxBy(r => r.LoggedAt)!.VolumeMl);

        var recipeIds = recipeLogs.Select(l => l.RecipeId).Concat(request.RecipeIds).Distinct().ToList();
        var usableRecipes = recipeIds.Count == 0
            ? new Dictionary<Guid, string>()
            : await _context.Recipes.AsNoTracking()
                .Where(r => recipeIds.Contains(r.Id) && (r.IsPublic || r.UserId == userId))
                .ToDictionaryAsync(r => r.Id, r => r.Title, cancellationToken);
        var perServing = await RecipeNutritionLookup.ForRecipesAsync(_context, usableRecipes.Keys.ToList(), cancellationToken);

        var foodIds = foodLogs.Select(l => l.FoodId!.Value).Distinct().ToList();
        var foods = foodIds.Count == 0
            ? []
            : await _context.Foods.AsNoTracking()
                .Where(f => foodIds.Contains(f.Id) && (f.UserId == null || f.UserId == userId))
                .ToDictionaryAsync(f => f.Id, cancellationToken);

        // Servings of a logged recipe, from what the group came to against one serving now, to the nearest half.
        decimal ServingsOf(Guid recipeId, decimal calories) =>
            perServing.TryGetValue(recipeId, out var serving) && serving.Calories > 0
                ? Math.Max(0.5m, Math.Round(calories / serving.Calories * 2m, MidpointRounding.AwayFromZero) / 2m)
                : 1m;

        var log = foodLogs
            .Where(l => foods.ContainsKey(l.FoodId!.Value))
            .Select(l => new LoggedItem(FoodKey(l.FoodId!.Value), l.EntryDate, l.MealType, l.LoggedAt, l.AmountGrams!.Value))
            .Concat(recipeLogs
                .Where(l => usableRecipes.ContainsKey(l.RecipeId))
                .Select(l => new LoggedItem(RecipeKey(l.RecipeId), l.EntryDate, l.MealType, l.LoggedAt, ServingsOf(l.RecipeId, l.Calories))))
            .ToList();

        var inMeal = request.FoodIds.Select(FoodKey).Concat(request.RecipeIds.Select(RecipeKey)).ToHashSet();

        MealLogSuggestion? Describe(SuggestedItem item)
        {
            var id = Guid.Parse(item.Key[2..]);
            if (item.Key.StartsWith("f:", StringComparison.Ordinal) && foods.TryGetValue(id, out var food))
            {
                var nutrition = MealScale.ForGrams(
                    new EntryNutrition(food.CaloriesPer100g, food.ProteinPer100g, food.CarbsPer100g, food.FatPer100g, food.FiberPer100g ?? 0),
                    item.LastAmount);
                return new MealLogSuggestion
                {
                    Kind = "food",
                    FoodId = id,
                    Name = food.Name,
                    Grams = Math.Round(item.LastAmount, 1),
                    Calories = Math.Round(nutrition.Calories, 1),
                    ProteinGrams = Math.Round(nutrition.ProteinGrams, 1),
                    VolumeMl = lastVolume[id],
                    TimesLogged = item.Times,
                };
            }
            if (item.Key.StartsWith("r:", StringComparison.Ordinal) && usableRecipes.TryGetValue(id, out var title))
            {
                var known = perServing.TryGetValue(id, out var serving);
                var nutrition = known
                    ? MealScale.ForServings(new EntryNutrition(serving.Calories, serving.ProteinGrams, serving.CarbsGrams, serving.FatGrams, serving.FiberGrams), item.LastAmount)
                    : (EntryNutrition?)null;
                return new MealLogSuggestion
                {
                    Kind = "recipe",
                    RecipeId = id,
                    Name = title,
                    Servings = item.LastAmount,
                    Calories = nutrition is { } n ? Math.Round(n.Calories, 1) : null,
                    ProteinGrams = nutrition is { } p ? Math.Round(p.ProteinGrams, 1) : null,
                    TimesLogged = item.Times,
                };
            }
            return null;
        }

        return new MealLogSuggestionsResult(
            mealType,
            MealSuggestions.Quick(log, mealType, Math.Clamp(request.Count, 1, 12)).Select(Describe).OfType<MealLogSuggestion>().ToList(),
            MealSuggestions.Paired(log, inMeal, MaxPairs).Select(Describe).OfType<MealLogSuggestion>().ToList());
    }

    private static string FoodKey(Guid id) => "f:" + id;
    private static string RecipeKey(Guid id) => "r:" + id;
}
