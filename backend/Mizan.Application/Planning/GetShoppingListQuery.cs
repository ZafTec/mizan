using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Hybrid;
using Mizan.Application.Common;
using Mizan.Application.Interfaces;
using Mizan.Application.Prices;
using Mizan.Contracts.Planning;
using Mizan.Domain.Planning;
using Mizan.Domain.Pricing;

namespace Mizan.Application.Planning;

/// <summary>
/// One list with its items, ordered by prep session and then by sort order,
/// each line costed at the viewer's region prices. Null for anyone who may not see it.
/// </summary>
public record GetShoppingListQuery(Guid Id) : IRequest<ShoppingListDetailDto?>;

public class GetShoppingListQueryHandler : IRequestHandler<GetShoppingListQuery, ShoppingListDetailDto?>
{
    private static readonly HybridCacheEntryOptions CacheOptions = new()
    {
        Expiration = TimeSpan.FromHours(1),
        LocalCacheExpiration = TimeSpan.FromMinutes(5)
    };

    private readonly IMizanDbContext _context;
    private readonly ICurrentUserService _currentUser;
    private readonly ShoppingListAccess _access;
    private readonly PriceBookReader _prices;
    private readonly HybridCache _cache;

    public GetShoppingListQueryHandler(
        IMizanDbContext context, ICurrentUserService currentUser, ShoppingListAccess access, PriceBookReader prices, HybridCache cache)
    {
        _context = context;
        _currentUser = currentUser;
        _access = access;
        _prices = prices;
        _cache = cache;
    }

    public async Task<ShoppingListDetailDto?> Handle(GetShoppingListQuery request, CancellationToken cancellationToken)
    {
        var userId = _currentUser.UserId ?? throw new UnauthorizedAccessException("User must be authenticated");
        var list = await _cache.GetOrCreateAsync(
            $"shopping-list:{request.Id}:{userId}:{GrantContext.KeyFor(_currentUser.Grant)}",
            (self: this, request, userId),
            static (state, ct) => state.self.LoadAsync(state.request, state.userId, ct),
            CacheOptions,
            tags: [CacheTags.ShoppingList(request.Id), CacheTags.Foods, CacheTags.Prices, CacheTags.PriceRegion(userId)],
            cancellationToken: cancellationToken);
        if (list?.MealPlanId is not { } planId || list.GeneratedAt is not { } generatedAt) return list;

        // Read beside the cache: a change to the plan does not clear the list's entry (#223).
        var changedAt = await _context.MealPlans.AsNoTracking()
            .Where(p => p.Id == planId).Select(p => p.EntriesChangedAt).FirstOrDefaultAsync(cancellationToken);
        return changedAt > generatedAt ? list with { PlanChangedSince = true } : list;
    }

