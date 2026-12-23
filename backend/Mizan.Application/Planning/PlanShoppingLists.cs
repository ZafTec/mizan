using Microsoft.EntityFrameworkCore;
using Mizan.Application.Interfaces;
using Mizan.Domain.Entities;
using Mizan.Domain.Planning;

namespace Mizan.Application.Planning;

/// <summary>
/// The shopping list of a plan: made with it, and brought up to date from it, with <see cref="ShoppingAggregator"/>.
/// The list keeps the plan's budget, when it has one, until the person gives the list its own.
/// Nothing is saved here, so the list and the plan are saved together.
/// </summary>
public sealed class PlanShoppingLists
{
    private readonly IMizanDbContext _context;

    public PlanShoppingLists(IMizanDbContext context) => _context = context;

    /// <summary>The list made with a plan that has entries, or null when it has none or already has a list.</summary>
    public async Task<ShoppingList?> MakeWithPlanAsync(MealPlan plan, Guid userId, CancellationToken cancellationToken)
    {
        if (plan.Entries.Count == 0 || await _context.ShoppingLists.AnyAsync(l => l.MealPlanId == plan.Id, cancellationToken)) return null;
        return (await MakeAsync(plan, userId, name: null, cancellationToken)).List;
    }

    public async Task<(ShoppingList List, IReadOnlyList<ShoppingDraftItem> Items)> MakeAsync(
        MealPlan plan, Guid userId, string? name, CancellationToken cancellationToken)
    {
        var list = new ShoppingList
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            HouseholdId = plan.HouseholdId,
            Name = string.IsNullOrWhiteSpace(name)
                ? (string.IsNullOrWhiteSpace(plan.Name) ? "Shopping list" : $"{plan.Name} shopping list")
                : name.Trim(),
            BudgetFromPlan = true,
            CreatedAt = DateTime.UtcNow,
        };
        _context.ShoppingLists.Add(list);
        var items = await ItemsAsync(plan, cancellationToken);
        Fill(list, plan, items, order: 0, kept: new Dictionary<string, ShoppingListItem>());
        return (list, items);
    }

    /// <summary>
    /// The list's items replaced with the plan's as it stands now. A line that is still needed keeps its tick, whether
    /// it is at home, and what was paid for it (#222). What the person typed in stays, and so does a line that was
    /// paid for, because the money was spent.
    /// </summary>
    public async Task<IReadOnlyList<ShoppingDraftItem>> UpdateAsync(ShoppingList list, MealPlan plan, string? name, CancellationToken cancellationToken)
    {
        var items = await ItemsAsync(plan, cancellationToken);
        var planKeys = items.Select(i => Key(i.FoodId, i.Name, i.PrepSessionId)).ToHashSet(StringComparer.Ordinal);
        var replaced = list.Items
            .Where(i => planKeys.Contains(Key(i.FoodId, i.ItemName, i.PrepSessionId)) || (!i.AddedByHand && i.PaidPrice is null))
            .ToList();
        var kept = replaced
            .GroupBy(i => Key(i.FoodId, i.ItemName, i.PrepSessionId), StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(i => i.PaidPrice.HasValue).ThenByDescending(i => i.IsChecked).First(), StringComparer.Ordinal);
        var order = list.Items.Except(replaced).Select(i => i.SortOrder + 1).DefaultIfEmpty(0).Max();
        _context.ShoppingListItems.RemoveRange(replaced);
        if (!string.IsNullOrWhiteSpace(name)) list.Name = name.Trim();

        // A purchase follows its line, so entering the price again changes it and does not add another.
        var fresh = Fill(list, plan, items, order, kept);
        var paidIds = kept.Values.Where(i => i.PaidPrice.HasValue).Select(i => i.Id).ToList();
        if (paidIds.Count > 0)
        {
            var purchases = await _context.FoodPurchases.Where(p => p.ShoppingListItemId != null && paidIds.Contains(p.ShoppingListItemId.Value)).ToListAsync(cancellationToken);
            foreach (var purchase in purchases)
                if (fresh.TryGetValue(purchase.ShoppingListItemId!.Value, out var item)) purchase.ShoppingListItemId = item.Id;
        }
        return items;
    }

    /// <summary>Gives the lists that keep the plan's budget the one it has now, and returns them for their caches.</summary>
    public async Task<IReadOnlyList<ShoppingList>> FollowBudgetAsync(MealPlan plan, CancellationToken cancellationToken)
    {
        var lists = await _context.ShoppingLists.Where(l => l.MealPlanId == plan.Id && l.BudgetFromPlan).ToListAsync(cancellationToken);
        foreach (var list in lists) TakeBudget(list, plan);
        return lists;
    }

    public static void TakeBudget(ShoppingList list, MealPlan? plan)
    {
        list.BudgetFromPlan = true;
        list.Budget = plan?.Rules.BudgetFor(plan.DurationDays);
        list.BudgetCurrency = list.Budget is null ? null : plan?.Rules.Currency;
    }

    /// <summary>Adds the items, and returns the new item that took the place of each kept one.</summary>
    private Dictionary<Guid, ShoppingListItem> Fill(
        ShoppingList list, MealPlan plan, IReadOnlyList<ShoppingDraftItem> items, int order, IReadOnlyDictionary<string, ShoppingListItem> kept)
    {
        var now = DateTime.UtcNow;
        list.MealPlanId = plan.Id;
        list.GeneratedAt = now;
        list.UpdatedAt = now;
        if (list.BudgetFromPlan) TakeBudget(list, plan);

        var fresh = new Dictionary<Guid, ShoppingListItem>();
        foreach (var item in items)
        {
            var old = kept.GetValueOrDefault(Key(item.FoodId, item.Name, item.PrepSessionId));
            var row = new ShoppingListItem
            {
                Id = Guid.NewGuid(),
                ShoppingListId = list.Id,
                FoodId = item.FoodId,
                ItemName = item.Name,
                Grams = item.Grams,
                Amount = item.Amount,
                Unit = item.Unit,
                NeedsReview = item.NeedsReview,
                PrepSessionId = item.PrepSessionId,
                SortOrder = order++,
                IsChecked = old?.IsChecked ?? false,
                HaveAtHome = old?.HaveAtHome ?? false,
                PaidPrice = old?.PaidPrice,
                PaidCurrency = old?.PaidCurrency,
                PaidAt = old?.PaidAt,
            };
            if (old is not null) fresh[old.Id] = row;
            _context.ShoppingListItems.Add(row);
        }
        return fresh;
    }

    private async Task<IReadOnlyList<ShoppingDraftItem>> ItemsAsync(MealPlan plan, CancellationToken cancellationToken)
    {
        var recipeIds = plan.Entries.Where(e => e.RecipeId.HasValue).Select(e => e.RecipeId!.Value).Distinct().ToList();
        var recipes = recipeIds.Count == 0
            ? new Dictionary<Guid, Recipe>()
            : await _context.Recipes.AsNoTracking().Include(r => r.Ingredients)
                .Where(r => recipeIds.Contains(r.Id)).ToDictionaryAsync(r => r.Id, cancellationToken);
        var foodIds = plan.Entries.Where(e => e.FoodId.HasValue).Select(e => e.FoodId!.Value)
            .Concat(recipes.Values.SelectMany(r => r.Ingredients).Where(i => i.FoodId.HasValue).Select(i => i.FoodId!.Value))
            .Distinct().ToList();
        var foods = foodIds.Count == 0
            ? new Dictionary<Guid, Food>()
            : await _context.Foods.AsNoTracking().Where(f => foodIds.Contains(f.Id)).ToDictionaryAsync(f => f.Id, cancellationToken);
        return ShoppingAggregator.Aggregate(plan.Entries, recipes, foods, plan.People);
    }

    private static string Key(Guid? foodId, string name, Guid? session) =>
        (foodId?.ToString() ?? "text:" + ShoppingAggregator.NormalizeName(name)) + "|" + session;
}
