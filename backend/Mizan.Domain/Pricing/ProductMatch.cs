using Mizan.Domain.Planning;

namespace Mizan.Domain.Pricing;

/// <summary>How much one listing holds, and whether its price is for the whole pack (#231).</summary>
public sealed record ListingSize(decimal Quantity, string Unit, bool Pack);

/// <summary>A product name a known source writes its own way: the catalogue names it may be, and what one listing holds.</summary>
public sealed record KnownProduct(string ProductName, IReadOnlyList<string> FoodNames, ListingSize Size);

/// <summary>
/// The products of the BLS survey that a catalogue food names plainly. Its item names ("Rice, white,
/// long grain, uncooked") never equal a food's, and what they mean does not change, so they are
/// written down once instead of being matched by a person on every install (#329). Only names no shop would
/// write are listed: a plain one such as "Carrot" is matched by its own name and takes no size from here.
/// </summary>
public static class KnownProducts
{
    private static readonly ListingSize Pound = new(1, PriceUnits.Pound, false);

    public static readonly IReadOnlyList<KnownProduct> All =
    [
        new("Wheat flour, white, all purpose", ["Wheat flour", "All-purpose flour"], Pound),
        new("Rice, white, long grain, uncooked", ["White rice", "Rice"], Pound),
        new("Pasta, spaghetti and macaroni", ["Pasta"], Pound),
        new("Bread, white, pan", ["White bread"], Pound),
        new("Bread, whole wheat, pan", ["Whole wheat bread"], Pound),
        new("Beef mince, 100% beef", ["Beef mince", "Ground beef"], Pound),
        new("Chicken breast, boneless", ["Chicken breast"], Pound),
        new("Eggs, grade A, large, dozen", ["Eggs"], new(600, PriceUnits.Gram, true)),
        new("Whole milk, gallon", ["Whole milk"], new(1, PriceUnits.Gallon, true)),
        new("Butter, stick", ["Butter"], new(1, PriceUnits.Pound, true)),
        new("Orange, navel", ["Orange"], Pound),
        new("Potato, white", ["Potato"], Pound),
        new("Lettuce, iceberg", ["Iceberg lettuce", "Lettuce"], Pound),
        new("Tomato, field grown", ["Tomato"], Pound),
        new("Onion, dry yellow", ["Yellow onion", "Onion"], Pound),
        new("Peanut butter, creamy", ["Peanut butter"], Pound),
        new("Sugar, white", ["White sugar", "Sugar"], Pound),
    ];

    private static readonly Dictionary<string, KnownProduct> ByName =
        All.ToDictionary(p => FoodNameMatch.Normalize(p.ProductName), StringComparer.Ordinal);

    public static KnownProduct? Find(string? productName) => ByName.GetValueOrDefault(FoodNameMatch.Normalize(productName));
}

/// <summary>
/// Decides when a product is so plainly one catalogue food that no person needs to look (#329): its
/// name without the package size is the food's name, no other food could be meant, the size is
/// known, and the price is near what the food costs already. Anything less waits for review with
/// the foods it could be. Pure.
/// </summary>
public static class ProductMatch
{
    /// <summary>A price this many times above or below the one in force is not accepted without a person.</summary>
    public const decimal PriceSpread = 4m;

    /// <summary>Words that say what state a food is in. Two foods that differ only by them are easy to confuse and differ in nutrition.</summary>
    private static readonly HashSet<string> StateWords = new(StringComparer.Ordinal)
    {
        "raw", "fresh", "dry", "dried", "uncooked", "plain", "organic", "whole", "white", "red", "yellow",
        "baked", "boiled", "braised", "broiled", "cooked", "fried", "grilled", "poached", "roast", "roasted",
        "sauteed", "seared", "steamed", "stewed", "toasted",
    };

    /// <summary>The one food the product names, or null when none or more than one could be meant.</summary>
    public static T? Clear<T>(string productName, IReadOnlyCollection<T> foods, Func<T, string> name) where T : class
    {
        if (KnownProducts.Find(productName) is { } known)
        {
            foreach (var wanted in known.FoodNames)
            {
                var hits = foods.Where(f => FoodNameMatch.SameName(wanted, name(f))).ToList();
                if (hits.Count > 0) return hits.Count == 1 && Twins(name(hits[0]), foods, name).Count == 1 ? hits[0] : null;
            }
            return null;
        }

        var written = WithoutSize(productName);
        var same = foods.Where(f => FoodNameMatch.SameName(written, name(f))).ToList();
        return same.Count == 1 && Twins(name(same[0]), foods, name).Count == 1 ? same[0] : null;
    }

    /// <summary>The foods whose names differ from <paramref name="foodName"/> only by state words, itself included: "Chicken breast" and "Chicken breast (raw)".</summary>
    public static IReadOnlyList<T> Twins<T>(string foodName, IEnumerable<T> foods, Func<T, string> name)
    {
        var key = BaseName(foodName);
        return foods.Where(f => BaseName(name(f)) == key).ToList();
    }

    /// <summary>A food's name without the words that only say what state it is in, for finding near twins.</summary>
    public static string BaseName(string foodName)
    {
        var words = FoodNameMatch.CanonicalWords(foodName);
        var kept = words.Where(w => !StateWords.Contains(w)).ToArray();
        return string.Join(' ', kept.Length == 0 ? words : kept);
    }