    private async ValueTask<ShoppingListDetailDto?> LoadAsync(GetShoppingListQuery request, Guid userId, CancellationToken cancellationToken)
    {
        Domain.Entities.ShoppingList list;
        try
        {
            list = await _access.LoadReadableAsync(request.Id, cancellationToken);
        }
        catch (Exceptions.EntityNotFoundException)
        {
            return null;
        }

        var foodIds = list.Items.Where(i => i.FoodId.HasValue).Select(i => i.FoodId!.Value).Distinct().ToList();
        var foods = foodIds.Count == 0
            ? new Dictionary<Guid, Domain.Entities.Food>()
            : await _context.Foods.AsNoTracking().Where(f => foodIds.Contains(f.Id)).ToDictionaryAsync(f => f.Id, cancellationToken);
        var region = await _prices.RegionForAsync(userId, cancellationToken);
        var usUnits = ShoppingAmounts.UsesUsUnits(region.Code);
        var quotes = await _prices.QuotesAsync(foods.Values, region, cancellationToken);
        var sessionIds = list.Items.Where(i => i.PrepSessionId.HasValue).Select(i => i.PrepSessionId!.Value).Distinct().ToList();
        var sessions = sessionIds.Count == 0
            ? new Dictionary<Guid, (int Day, string Title)>()
            : await _context.PrepSessions.AsNoTracking().Where(s => sessionIds.Contains(s.Id))
                .ToDictionaryAsync(s => s.Id, s => (Day: s.DayIndex, Title: s.Title), cancellationToken);
        var plan = list.MealPlanId is { } planId
            ? await _context.MealPlans.AsNoTracking().Where(p => p.Id == planId).Select(p => new { p.Name, p.Slug }).FirstOrDefaultAsync(cancellationToken)
            : null;
        var planName = plan?.Name;

        var ordered = list.Items
            .OrderBy(i => i.PrepSessionId.HasValue ? 0 : 1)
            .ThenBy(i => i.PrepSessionId is { } s && sessions.TryGetValue(s, out var session) ? session.Day : int.MaxValue)
            .ThenBy(i => i.PrepSessionId)
            .ThenBy(i => i.SortOrder)
            .ThenBy(i => i.ItemName, StringComparer.OrdinalIgnoreCase)
            .ToList();
        // A line whose food left the catalogue is costed as a line without a food.
        CostSummary CostOf(IEnumerable<Domain.Entities.ShoppingListItem> some) => PlanCostCalculator.Cost(
            some.Select(i => new ShoppingDraftItem(
                i.FoodId is { } f && foods.ContainsKey(f) ? f : null, i.ItemName, i.Grams, i.Amount, i.Unit, i.NeedsReview, i.PrepSessionId, 1)),
            quotes,
            region.Currency);
        var cost = CostOf(ordered);
        // What is at home is not bought, so the totals leave it out. Each line still shows its own price.
        var toBuy = ordered.Any(i => i.HaveAtHome) ? CostOf(ordered.Where(i => !i.HaveAtHome)) : cost;

        var items = ordered
            .Select((i, index) => new ShoppingListItemDto
            {
                Id = i.Id,
                FoodId = i.FoodId,
                FoodName = i.FoodId is { } f && foods.TryGetValue(f, out var food) ? food.Name : null,
                ItemName = i.ItemName,
                Amount = i.Amount,
                Unit = i.Unit,
                Grams = i.Grams,
                Category = i.Category,
                NeedsReview = i.NeedsReview,
                PrepSessionId = i.PrepSessionId,
                PrepSessionTitle = i.PrepSessionId is { } p && sessions.TryGetValue(p, out var ps) ? ps.Title : null,
                SortOrder = i.SortOrder,
                IsChecked = i.IsChecked,
                HaveAtHome = i.HaveAtHome,
                PaidPrice = i.PaidPrice,
                PaidCurrency = i.PaidCurrency,
                PaidAt = i.PaidAt,
                Cost = cost.Items[index].Cost,
                CostConfidence = cost.Items[index].Confidence?.ToString(),
                UnpricedReason = cost.Items[index].Reason,
                CostToBuy = cost.Items[index].CostToBuy,
                Packs = cost.Items[index].Packs,
                PackGrams = cost.Items[index].PackGrams,
                PackPrice = cost.Items[index].PackPrice,
                CostBasis = cost.Items[index].CostBasis,
                AmountText = ShoppingAmounts.Text(i.Grams, i.Amount, i.Unit, usUnits),
                ReviewReason = ShoppingAmounts.ReviewReason(i.NeedsReview, i.FoodId, i.Grams, i.Amount),
            })
            .ToList();

        // A price paid in another currency, from before the person changed region, is shown on its line and not added up.
        bool InCurrency(string? currency) => string.Equals(currency, region.Currency, StringComparison.OrdinalIgnoreCase);
        var money = ShoppingMoney.Of(items.Select(i => new ShoppingMoneyLine(
            i.CostToBuy, InCurrency(i.PaidCurrency) ? i.PaidPrice : null, i.IsChecked, i.HaveAtHome)));
        var expected = toBuy.PricedItems == 0 && money.Paid == 0 ? (decimal?)null : money.Expected;
        var standing = list.Budget is { } budget && InCurrency(list.BudgetCurrency) ? BudgetStanding.Of(budget, money.Expected) : null;

        return new ShoppingListDetailDto
        {
            Id = list.Id,
            Slug = list.Slug,
            Name = list.Name,
            UserId = list.UserId,
            HouseholdId = list.HouseholdId,
            MealPlanId = list.MealPlanId,
            MealPlanName = planName,
            MealPlanSlug = plan?.Slug,
            GeneratedAt = list.GeneratedAt,
            Items = items,
            TotalItems = items.Count,
            CheckedItems = items.Count(i => i.IsChecked),
            NeedsReviewCount = items.Count(i => i.NeedsReview),
            CanEdit = await _access.CanEditAsync(list, cancellationToken),
            Currency = region.Currency,
            TotalCost = PlanCosting.PricedTotal(toBuy),
            CostCoverage = toBuy.Coverage,
            CostConfidence = toBuy.LowestConfidence?.ToString(),
            UnpricedCount = toBuy.Unpriced.Count(),
            RemainingCost = toBuy.PricedItems == 0
                ? null
                : Math.Round(items.Where(i => !i.IsChecked && !i.HaveAtHome && i.PaidPrice is null && i.Cost.HasValue).Sum(i => i.Cost!.Value), 2),
            TotalCostToBuy = toBuy.PricedItems == 0 ? null : toBuy.TotalToBuy,
            RemainingCostToBuy = toBuy.PricedItems == 0 ? null : money.ToBuy,
            Budget = list.Budget,
            BudgetCurrency = list.BudgetCurrency,
            BudgetFromPlan = list.BudgetFromPlan,
            PaidTotal = money.Paid,
            ExpectedTotal = expected,
            BudgetLeft = standing?.Left,
            BudgetShare = standing?.Share,
            OverBudget = standing?.Over ?? false,
            AtHomeItems = items.Count(i => i.HaveAtHome),
            CreatedAt = list.CreatedAt,
            UpdatedAt = list.UpdatedAt,
        };
    }
}
