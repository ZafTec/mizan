using System.Globalization;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Mizan.Application.Common;
using Mizan.Application.Interfaces;
using Mizan.Application.Prices;
using Mizan.Domain.Ai;
using Mizan.Domain.Entities;
using Mizan.Domain.Planning;
using Mizan.Domain.Pricing;

namespace Mizan.Application.Planning;

/// <summary>What the model is told for one plan, and what code needs to check its answer against.</summary>
public sealed record MealPlanContext(
    string Text,
    IReadOnlyDictionary<Guid, string> Recipes,
    IReadOnlyList<Food> Foods,
    string Region,
    string Currency,
    IReadOnlyList<string> IncludedAxes,
    GoalTargets? Goal = null)
{
    /// <summary>
    /// What code may put in a line's place to bring the cost down: the offered foods with a price,
    /// per gram, and the recipes whose every ingredient is priced, per serving.
    /// </summary>
    public IReadOnlyList<BudgetRepair.Option> Options { get; init; } = [];
}

/// <summary>
/// Builds the context of a plan generation. What is personal comes through
/// <see cref="IDataAccessPolicy"/> and is absent when withheld: the goal needs the nutrition axis,
/// the person's recipes and own foods need the planning axis. The public catalogue and the price
/// book are not personal and are always offered, narrowed to the allow list, the foods the
/// preference names, and the foods that have a price (docs/AI.md#consent).
/// </summary>
public sealed class MealPlanContextBuilder
{
    private readonly IMizanDbContext _context;
    private readonly IDataAccessPolicy _policy;
    private readonly PricedOptionsReader _options;
    private readonly PriceBookReader _prices;

    public MealPlanContextBuilder(IMizanDbContext context, IDataAccessPolicy policy, PricedOptionsReader options, PriceBookReader prices)
    {
        _context = context;
        _policy = policy;
        _options = options;
        _prices = prices;
    }

    /// <param name="includeGoal">False when the caller already states the goal, as meal suggestions do.</param>
    public async Task<MealPlanContext> BuildAsync(
        Guid userId, PlanRules rules, string? preference, CancellationToken cancellationToken, bool includeGoal = true)
    {
        var axes = await _policy.ReadableAxesAsync(userId, userId, AccessPurpose.AiContext, cancellationToken);
        var region = await _prices.RegionForAsync(userId, cancellationToken);
        var currency = region.Currency;
        var text = new StringBuilder();
        var included = new List<string>();
        GoalTargets? goalTargets = null;

        if (axes.Contains(DataAxis.Nutrition))
        {
            var goal = await _context.UserGoals.AsNoTracking()
                .Where(g => g.UserId == userId && g.IsActive)
                .OrderByDescending(g => g.UpdatedAt)
                .Select(g => new { g.TargetCalories, g.TargetProteinGrams, g.TargetCarbsGrams, g.TargetFatGrams })
                .FirstOrDefaultAsync(cancellationToken);
            if (goal is not null && includeGoal)
            {
                goalTargets = new GoalTargets(goal.TargetCalories, goal.TargetProteinGrams, goal.TargetCarbsGrams, goal.TargetFatGrams);
                text.Append("## Goal\n").Append(CultureInfo.InvariantCulture,
                    $"Daily targets: {Num(goal.TargetCalories)} kcal, protein {Num(goal.TargetProteinGrams)} g, carbs {Num(goal.TargetCarbsGrams)} g, fat {Num(goal.TargetFatGrams)} g.\n\n");
            }
            included.Add("nutrition");
        }

        var personal = axes.Contains(DataAxis.Planning);
        if (personal) included.Add("planning");
        var offered = await _options.ReadAsync(userId, rules, preference, personal, region, PricedOptionsReader.ForAModel, cancellationToken);
        var recipes = offered.Recipes.ToDictionary(r => r.Recipe.Id, r => r.Recipe.Title);
        if (offered.Recipes.Count > 0)
        {
            text.Append(CultureInfo.InvariantCulture, $"## Your recipes (recipeId | title | serves | per serving | cost per serving in {currency})\n");
            foreach (var (recipe, nutrition, cost) in offered.Recipes)
            {
                text.Append(CultureInfo.InvariantCulture, $"{recipe.Id} | {Clean(recipe.Title)} | {recipe.Servings} | ");
                text.Append(nutrition is { } n
                    ? string.Create(CultureInfo.InvariantCulture, $"{n.Calories:0} kcal, P {n.ProteinGrams:0} g, C {n.CarbsGrams:0} g, F {n.FatGrams:0} g")
                    : "nutrition unknown");
                text.Append(" | ").Append(cost.PricedItems == 0
                    ? "no price"
                    : cost.PricedItems < cost.TotalItems
                        ? string.Create(CultureInfo.InvariantCulture, $"at least {cost.Total:0.##} ({cost.PricedItems} of {cost.TotalItems} ingredients priced)")
                        : string.Create(CultureInfo.InvariantCulture, $"{cost.Total:0.##}"));
                text.Append('\n');
            }
            text.Append('\n');
        }

        if (offered.Foods.Count > 0)
        {
            text.Append(CultureInfo.InvariantCulture, $"## Catalogue foods (name | per 100 g | price per 100 g in {currency})\n");
            foreach (var food in offered.Foods)
            {
                text.Append(CultureInfo.InvariantCulture,
                    $"{Clean(food.Name)} | {food.CaloriesPer100g:0} kcal, P {food.ProteinPer100g:0.#} g, C {food.CarbsPer100g:0.#} g, F {food.FatPer100g:0.#} g | ");
                text.Append(offered.Quotes.TryGetValue(food.Id, out var quote)
                    ? string.Create(CultureInfo.InvariantCulture, $"{quote.PricePerGram * 100m:0.##}")
                    : "no price");
                text.Append('\n');
            }
            text.Append('\n');
        }

        if (rules.ForbiddenFoodIds.Count > 0)
        {
            var forbidden = await _context.Foods.AsNoTracking()
                .Where(f => rules.ForbiddenFoodIds.Contains(f.Id))
                .Select(f => f.Name)
                .ToListAsync(cancellationToken);
            if (forbidden.Count > 0)
                text.Append("## Never use\n").Append(string.Join("\n", forbidden.Select(Clean))).Append("\n\n");
        }

        return new MealPlanContext(text.ToString(), recipes, offered.Foods, region.Code, currency, included, goalTargets) { Options = offered.Options };
    }

    /// <summary>The words of a preference worth searching the catalogue for.</summary>
    internal static IEnumerable<string> Words(string? preference) =>
        FoodNameMatch.Normalize(preference)
            .Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Select(w => new string(w.Where(char.IsLetter).ToArray()))
            .Where(w => w.Length >= 4)
            .Distinct()
            .Take(8);

    private static string Num(decimal? value) => value is { } v ? v.ToString("0", CultureInfo.InvariantCulture) : "not set";

    /// <summary>One line per item: a name with a line break or a bar in it cannot forge another row.</summary>
    private static string Clean(string value) => value.Replace('\n', ' ').Replace('\r', ' ').Replace('|', '/').Trim();
}
