using System.Globalization;
using Mizan.Domain.Pricing;

namespace Mizan.Domain.Planning;

/// <summary>The amount of a shopping item as it is stored: grams when it can be weighed, else the amount and unit as typed.</summary>
public readonly record struct ShoppingAmount(decimal? Grams, decimal? Amount, string? Unit);

/// <summary>
/// One rule for amounts on a shopping list, used by every surface. A typed weight
/// (g, kg, lb, oz) is stored as grams, so it can be priced; any other unit (pieces,
/// cups, a bunch) is kept as typed. The text a person reads is made here too:
/// grams up to a kilogram, then kilograms, or ounces and pounds in a US region.
/// </summary>
public static class ShoppingAmounts
{
    /// <summary>
    /// The stored amount for what a person typed. Grams given directly win. An amount with a
    /// weight unit becomes grams. Any other unit keeps the amount and clears the grams, so an
    /// edit from "500 g" to "2 pieces" does not keep the old weight.
    /// </summary>
    public static ShoppingAmount FromTyped(decimal? amount, string? unit, decimal? grams)
    {
        if (grams is > 0) return new ShoppingAmount(Math.Round(grams.Value, 1), null, null);

        var written = string.IsNullOrWhiteSpace(unit) ? null : unit.Trim();
        if (amount is not > 0) return new ShoppingAmount(null, null, written);

        if (written is not null && IsWeight(written))
        {
            var weighed = PriceUnits.Grams(amount.Value, written, null);
            if (weighed is > 0) return new ShoppingAmount(Math.Round(weighed.Value, 1), null, null);
        }

        return new ShoppingAmount(null, amount, written);
    }

    /// <summary>Units that are a weight and convert to grams without knowing the food.</summary>
    public static bool IsWeight(string unit) =>
        PriceUnits.Normalize(unit) is PriceUnits.Gram or PriceUnits.Kilogram or PriceUnits.Pound or PriceUnits.Ounce;

    /// <summary>
    /// "850 g", "1.4 kg", "12 oz", "3.1 lb", "2 cups", or "1.2 kg + 2 cups" when part of a line
    /// could not be weighed. Null when the item has no amount at all.
    /// </summary>
    public static string? Text(decimal? grams, decimal? amount, string? unit, bool usUnits)
    {
        var parts = new List<string>(2);
        if (grams is > 0) parts.Add(usUnits ? Imperial(grams.Value) : Metric(grams.Value));
        if (amount is > 0)
        {
            var figure = Number(amount.Value, amount.Value >= 10 ? 0 : 2);
            parts.Add(string.IsNullOrWhiteSpace(unit) ? figure : $"{figure} {unit.Trim()}");
        }
        else if (parts.Count == 0 && !string.IsNullOrWhiteSpace(unit))
        {
            parts.Add(unit.Trim());
        }

        return parts.Count == 0 ? null : string.Join(" + ", parts);
    }

    /// <summary>Whether a region weighs in pounds and ounces: the United States.</summary>
    public static bool UsesUsUnits(string? regionCode) =>
        regionCode is not null && regionCode.StartsWith("US-", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Why an item needs a check before shopping, in words, or null when it does not. The reasons
    /// follow the aggregator: a typed line, a line with no weight, or a line partly weighed.
    /// </summary>
    public static string? ReviewReason(bool needsReview, Guid? foodId, decimal? grams, decimal? amount)
    {
        if (!needsReview) return null;
        if (foodId is null && grams is null && amount is null) return "No amount. Add one or remove the item.";
        if (foodId is null) return "Not a catalogue food, so it has no price or weight.";
        if (grams is null) return "The amount could not be turned into grams.";
        if (amount is not null) return "Part of the amount could not be turned into grams.";
        return "Check the amount.";
    }

    private static string Metric(decimal grams) =>
        grams >= 1000m ? $"{Number(grams / 1000m, 2)} kg" : $"{Number(grams, 0)} g";

    private static string Imperial(decimal grams)
    {
        var ounces = grams / PriceUnits.GramsPerOunce;
        return ounces >= 16m
            ? $"{Number(grams / PriceUnits.GramsPerPound, 2)} lb"
            : $"{Number(ounces, ounces >= 10m ? 0 : 1)} oz";
    }

    /// <summary>At most <paramref name="decimals"/> places, without trailing zeros: 1.5, 2, 0.25.</summary>
    private static string Number(decimal value, int decimals) =>
        Math.Round(value, decimals, MidpointRounding.AwayFromZero)
            .ToString(decimals == 0 ? "#,0" : "#,0." + new string('#', decimals), CultureInfo.InvariantCulture);
}