    /// <summary>Words that say a food is as it is bought, which a plain name says already.</summary>
    private static readonly HashSet<string> RawWords = new(StringComparer.Ordinal) { "raw", "fresh", "dry", "dried", "uncooked" };

    /// <summary>A food's name without the words that say it is uncooked: "Tilapia (raw)" is "Tilapia".</summary>
    public static string RawName(string foodName)
    {
        var words = FoodNameMatch.CanonicalWords(foodName);
        var kept = words.Where(w => !RawWords.Contains(w)).ToArray();
        return string.Join(' ', kept.Length == 0 ? words : kept);
    }

    /// <summary>False when one of the two is cooked and the other is not: a kilogram of cooked rice is not priced like dry rice.</summary>
    public static bool SameState(string a, string b) => IsCooked(a) == IsCooked(b);

    /// <summary>Whether the name says the food is cooked: "Rice, white (cooked)" is, "Rice (uncooked)" is not.</summary>
    public static bool IsCooked(string name) => FoodNameMatch.WithoutPreparation(name) is not null;

    /// <summary>The product name without its package size, and without the Ethiopic copy of a name also written in Latin script.</summary>
    public static string WithoutSize(string productName) => Latin(PackageSize.Parse(productName)?.Name ?? productName);

    /// <summary>Words that say a product is not eaten, however it is scented.</summary>
    private static readonly HashSet<string> NotFoodWords = new(StringComparer.Ordinal)
    {
        "wash", "handwash", "dishwash", "shampoo", "conditioner", "soap", "lotion", "vaseline", "creme", "detergent",
        "cleaner", "toothpaste", "sanitary", "pad", "tissue", "towel", "sop",
    };

    /// <summary>Words that name what a product is made into. "Rice spices" and "honey candy" are not rice and honey.</summary>
    private static readonly HashSet<string> KindWords = new[]
    {
        "spice", "candy", "biscuit", "cookie", "wafer", "chocolate", "chip", "puff", "tea", "juice", "yogurt", "sauce", "paste",
        "oil", "butter", "powder", "vinaigrette",
    }.Select(FoodNameMatch.Canonical).ToHashSet(StringComparer.Ordinal);

    /// <summary>
    /// The food a shop's product may be, for a person to confirm: null for a toiletry or a cleaning product, and a food
    /// has to share every word that says what the product was made into. A product "with" something is not that thing.
    /// </summary>
    public static T? Suggest<T>(string productName, IEnumerable<T> foods, Func<T, string> name) where T : class
    {
        var written = WithoutSize(productName);
        var words = FoodNameMatch.CanonicalWords(written);
        if (words.Any(NotFoodWords.Contains) || string.Join(' ', words).Contains("cocoa butter", StringComparison.Ordinal)) return null;

        var kinds = words.Where(KindWords.Contains).ToList();
        var allowed = foods.Where(f => kinds.All(FoodNameMatch.CanonicalWords(name(f)).Contains));
        return FoodNameMatch.Pick(written, allowed, name, allowContained: !words.Contains("with") && !words.Contains("without"));
    }

    private static string Latin(string name)
    {
        var rest = string.Concat(name.Where(c => !IsEthiopic(c)));
        return rest.Any(char.IsAsciiLetter)
            ? string.Join(' ', rest.Replace("()", " ").Replace("( )", " ").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
            : name;
    }

    private static bool IsEthiopic(char c) => c is >= '\u1200' and <= '\u139F' or >= '\u2D80' and <= '\u2DDF';

    /// <summary>Whether a price per gram is close enough to the one in force. True when there is none to compare with.</summary>
    public static bool PlausiblePrice(decimal pricePerGram, decimal? currentPerGram) =>
        pricePerGram > 0
        && (currentPerGram is not { } current || current <= 0
            || (pricePerGram <= current * PriceSpread && pricePerGram >= current / PriceSpread));

    /// <summary>
    /// What one listing holds: what an administrator wrote, else what the listing stated, else what is
    /// known of the product, else what its name says. Null when nobody knows, and a person has to say.
    /// </summary>
    public static ListingSize? Size(
        string productName, decimal? writtenQuantity, string? writtenUnit, decimal? seenQuantity, string? seenUnit, bool seenPack)
    {
        if (writtenQuantity is > 0 && PriceUnits.IsValid(writtenUnit))
            return new ListingSize(writtenQuantity.Value, PriceUnits.Normalize(writtenUnit!), seenPack);
        if (seenQuantity is > 0 && PriceUnits.IsValid(seenUnit))
            return new ListingSize(seenQuantity.Value, PriceUnits.Normalize(seenUnit!), seenPack);
        if (KnownProducts.Find(productName) is { } known) return known.Size;
        return PackageSize.Parse(productName) is { } parsed ? new ListingSize(parsed.Quantity, parsed.Unit, seenPack) : null;
    }
}

/// <summary>A price source Mizan has a scraper for, with the settings that make it work, so nobody types them from a document.</summary>
public sealed record KnownPriceSource(string Name, string RegionCode, string Url, string ScraperKey, string Schedule);

public static class KnownPriceSources
{
    public static readonly IReadOnlyList<KnownPriceSource> All =
    [
        new("Arada Mart", PriceRegionDefaults.Code, "https://aradamart.net", "aradamart", "0 3 * * *"),
        new("BLS average prices, Midwest cities", PriceRegionDefaults.Springfield,
            "https://api.bls.gov/publicAPI/v1/timeseries/data/?area=0200", "bls", "0 15 20 * *"),
    ];
}
