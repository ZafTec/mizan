using MediatR;
using Microsoft.EntityFrameworkCore;
using Mizan.Application.Common;
using Mizan.Application.Interfaces;
using Mizan.Application.Planning;
using Mizan.Application.Queries;
using Mizan.Domain.Nutrition;
using Mizan.Domain.Planning;

namespace Mizan.Application.Ai;

/// <summary>
/// Proposals for the rest of today against what is left of the person's targets. It spends the
/// AI allowance and writes a usage row, so every surface sends it as a write.
/// </summary>
public sealed record SuggestMealsCommand : IRequest<MealSuggestionResult>;

/// <summary>
/// The model proposes; Mizan decides what the proposal is (#175). Each suggestion must name a recipe
/// the person can read or a catalogue food, and its nutrition is that recipe's or food's at the
/// amount given. One that names neither is dropped. Meals the active plan has for today and that are
/// not logged come first; a suggestion that goes over what is left of a ceiling target comes last
/// and is marked.
/// </summary>
public sealed class SuggestMealsCommandHandler : IRequestHandler<SuggestMealsCommand, MealSuggestionResult>
{
    private const int CandidatesPerFood = 20;

    private readonly INutritionAiService _ai;
    private readonly ICurrentUserService _currentUser;
    private readonly IMizanDbContext _context;
    private readonly ISender _sender;
    private readonly IUserClock _clock;

    public SuggestMealsCommandHandler(
        INutritionAiService ai, ICurrentUserService currentUser, IMizanDbContext context, ISender sender, IUserClock clock)
    {
        _ai = ai;
        _currentUser = currentUser;
        _context = context;
        _sender = sender;
        _clock = clock;
    }

    public async Task<MealSuggestionResult> Handle(SuggestMealsCommand request, CancellationToken cancellationToken)
    {
        var userId = _currentUser.UserId ?? throw new UnauthorizedAccessException();
        var proposed = await _ai.SuggestMealsAsync(userId, cancellationToken);

        var today = await _clock.TodayAsync(userId, cancellationToken);
        var day = await _sender.Send(new GetDailyNutritionQuery { Date = today }, cancellationToken);
        var planDay = await _sender.Send(new GetPlanDayQuery(today), cancellationToken);
        var targets = DayTargets.From(day.TargetCalories, day.TargetProtein, day.TargetCarbs, day.TargetFat,
            carbCeilingByMode: string.Equals(planDay?.Rules.MacroMode, nameof(MacroMode.Keto), StringComparison.OrdinalIgnoreCase));
        var left = RecipeFit.Remaining(new Macros(day.TotalCalories, day.TotalProtein, day.TotalCarbs, day.TotalFat), targets);

        var planned = Planned(planDay);
        var resolved = await ResolveAsync(userId, proposed.Suggestions, cancellationToken);
        var dropped = proposed.Suggestions.Count - resolved.Count;

        var all = planned.Concat(resolved)
            .Select(s => s with { OverTarget = targets.CarbsAreCeiling && targets.Carbs is > 0 && s.Carbs > Math.Max(0m, left.Carbs) })
            .Select((s, index) => (s, index))
            .OrderBy(x => x.s.PlanEntryId is null)
            .ThenBy(x => x.s.OverTarget)
            .ThenBy(x => x.index)
            .Select(x => x.s)
            .ToList();

        var notes = new List<string>();
        if (!string.IsNullOrWhiteSpace(proposed.Note)) notes.Add(proposed.Note.Trim());
        if (dropped > 0) notes.Add($"{dropped} {(dropped == 1 ? "idea was" : "ideas were")} left out: not a recipe or food Mizan knows.");
        if (all.Any(s => s.OverTarget)) notes.Add($"Marked ideas go over the {targets.Carbs:0} g carb limit for today.");

        return new MealSuggestionResult { Suggestions = all, Note = notes.Count == 0 ? null : string.Join(" ", notes) };
    }

