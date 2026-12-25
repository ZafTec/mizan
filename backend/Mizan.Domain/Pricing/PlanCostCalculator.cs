using Mizan.Domain.Planning;

namespace Mizan.Domain.Pricing;

/// <summary>
/// The cost of one shopping line, or why it has none. <see cref="Cost"/> is what the amount used costs;
/// <see cref="CostToBuy"/> what the shopper spends, in whole packs when the food comes in packs (#231).
/// </summary>
public sealed record ItemCost(
    string Name,
    Guid? FoodId,
    decimal? Grams,
    decimal? Cost,
    PriceConfidence? Confidence,
    string? Reason,
    decimal? CostToBuy = null,
    int? Packs = null,
    decimal? PackGrams = null,
    decimal? PackPrice = null,
    string? CostBasis = null);

/// <summary>What a plan or a list costs, with how much of it is actually priced.</summary>
public sealed record CostSummary(
    string Currency,
    decimal Total,
    int PricedItems,
    int TotalItems,
    PriceConfidence? LowestConfidence,
    IReadOnlyList<ItemCost> Items)
{
    /// <summary>Share of lines that carry a price, 0 to 1.</summary>
    public decimal Coverage => TotalItems == 0 ? 0m : Math.Round((decimal)PricedItems / TotalItems, 2);

    public IEnumerable<ItemCost> Unpriced => Items.Where(i => i.Cost is null);

    /// <summary>What the priced lines cost to buy, whole packs where a pack size is known; <see cref="Total"/> is what is used.</summary>
    public decimal TotalToBuy => Math.Round(Items.Sum(i => i.CostToBuy ?? 0m), 2);

    /// <summary>Priced lines costed at the exact amount, because no pack size is known for them.</summary>
    public int AmountBasedItems => Items.Count(i => i.CostBasis == Pricing.CostBasis.Amount);
}

/// <summary>
/// Multiplies aggregated grams by the price per gram, and rounds a line up to whole packs to buy when its price is
/// for a pack (<see cref="PackCost"/>). Pure, and never guesses:
/// a line without a weight or without a quote is listed as unpriced, and the
/// total says how many lines it covers.
/// </summary>
public static class PlanCostCalculator
{
    /// <summary>Why a food has no price, on a list, a plan and its own page.</summary>
    public const string NoPrice = "No price for this region yet.";

    public static CostSummary Cost(
        IEnumerable<ShoppingDraftItem> items,
        IReadOnlyDictionary<Guid, FoodPriceQuote> quotes,
        string currency)
    {
        var costs = new List<ItemCost>();
        decimal total = 0;
        var priced = 0;
        PriceConfidence? lowest = null;

        foreach (var item in items)
        {
            if (item.FoodId is not { } foodId)
            {
                costs.Add(new ItemCost(item.Name, null, item.Grams, null, null, "No catalogue food is linked."));
                continue;
            }
            if (item.Grams is not { } grams || grams <= 0)
            {
                costs.Add(new ItemCost(item.Name, foodId, null, null, null, "The amount is not known in grams."));
                continue;
            }
            if (!quotes.TryGetValue(foodId, out var quote))
            {
                costs.Add(new ItemCost(item.Name, foodId, grams, null, null, NoPrice));
                continue;
            }

            var line = PackCost.For(grams, quote.PricePerGram, quote.PackGrams, quote.PackPrice);
            total += line.Used;
            priced++;
            lowest = lowest is null || quote.Confidence < lowest ? quote.Confidence : lowest;
            costs.Add(new ItemCost(
                item.Name, foodId, grams, line.Used, quote.Confidence, null,
                line.ToBuy, line.Packs, quote.PackGrams is { } size ? Math.Round(size, 1) : null, quote.PackPrice, line.Basis));
        }

        return new CostSummary(currency, Math.Round(total, 2), priced, costs.Count, lowest, costs);
    }

    /// <summary>A weekly figure from a plan of any length, so budgets compare like with like.</summary>
    public static decimal PerWeek(decimal total, int durationDays) =>
        durationDays <= 0 ? total : Math.Round(total / durationDays * 7m, 2);
}
