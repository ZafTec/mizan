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

/// <summary>A saved recipe offered to a plan, with one serving's nutrition, when known, and cost.</summary>
public sealed record PricedRecipe(Recipe Recipe, EntryNutrition? PerServing, CostSummary Cost);

/// <param name="Options">What may take a line's place to bring a cost down: the foods with a price, per gram, and the recipes whose every ingredient is priced, per serving. For one person.</param>
public sealed record PricedOptions(
    IReadOnlyList<PricedRecipe> Recipes,
    IReadOnlyList<Food> Foods,
    IReadOnlyDictionary<Guid, FoodPriceQuote> Quotes,
    IReadOnlyList<BudgetRepair.Option> Options);

/// <summary>
/// The foods and recipes a person's plan can be made of, with what each costs in their region. A generated draft, the
/// budget check and the cheaper swaps all choose from this, so they agree on what is affordable, and only the first
/// needs a model.
/// </summary>
public sealed class PricedOptionsReader
{
    /// <summary>Priced foods told to a model, whose context is paid for by the word.</summary>
    public const int ForAModel = 40;

    /// <summary>Priced foods code looks through.</summary>
    public const int ForCode = 200;

    private const int MaxRecipes = 30;
    private const int MaxFoods = 80;
    private const int FoodsPerWord = 5;

    private readonly IMizanDbContext _context;
    private readonly IHouseholdAccess _households;
    private readonly PriceBookReader _prices;

    public PricedOptionsReader(IMizanDbContext context, IHouseholdAccess households, PriceBookReader prices)
    {
        _context = context;
        _households = households;
        _prices = prices;
    }

    /// <param name="personal">False leaves out the person's recipes and own foods, as when they are withheld or the plan is someone else's.</param>
    public async Task<PricedOptions> ReadAsync(
        Guid userId, PlanRules rules, string? preference, bool personal, PriceRegionInfo region, int pricedFoods, CancellationToken cancellationToken)
    {
        var options = new List<BudgetRepair.Option>();
        var recipes = new List<PricedRecipe>();
        if (personal)
        {
            var households = await _households.AccessibleIdsAsync(cancellationToken);
            var rows = await _context.Recipes.AsNoTracking().Include(r => r.Ingredients)
                .Where(r => r.UserId == userId || (r.HouseholdId != null && households.Contains(r.HouseholdId.Value)))
                .OrderByDescending(r => r.UpdatedAt)
                .Take(MaxRecipes)
                .ToListAsync(cancellationToken);
            if (rows.Count > 0)
            {
                var perServing = await RecipeNutritionLookup.ForRecipesAsync(_context, rows, null, cancellationToken);
                var costs = await ServingCostsAsync(rows, region, cancellationToken);
                foreach (var row in rows)
                {
                    var nutrition = perServing.TryGetValue(row.Id, out var n)
                        ? new EntryNutrition(n.Calories, n.ProteinGrams, n.CarbsGrams, n.FatGrams, n.FiberGrams)
                        : (EntryNutrition?)null;
                    var cost = costs[row.Id];
                    recipes.Add(new PricedRecipe(row, nutrition, cost));
                    // Only a fully priced recipe may replace a line: a partial price would look cheaper than it is.
                    var allowed = !row.Ingredients.Any(i => i.FoodId is { } f && (rules.ForbiddenFoodIds.Contains(f) || (rules.AllowedFoodIds.Count > 0 && !rules.AllowedFoodIds.Contains(f))));
                    if (allowed && nutrition is { } known && cost.PricedItems > 0 && cost.PricedItems == cost.TotalItems)
                        options.Add(new BudgetRepair.Option(BudgetRepair.ItemKind.Recipe, row.Id, row.Title, known, cost.Total));
                }
            }
        }

        var foods = await FoodsAsync(userId, personal, rules, preference, region.Code, pricedFoods, cancellationToken);
        var quotes = await _prices.QuotesAsync(foods, region, cancellationToken);
        foreach (var food in foods)
        {
            if (quotes.TryGetValue(food.Id, out var quote) && quote.PricePerGram > 0)
                options.Add(new BudgetRepair.Option(BudgetRepair.ItemKind.Food, food.Id, food.Name,
                    new EntryNutrition(food.CaloriesPer100g / 100m, food.ProteinPer100g / 100m, food.CarbsPer100g / 100m,
                        food.FatPer100g / 100m, (food.FiberPer100g ?? 0m) / 100m),
                    quote.PricePerGram));
        }
        return new PricedOptions(recipes, foods, quotes, options);
    }