    /// <summary>The active plan's entries for today that are not logged and have nutrition.</summary>
    private static IEnumerable<MealSuggestion> Planned(Contracts.Planning.PlanDayViewDto? planDay) =>
        planDay is null
            ? []
            : planDay.Day.Slots.SelectMany(slot => slot.Entries)
                .Where(e => !e.Logged && e.Nutrition is not null && (e.RecipeId is not null || e.FoodId is not null))
                .Select(e => new MealSuggestion
                {
                    Title = e.RecipeTitle ?? e.FoodName ?? "Planned meal",
                    Description = $"On your plan for {e.Slot.ToLowerInvariant()} today.",
                    Reason = "It is the next planned meal that is not logged yet.",
                    RecipeId = e.RecipeId,
                    Servings = e.Servings,
                    FoodId = e.FoodId,
                    FoodName = e.FoodName,
                    Grams = e.Grams,
                    PlanEntryId = e.Id,
                    PlanId = planDay.PlanId,
                    Calories = e.Nutrition!.Calories,
                    Protein = e.Nutrition.ProteinGrams,
                    Carbs = e.Nutrition.CarbsGrams,
                    Fat = e.Nutrition.FatGrams,
                });

    private async Task<List<MealSuggestion>> ResolveAsync(Guid userId, IReadOnlyList<MealSuggestion> proposed, CancellationToken cancellationToken)
    {
        var recipeIds = proposed.Where(s => s.RecipeId is not null).Select(s => s.RecipeId!.Value).Distinct().ToList();
        var readable = await _context.Recipes.AsNoTracking()
            .Where(r => recipeIds.Contains(r.Id) && (r.UserId == userId || r.IsPublic))
            .Select(r => new { r.Id, r.Title })
            .ToDictionaryAsync(r => r.Id, r => r.Title, cancellationToken);
        var perServing = await RecipeNutritionLookup.ForRecipesAsync(_context, readable.Keys.ToList(), cancellationToken);

        var resolved = new List<MealSuggestion>();
        foreach (var suggestion in proposed)
        {
            if (suggestion.RecipeId is { } recipeId && readable.TryGetValue(recipeId, out var title) && perServing.TryGetValue(recipeId, out var n))
            {
                var servings = suggestion.Servings is > 0 ? suggestion.Servings.Value : 1m;
                resolved.Add(suggestion with
                {
                    Title = title,
                    FoodName = null,
                    Grams = null,
                    Servings = servings,
                    Calories = Math.Round(n.Calories * servings, 1),
                    Protein = Math.Round(n.ProteinGrams * servings, 1),
                    Carbs = Math.Round(n.CarbsGrams * servings, 1),
                    Fat = Math.Round(n.FatGrams * servings, 1),
                });
                continue;
            }

            if (suggestion.FoodName is { } name && suggestion.Grams is > 0
                && (await FindFoodAsync(userId, name, cancellationToken)
                    ?? (FoodNameMatch.WithoutPreparation(name) is { } plain ? await FindFoodAsync(userId, plain, cancellationToken) : null)) is { } food)
            {
                var factor = suggestion.Grams.Value / 100m;
                resolved.Add(suggestion with
                {
                    RecipeId = null,
                    Servings = null,
                    FoodId = food.Id,
                    FoodName = food.Name,
                    Calories = Math.Round(food.CaloriesPer100g * factor, 1),
                    Protein = Math.Round(food.ProteinPer100g * factor, 1),
                    Carbs = Math.Round(food.CarbsPer100g * factor, 1),
                    Fat = Math.Round(food.FatPer100g * factor, 1),
                });
            }
        }
        return resolved;
    }

    private async Task<Domain.Entities.Food?> FindFoodAsync(Guid userId, string name, CancellationToken cancellationToken)
    {
        var candidates = new Dictionary<Guid, Domain.Entities.Food>();
        foreach (var key in FoodNameMatch.SearchKeys(name))
        {
            var found = await _context.Foods.AsNoTracking()
                .Where(f => (f.UserId == null || f.UserId == userId) && f.Name.ToLower().Contains(key))
                .OrderByDescending(f => f.UserId == userId).ThenByDescending(f => f.IsVerified).ThenBy(f => f.Name.Length)
                .Take(CandidatesPerFood)
                .ToListAsync(cancellationToken);
            foreach (var food in found) candidates.TryAdd(food.Id, food);
        }
        return FoodNameMatch.Pick(name, candidates.Values.OrderByDescending(f => f.UserId == userId), f => f.Name, allowContained: false);
    }
}
