using Mizan.Domain.Entities;

namespace Mizan.Domain.Pricing;

/// <summary>
/// The price in force for one food in one region, per gram, with the row it
/// came from: <see cref="Price"/> for <see cref="Quantity"/> <see cref="Unit"/>
/// is what a shop or a person actually quoted.
/// </summary>
public sealed record FoodPriceQuote(
    Guid FoodId,
    string RegionCode,
    string Currency,
    decimal PricePerGram,
    PriceConfidence Confidence,
    DateTime ObservedAt,
    Guid? SourceId,
    string? SourceName,
    decimal Price = 0,
    decimal Quantity = 1,
    string Unit = PriceUnits.Kilogram,
    decimal? PackGrams = null)
{
    /// <summary>What one pack costs, when the price is for a whole pack: the quoted <see cref="Price"/>.</summary>
    public decimal? PackPrice => PackGrams is null ? null : Price;

    /// <summary>The same price per kilogram, to two places, so every surface compares like with like.</summary>
    public decimal PricePerKg => PriceBook.PerKg(PricePerGram);
}

/// <summary>
/// Picks the price for a food and region. While prices are fresh the order is what the person
/// paid, then Observed, then Reported, and the newest of a kind wins. A price older than
/// <see cref="FreshFor"/> gives way to any fresh one, so a shop that left the price book does not
/// hold its last price forever; among old prices the newest wins. An Estimated price only fills a
/// gap. Pure: callers load the candidate rows.
/// </summary>
public static class PriceBook
{
    /// <summary>How long a seen, reported or paid price outranks a newer one of a lower kind.</summary>
    public static readonly TimeSpan FreshFor = TimeSpan.FromDays(120);

    public static FoodPriceQuote? Quote(
        Food food,
        string regionCode,
        string currency,
        IEnumerable<FoodPrice> candidates,
        IReadOnlyDictionary<Guid, string>? sourceNames = null,
        DateTime? asOf = null)
    {
        FoodPrice? best = null;
        var bestRank = -1;
        foreach (var price in candidates)
        {
            if (price.FoodId != food.Id) continue;
            if (!string.Equals(price.RegionCode, regionCode, StringComparison.OrdinalIgnoreCase)) continue;
            if (PerGram(price, food) is null) continue;
            var rank = Rank(price, asOf);
            if (best is null || rank > bestRank || (rank == bestRank && price.ObservedAt > best.ObservedAt))
            {
                best = price;
                bestRank = rank;
            }
        }

        if (best is null) return null;
        if (best.AliasId is not null) best = Middle(food, best, candidates, asOf);
        var perGram = PerGram(best, food)!.Value;
        string? name = null;
        if (best.SourceId is { } sid && sourceNames is not null) sourceNames.TryGetValue(sid, out name);
        return new FoodPriceQuote(
            food.Id, regionCode, currency, perGram, best.Confidence, best.ObservedAt, best.SourceId, name,
            best.Price, best.Quantity, PriceUnits.Normalize(best.Unit), best.IsPack ? Grams(best, food) : null);
    }

    /// <summary>
    /// A shop sells one food under several brands, read seconds apart, and which was read last says nothing. Of those
    /// seen the same day as <paramref name="newest"/>, the one in the middle per gram prices the food; of two, the cheaper.
    /// </summary>
    private static FoodPrice Middle(Food food, FoodPrice newest, IEnumerable<FoodPrice> candidates, DateTime? asOf)
    {
        var shelf = candidates
            .Where(p => p.AliasId != null && p.FoodId == newest.FoodId && p.SourceId == newest.SourceId
                && string.Equals(p.RegionCode, newest.RegionCode, StringComparison.OrdinalIgnoreCase)
                && p.ObservedAt.Date == newest.ObservedAt.Date && Rank(p, asOf) == Rank(newest, asOf) && PerGram(p, food) is not null)
            .GroupBy(p => p.AliasId)
            .Select(g => g.MaxBy(p => p.ObservedAt)!)
            .OrderBy(p => PerGram(p, food)).ThenBy(p => p.AliasId)
            .ToList();
        return shelf[(shelf.Count - 1) / 2];
    }

    /// <summary>0 for an estimate, 1 for a real price that is no longer fresh, then higher with the confidence. Without a date every price is fresh.</summary>
    private static int Rank(FoodPrice price, DateTime? asOf) =>
        price.Confidence == PriceConfidence.Estimated ? 0
        : asOf is { } now && IsOutOfDate(price.Confidence, price.ObservedAt, now) ? 1
        : 1 + (int)price.Confidence;

    /// <summary>Whether a price is older than <see cref="FreshFor"/>. An estimate was never seen, so it does not age.</summary>
    public static bool IsOutOfDate(PriceConfidence confidence, DateTime observedAt, DateTime asOf) =>
        confidence != PriceConfidence.Estimated && asOf - observedAt > FreshFor;

    /// <summary>Quotes for many foods at once, keyed by food id. Foods without a usable price are absent.</summary>
    public static IReadOnlyDictionary<Guid, FoodPriceQuote> QuoteAll(
        IEnumerable<Food> foods,
        string regionCode,
        string currency,
        IEnumerable<FoodPrice> candidates,
        IReadOnlyDictionary<Guid, string>? sourceNames = null,
        DateTime? asOf = null)
    {
        var byFood = candidates.GroupBy(p => p.FoodId).ToDictionary(g => g.Key, g => g.ToList());
        var quotes = new Dictionary<Guid, FoodPriceQuote>();
        foreach (var food in foods)
        {
            if (!byFood.TryGetValue(food.Id, out var rows)) continue;
            var quote = Quote(food, regionCode, currency, rows, sourceNames, asOf);
            if (quote is not null) quotes[food.Id] = quote;
        }
        return quotes;
    }

    /// <summary>A price per gram as a price per kilogram, rounded to two places.</summary>
    public static decimal PerKg(decimal pricePerGram) => Math.Round(pricePerGram * 1000m, 2);

    /// <summary>Price per gram of one row, or null when its unit cannot be converted for this food.</summary>
    public static decimal? PerGram(FoodPrice price, Food food)
    {
        if (price.Price < 0) return null;
        var grams = Grams(price, food);
        return grams is > 0 ? price.Price / grams.Value : null;
    }

    /// <summary>The grams a row's <see cref="FoodPrice.Quantity"/> <see cref="FoodPrice.Unit"/> stands for, or null when it cannot be converted.</summary>
    private static decimal? Grams(FoodPrice price, Food food) =>
        PriceUnits.Grams(price.Quantity, price.Unit, PriceUnits.Normalize(price.Unit) is PriceUnits.Piece or PriceUnits.Dozen ? food.ServingSize : null);
}
