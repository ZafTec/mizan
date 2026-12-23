using Microsoft.EntityFrameworkCore;
using Mizan.Application.Interfaces;
using Mizan.Domain.Entities;
using Mizan.Domain.Pricing;

namespace Mizan.Application.Prices;

/// <summary>What happened to a product's price when its match changed.</summary>
public static class MatchedPrice
{
    public const string Saved = "saved";

    /// <summary>Nobody knows how much one listing holds, so its price cannot be compared.</summary>
    public const string NeedsSize = "needs_size";

    /// <summary>The source has not shown a price for the product yet.</summary>
    public const string NothingSeen = "no_price_seen";

    /// <summary>The source quoted another currency than its region's.</summary>
    public const string OtherCurrency = "other_currency";

    /// <summary>The product has no food, or is ignored: it stores no price.</summary>
    public const string NotMatched = "not_matched";
}

/// <summary>
/// Keeps the price book in step with the product matches (#329). A match stores the price that was
/// last seen at once, a corrected match corrects the prices it stored, and a clear match
/// (<see cref="ProductMatch"/>) is made without a person. The caller saves the changes and clears the
/// price cache.
/// </summary>
public sealed class PriceMatcher
{
    private readonly IMizanDbContext _context;
    private readonly PriceAliasSuggester _suggester;
    private readonly PriceBookReader _prices;

    public PriceMatcher(IMizanDbContext context, PriceAliasSuggester suggester, PriceBookReader prices)
    {
        _context = context;
        _suggester = suggester;
        _prices = prices;
    }

    /// <summary>
    /// Stores the last seen price of each matched product, unless that very price is stored already.
    /// The aliases must have their source and its region loaded.
    /// </summary>
    public async Task<IReadOnlyDictionary<Guid, string>> StoreAsync(IReadOnlyCollection<PriceSourceAlias> aliases, CancellationToken cancellationToken)
    {
        var outcomes = new Dictionary<Guid, string>();
        var foodIds = aliases.Where(a => a.FoodId.HasValue).Select(a => a.FoodId!.Value).Distinct().ToList();
        var foods = foodIds.Count == 0
            ? []
            : await _context.Foods.AsNoTracking().Where(f => foodIds.Contains(f.Id)).ToDictionaryAsync(f => f.Id, cancellationToken);
        var sourceIds = aliases.Select(a => a.SourceId).Distinct().ToList();
        var seenAt = aliases.Where(a => a.LastSeenAt.HasValue).Select(a => Utc(a.LastSeenAt!.Value)).Distinct().ToList();
        var stored = foodIds.Count == 0 || seenAt.Count == 0
            ? []
            : await _context.FoodPrices
                .Where(p => p.SourceId != null && sourceIds.Contains(p.SourceId.Value) && foodIds.Contains(p.FoodId) && seenAt.Contains(p.ObservedAt))
                .ToListAsync(cancellationToken);

        var now = DateTime.UtcNow;
        foreach (var alias in aliases)
        {
            if (alias.FoodId is not { } foodId || alias.Ignored) { outcomes[alias.Id] = MatchedPrice.NotMatched; continue; }
            if (alias.LastSeenPrice is not > 0 || alias.LastSeenAt is not { } at) { outcomes[alias.Id] = MatchedPrice.NothingSeen; continue; }
            if (!InRegionCurrency(alias)) { outcomes[alias.Id] = MatchedPrice.OtherCurrency; continue; }
            if (SizeOf(alias) is not { } size) { outcomes[alias.Id] = MatchedPrice.NeedsSize; continue; }

            var price = PriceOf(alias, foodId, size, Utc(at), now);
            if (!foods.TryGetValue(foodId, out var food) || PriceBook.PerGram(price, food) is null)
            {
                outcomes[alias.Id] = MatchedPrice.NeedsSize;
                continue;
            }

            outcomes[alias.Id] = MatchedPrice.Saved;
            var same = stored.FirstOrDefault(p => p.FoodId == foodId && p.SourceId == alias.SourceId && p.ObservedAt == price.ObservedAt
                && p.Price == price.Price && p.Quantity == price.Quantity && p.Unit == price.Unit && (p.AliasId == null || p.AliasId == alias.Id));
            if (same is null)
            {
                _context.FoodPrices.Add(price);
                stored.Add(price);
            }
            else
            {
                same.AliasId = alias.Id;
            }
        }
        return outcomes;
    }