    /// <summary>
    /// One serving of each recipe costed as a plan entry is (<see cref="PlanCosting"/>), so the
    /// figure the model reads is the one the draft's cost table will show.
    /// </summary>
    private async Task<Dictionary<Guid, CostSummary>> ServingCostsAsync(
        IReadOnlyList<Recipe> recipes, PriceRegionInfo region, CancellationToken cancellationToken)
    {
        var foodIds = recipes.SelectMany(r => r.Ingredients).Where(i => i.FoodId != null).Select(i => i.FoodId!.Value).Distinct().ToList();
        var foods = foodIds.Count == 0
            ? new Dictionary<Guid, Food>()
            : await _context.Foods.AsNoTracking().Where(f => foodIds.Contains(f.Id)).ToDictionaryAsync(f => f.Id, cancellationToken);
        var quotes = await _prices.QuotesAsync(foods.Values, region, cancellationToken);
        var byId = recipes.ToDictionary(r => r.Id);
        return recipes.ToDictionary(r => r.Id, r => PlanCosting.Cost(
            [new PlanEntry { Id = Guid.NewGuid(), Kind = PlanEntryKind.Recipe, RecipeId = r.Id, Servings = 1m }],
            1, byId, foods, quotes, region.Currency).Summary);
    }

    /// <summary>
    /// The allow list when there is one; otherwise foods the preference names and foods with a
    /// price in the region. Forbidden foods are never offered. Own foods only on the planning axis.
    /// </summary>
    private async Task<List<Food>> FoodsAsync(
        Guid userId, bool personal, PlanRules rules, string? preference, string region, int pricedFoods, CancellationToken cancellationToken)
    {
        var usable = _context.Foods.AsNoTracking()
            .Where(f => f.UserId == null || (personal && f.UserId == userId))
            .Where(f => !rules.ForbiddenFoodIds.Contains(f.Id));

        if (rules.AllowedFoodIds.Count > 0)
        {
            return await usable.Where(f => rules.AllowedFoodIds.Contains(f.Id))
                .OrderBy(f => f.Name).Take(Math.Max(MaxFoods, pricedFoods)).ToListAsync(cancellationToken);
        }

        var found = new Dictionary<Guid, Food>();
        foreach (var word in MealPlanContextBuilder.Words(preference))
        {
            var matches = await usable.Where(f => f.Name.ToLower().Contains(word))
                .OrderByDescending(f => f.IsVerified).ThenBy(f => f.Name.Length)
                .Take(FoodsPerWord).ToListAsync(cancellationToken);
            foreach (var food in matches) found.TryAdd(food.Id, food);
        }

        var pricedIds = await _context.FoodPrices.AsNoTracking()
            .Where(p => p.RegionCode == region)
            .GroupBy(p => p.FoodId)
            .OrderByDescending(g => g.Max(p => p.ObservedAt))
            .Select(g => g.Key)
            .Take(pricedFoods)
            .ToListAsync(cancellationToken);
        if (pricedIds.Count > 0)
        {
            foreach (var food in await usable.Where(f => pricedIds.Contains(f.Id)).ToListAsync(cancellationToken))
                found.TryAdd(food.Id, food);
        }

        return found.Values.OrderBy(f => f.Name).Take(Math.Max(MaxFoods, pricedFoods)).ToList();
    }
}
