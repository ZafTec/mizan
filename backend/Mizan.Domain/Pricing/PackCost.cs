namespace Mizan.Domain.Pricing;

/// <summary>How a line's cost was worked out: whole packs, or the exact amount (#231).</summary>
public static class CostBasis
{
    /// <summary>The food is sold in packs of a known size: the line buys whole packs.</summary>
    public const string Pack = "pack";

    /// <summary>No pack size is known: the line costs the exact grams, as if any amount could be bought.</summary>
    public const string Amount = "amount";
}

/// <summary>
/// One line's cost. <see cref="Used"/> is what the amount the plan uses costs; <see cref="ToBuy"/> is what the shopper
/// spends, which is more when the food comes in whole packs. <see cref="Packs"/> is null when no pack size is known.
/// </summary>
public sealed record LineCost(decimal Used, decimal ToBuy, int? Packs, string Basis);

/// <summary>
/// The pack arithmetic of #231. Pure: a pack size and its price come from the price row in force
/// (<see cref="FoodPriceQuote.PackGrams"/>), and with none the line costs the exact grams and says so.
/// </summary>
public static class PackCost
{
    /// <summary>
    /// The cost of <paramref name="grams"/> at <paramref name="pricePerGram"/>. With a pack size the line buys
    /// <c>ceil(grams / packGrams)</c> packs at <paramref name="packPrice"/> each (the pack's grams at the price per gram
    /// when the pack has no price of its own). Amounts are rounded to two places.
    /// </summary>
    public static LineCost For(decimal grams, decimal pricePerGram, decimal? packGrams = null, decimal? packPrice = null)
    {
        var used = Math.Round(grams * pricePerGram, 2);
        if (packGrams is not { } size || size <= 0 || grams <= 0)
        {
            return new LineCost(used, used, null, CostBasis.Amount);
        }

        // A sum of fractions can land a hair over a whole number of packs; three places is far below any real pack.
        // A pinch from a big bag still buys the bag (#336).
        var packs = Math.Max(1, (int)Math.Ceiling(Math.Round(grams / size, 3)));
        var each = packPrice is { } quoted && quoted >= 0 ? quoted : size * pricePerGram;
        return new LineCost(used, Math.Round(packs * each, 2), packs, CostBasis.Pack);
    }
}