    /// <summary>
    /// Removes the prices a product stored under a match that no longer holds: another food, another
    /// size, or no match at all. <paramref name="previousFoodId"/> also finds prices from before each
    /// one named its product, by the product's page.
    /// </summary>
    public async Task<int> RemoveWrongAsync(PriceSourceAlias alias, Guid? previousFoodId, CancellationToken cancellationToken)
    {
        var url = alias.LastSeenUrl;
        var rows = await _context.FoodPrices
            .Where(p => p.AliasId == alias.Id
                || (previousFoodId != null && url != null && p.AliasId == null && p.SourceId == alias.SourceId && p.FoodId == previousFoodId && p.SourceUrl == url))
            .ToListAsync(cancellationToken);
        var kept = alias.Ignored ? null : alias.FoodId;
        var wrong = rows
            .Where(p => p.FoodId != kept
                || (alias.Quantity is { } q && PriceUnits.IsValid(alias.Unit) && (p.Quantity != q || p.Unit != PriceUnits.Normalize(alias.Unit!))))
            .ToList();
        _context.FoodPrices.RemoveRange(wrong);
        return wrong.Count;
    }

    /// <summary>
    /// Matches each waiting product that is plainly one food, and leaves the rest for review. A product whose
    /// match an administrator undid is never matched again. Returns the ones it matched.
    /// </summary>
    public async Task<IReadOnlyList<PriceSourceAlias>> MatchClearAsync(IReadOnlyCollection<PriceSourceAlias> aliases, CancellationToken cancellationToken)
    {
        var waiting = aliases
            .Where(a => a.FoodId is null && !a.Ignored && !a.NeedsHand && a.LastSeenPrice is > 0 && InRegionCurrency(a))
            .ToList();
        if (waiting.Count == 0) return [];

        var suggestions = await _suggester.SuggestAsync(waiting.Select(a => (a.Id, a.ProductName)).ToList(), cancellationToken);
        var now = DateTime.UtcNow;
        var matched = new List<PriceSourceAlias>();
        foreach (var region in waiting.Where(a => suggestions[a.Id].Clear).GroupBy(a => (a.Source.RegionCode, a.Source.Region.Currency)))
        {
            var foods = region.Select(a => suggestions[a.Id].Candidates[0]).DistinctBy(f => f.Id).ToList();
            var quotes = await _prices.QuotesAsync(foods, new PriceRegionInfo(region.Key.RegionCode, region.Key.Currency), cancellationToken);
            foreach (var alias in region)
            {
                var food = suggestions[alias.Id].Candidates[0];
                if (SizeOf(alias) is not { } size) continue;
                var perGram = PriceBook.PerGram(PriceOf(alias, food.Id, size, now, now), food);
                if (perGram is not { } price || !ProductMatch.PlausiblePrice(price, quotes.GetValueOrDefault(food.Id)?.PricePerGram)) continue;

                alias.FoodId = food.Id;
                alias.AutoMatchedAt = now;
                alias.UpdatedAt = now;
                matched.Add(alias);
            }
        }
        return matched;
    }

    public static ListingSize? SizeOf(PriceSourceAlias alias) => ProductMatch.Size(
        alias.ProductName, alias.Quantity, alias.Unit, alias.LastSeenQuantity, alias.LastSeenUnit, alias.LastSeenPack);

    /// <summary>A price in another currency cannot be compared with the region's; it is never converted. An old sighting kept no currency and is taken as the region's.</summary>
    public static bool InRegionCurrency(PriceSourceAlias alias) =>
        alias.LastSeenCurrency is null || string.Equals(alias.LastSeenCurrency, alias.Source.Region.Currency, StringComparison.OrdinalIgnoreCase);

    private static FoodPrice PriceOf(PriceSourceAlias alias, Guid foodId, ListingSize size, DateTime seenAt, DateTime now) => new()
    {
        Id = Guid.NewGuid(),
        FoodId = foodId,
        RegionCode = alias.Source.RegionCode,
        SourceId = alias.SourceId,
        AliasId = alias.Id,
        Price = alias.LastSeenPrice!.Value,
        Quantity = size.Quantity,
        Unit = size.Unit,
        IsPack = size.Pack,
        Confidence = PriceConfidence.Observed,
        ObservedAt = seenAt,
        SourceUrl = alias.LastSeenUrl,
        CreatedAt = now,
    };

    private static DateTime Utc(DateTime at) => DateTime.SpecifyKind(at, DateTimeKind.Utc);
}
