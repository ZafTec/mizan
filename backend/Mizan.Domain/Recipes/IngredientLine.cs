using System.Globalization;
using System.Text.RegularExpressions;
using Mizan.Domain.Planning;
using Mizan.Domain.Pricing;

namespace Mizan.Domain.Recipes;

/// <summary>
/// An ingredient line as a person writes it ("Garlic sauce: 1/2 cup mayonnaise"), read into its parts (#355,
/// #357). Every surface stores lines through <see cref="Measure"/>, so an amount written in the words is
/// never lost, and "to taste" is left for what nobody measures.
/// </summary>
/// <param name="Section">The part of the recipe the line belongs to: "Garlic sauce".</param>
/// <param name="Name">The ingredient without its amount and its note, with a capital.</param>
/// <param name="Amount">The amount the words give, or null.</param>
/// <param name="Unit">The unit of <paramref name="Amount"/>; "piece" for a bare count.</param>
/// <param name="Note">"To taste", "As needed" or "Optional", when the line says so.</param>
public sealed partial record IngredientLine(string? Section, string Name, decimal? Amount, string? Unit, string? Note)
{
    public const string ToTaste = "To taste";
    public const string AsNeeded = "As needed";
    public const string Optional = "Optional";

    /// <summary>The unit of a bare count, such as "2 eggs".</summary>
    public const string Piece = PriceUnits.Piece;

    /// <summary>The largest amount the column holds.</summary>
    private const decimal MaxAmount = 99_999_999m;

    /// <summary>Each unit with the words a person writes for it.</summary>
    private static readonly Dictionary<string, string> Units = new (string Unit, string Words)[]
    {
        ("g", "g gr gram grams"),
        ("kg", "kg kilo kilos kilogram kilograms"),
        ("oz", "oz ounce ounces"),
        ("lb", "lb lbs pound pounds"),
        ("ml", "ml millilitre millilitres milliliter milliliters"),
        ("l", "l litre litres liter liters"),
        ("tsp", "tsp teaspoon teaspoons"),
        ("tbsp", "tbsp tablespoon tablespoons"),
        ("cup", "cup cups"),
        ("clove", "clove cloves"),
        ("slice", "slice slices"),
        ("can", "can cans tin tins"),
        ("pack", "pack packs packet packets"),
        ("stick", "stick sticks"),
        ("bunch", "bunch bunches"),
        ("scoop", "scoop scoops"),
        ("handful", "handful handfuls"),
        (Piece, "piece pieces"),
        ("pinch", "pinch pinches"),
        ("dash", "dash dashes"),
        ("drop", "drop drops"),
        ("sprig", "sprig sprigs"),
        ("leaf", "leaf leaves"),
    }
    .SelectMany(entry => entry.Words.Split(' ').Select(word => (word, entry.Unit)))
    .ToDictionary(pair => pair.word, pair => pair.Unit, StringComparer.OrdinalIgnoreCase);

    /// <summary>A line in one of these is a seasoning: what it adds to a serving rounds away.</summary>
    private static readonly HashSet<string> SeasoningUnits = ["tsp", "pinch", "dash", "drop", "sprig", "leaf"];

    /// <summary>Units that measure a space, so a weight in brackets beside them is the weight of the line.</summary>
    private static readonly HashSet<string> VolumeUnits = ["ml", "l", "tsp", "tbsp", "cup"];

    /// <summary>A line made only of these words has no energy to count, whatever its amount.</summary>
    private static readonly HashSet<string> NoEnergyWords = new(StringComparer.OrdinalIgnoreCase)
    {
        "salt", "pepper", "black", "white", "kosher", "sea", "table", "flaky", "fine", "coarse", "ground", "freshly",
        "cracked", "water", "ice", "cubes", "cold", "warm", "hot", "lukewarm", "boiling", "and", "or", "of",
    };

    public static IngredientLine Read(string text)
    {
        text = Spaces().Replace(text, " ").Trim();
        var section = SectionPrefix().Match(text);
        if (section.Success)
        {
            var part = ReadBody(section.Groups["body"].Value);
            // "Honey: 1 tbsp" names the ingredient before the colon, not a part of the recipe.
            var heading = section.Groups["section"].Value.TrimEnd();
            if (part.Name.Length == 0) return part with { Name = Capital(heading) };
            return part with
            {
                Section = heading,
                Name = Capital(part.Name),
                Note = part.Note ?? (OptionalWord().IsMatch(heading) ? Optional : null),
            };
        }

        var line = ReadBody(text);
        return line with { Name = Capital(line.Name.Length > 0 ? line.Name : text) };
    }

    /// <summary>
    /// The amount and unit to store for a line. An amount given apart from the words is kept as given; with
    /// none, the one in the words is used. A line measured "to taste" stays without one.
    /// </summary>
    public static (decimal? Amount, string? Unit) Measure(string text, decimal? amount, string? unit)
    {
        if (amount.HasValue) return (amount, unit);
        var line = Read(text);
        return line.Amount.HasValue && line.Note is null or Optional ? (line.Amount, line.Unit) : (null, unit);
    }

    /// <summary>What to show in place of an amount: the line's own note, or what its words suggest when it has no amount.</summary>
    public string? NoteFor(decimal? amount) =>
        Note ?? (amount.HasValue || Amount.HasValue ? null : AsNeededWords().IsMatch(Name) ? AsNeeded : ToTaste);

    /// <summary>
    /// True when a line without a food may be left out of the nutrition: it has no amount, says it is optional or to
    /// taste, is measured in teaspoons or less, or names only salt, pepper or water. Anything else that is
    /// measured has nutrition that is real and unknown.
    /// </summary>
    public static bool IsSeasoning(string text, decimal? amount, string? unit)
    {
        if (amount is null) return true;
        if (unit is not null && SeasoningUnits.Contains(Units.GetValueOrDefault(unit.Trim(), unit.Trim()))) return true;
        var line = Read(text);
        var words = Words().Matches(line.Name);
        return line.Note is not null || (words.Count > 0 && words.All(w => NoEnergyWords.Contains(w.Value)));
    }

    /// <summary>
    /// What the recipe's words add to the linked food's name: "1 tbsp" beside 13.5 g of olive oil, "White onion,
    /// chopped" beside onion. Null when they only repeat the food and its weight.
    /// </summary>
    public static string? Detail(string text, string foodName)
    {
        text = Spaces().Replace(text, " ").Trim();
        var section = SectionPrefix().Match(text);
        if (section.Success && Read(text).Section is not null) text = section.Groups["body"].Value;

        var known = Words().Matches(foodName).Select(w => Singular(w.Value)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        bool Repeats(string words) => !words.Any(char.IsDigit) && Words().Matches(EstimateMark().Replace(words, string.Empty)).All(w => known.Contains(Singular(w.Value)));

        // The weight is shown beside the line already, and a stale one would contradict it after an edit. A
        // kitchen measure is not: it stays, alone when the other words only repeat the food.
        var lead = LeadingQuantity().Match(text);
        var tail = TrailingQuantity().Match(text);
        var words = text;
        if (lead.Success)
        {
            words = LeadingOf().Replace(LeadingWeight().Replace(text[lead.Length..].TrimStart(' ', ',', '-'), string.Empty), string.Empty).Trim();
            if (!IsWeight(lead)) words = lead.Groups["unit"].Success && Repeats(words) ? lead.Value : text;
        }
        else if (tail.Success)
        {
            words = text[..tail.Index];
            if (!IsWeight(tail)) words = tail.Groups["unit"].Success && Repeats(words) ? tail.Value.TrimStart(' ', ',', ';') : text;
        }
        return Repeats(words) ? null : Capital(words.Trim());
    }

    /// <summary>
    /// The kitchen measure a line is written with, such as "3 tbsp" or "2"; null when it gives a weight, which is
    /// stored and shown in grams, or no amount.
    /// </summary>
    public static string? KitchenMeasure(string text)
    {
        text = Spaces().Replace(text, " ").Trim();
        if (SectionPrefix().Match(text) is { Success: true } section && Read(text).Section is not null) text = section.Groups["body"].Value;
        if (Multiplied().IsMatch(text)) return null;
        var lead = LeadingQuantity().Match(text);
        var match = lead.Success ? lead : TrailingQuantity().Match(text);
        if (!match.Success || Quantity(match) is null || IsWeight(match)) return null;
        // "lemon, 1 lemon" ends in a count of itself.
        if (!match.Groups["unit"].Success && !lead.Success) return match.Groups["amount"].Value;
        return MeasureLead().Replace(InTotal().Replace(EstimateMark().Replace(match.Value, string.Empty), string.Empty), string.Empty).Trim();
    }

    /// <summary>
    /// The heading each line sits under, in order. Two spellings that differ only in a remark in brackets,
    /// "Baharat (2 tbsp in all)" and "Baharat", are one part, named as it is written first.
    /// </summary>
    public static IReadOnlyList<string?> Sections(IEnumerable<string> texts)
    {
        var named = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        return texts.Select(text =>
        {
            if (Read(text).Section is not { } section) return null;
            var key = Brackets().Replace(section, string.Empty).Trim();
            if (named.TryGetValue(key, out var first)) return first;
            return named[key] = Capital(section);
        }).ToList();
    }

    /// <summary>A body with its amount taken out. The name may be empty: "1 tbsp".</summary>
    private static IngredientLine ReadBody(string body)
    {
        var note = body.Contains("to taste", StringComparison.OrdinalIgnoreCase) ? ToTaste
            : body.Contains("as needed", StringComparison.OrdinalIgnoreCase) ? AsNeeded
            : OptionalWord().IsMatch(body) ? Optional
            : null;
        var rest = note is null ? body : NoteWords().Replace(body, string.Empty).Trim(' ', ',', '-');

        if (Multiplied().Match(rest) is { Success: true } times
            && Quantity(times) is { } each && Number(times.Groups["times"].Value) is { } count && count * each.Amount <= MaxAmount)
            return new IngredientLine(null, Tidy(rest[times.Length..]), count * each.Amount, each.Unit, note);

        if (LeadingQuantity().Match(rest) is { Success: true } lead && Quantity(lead) is { } first)
        {
            var name = rest[lead.Length..];
            var weighed = BracketWeight().Match(rest);
            // "1 lb (450 g) beef" and "2 cups (240 g) flour" give the weight themselves. "2 cans (400 g) beans"
            // may mean each or both, so its weight is not guessed.
            if (!ShoppingAmounts.IsWeight(first.Unit) || first.Unit is "lb" or "oz")
                if (weighed.Success && Quantity(weighed) is { } inBrackets && ShoppingAmounts.IsWeight(inBrackets.Unit)
                    && (first.Amount <= 1 || VolumeUnits.Contains(first.Unit) || ShoppingAmounts.IsWeight(first.Unit)))
                    return new IngredientLine(null, Tidy(name.Replace(weighed.Value, " ")), inBrackets.Amount, inBrackets.Unit, note);
            return new IngredientLine(null, Tidy(name), first.Amount, first.Unit, note);
        }

        if (TrailingQuantity().Match(rest) is { Success: true } tail && Quantity(tail) is { } last)
            return new IngredientLine(null, Tidy(rest[..tail.Index]), last.Amount, last.Unit, note);

        return new IngredientLine(null, Tidy(rest), null, null, note);
    }

    private static (decimal Amount, string Unit)? Quantity(Match match)
    {
        if (Number(match.Groups["amount"].Value) is not { } amount) return null;
        var written = match.Groups["unit"].Value.TrimEnd('.');
        return (amount, written.Length == 0 ? Piece : Units.GetValueOrDefault(written, Piece));
    }

    private static bool IsWeight(Match match) => Quantity(match) is { } quantity && ShoppingAmounts.IsWeight(quantity.Unit);

    /// <summary>"1700", "1,700", "1.5", "1,5", "1/2", "1 1/2", "½", "1½"; the lower end of "2 to 3". Null when it is no amount.</summary>
    private static decimal? Number(string written)
    {
        decimal total = 0;
        foreach (Match part in NumberPart().Matches(written))
        {
            if (part.Groups["glyph"].Success)
                total += Glyph(part.Value[0]);
            else if (part.Groups["over"].Success)
            {
                var over = decimal.Parse(part.Groups["over"].Value, CultureInfo.InvariantCulture);
                var top = decimal.Parse(part.Groups["top"].Value, CultureInfo.InvariantCulture);
                // "80/20 mince" is a kind of mince, not an amount.
                if (over is 0 or > 16 || top >= over) return null;
                total += Math.Round(top / over, 2);
            }
            else
            {
                var digits = part.Value;
                digits = Thousands().IsMatch(digits) ? digits.Replace(",", string.Empty) : digits.Replace(',', '.');
                if (!decimal.TryParse(digits, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var value)) return null;
                total += value;
            }
        }
        return total is > 0 and <= MaxAmount ? total : null;
    }

    private static decimal Glyph(char glyph) => glyph switch
    {
        '½' => 0.5m,
        '¼' => 0.25m,
        '¾' => 0.75m,
        '⅓' => 0.33m,
        '⅔' => 0.67m,
        '⅛' => 0.13m,
        _ => 0m,
    };

    private static string Tidy(string text) =>
        LeadingOf().Replace(Spaces().Replace(EstimateMark().Replace(text, string.Empty), " ").Trim(' ', ',', '-', '/'), string.Empty).Trim();

    private static string Capital(string text) => text.Length == 0 ? text : char.ToUpperInvariant(text[0]) + text[1..];

    private static string Singular(string word) =>
        word.Length <= 3 || !word.EndsWith('s') ? word : word.EndsWith("oes", StringComparison.OrdinalIgnoreCase) ? word[..^2] : word[..^1];

    private const string AmountPattern = @"(?<amount>(?:\d+\s+\d+/\d+|\d+/\d+|\d[\d.,]*\s?[½¼¾⅓⅔⅛]|\d+(?:[.,]\d+)*|[½¼¾⅓⅔⅛]))(?:\s*(?:-|–|to)\s*\d[\d./]*)?";
    private const string UnitPattern = @"(?:\s*-?(?<unit>g|gr|grams?|kg|kilos?|kilograms?|oz|ounces?|lbs?|pounds?|ml|millilit(?:re|er)s?|l|lit(?:re|er)s?|tsp|teaspoons?|tbsp|tablespoons?|cups?|cloves?|slices?|cans?|tins?|packs?|packets?|sticks?|bunch(?:es)?|scoops?|handfuls?|pieces?|pinch(?:es)?|dash(?:es)?|drops?|sprigs?|lea(?:f|ves))\b\.?)";

    [GeneratedRegex(@"^(?<section>\p{L}[^:]{1,58}):\s+(?<body>\S.*)$")]
    private static partial Regex SectionPrefix();

    [GeneratedRegex(@"^(?:about|approx\.?|around|~|a generous|generous)?\s*" + AmountPattern + "(?:" + UnitPattern + @"|(?=\s+[\p{L}(]))", RegexOptions.IgnoreCase)]
    private static partial Regex LeadingQuantity();

    [GeneratedRegex(@"^(?<times>\d+)\s*[x×]\s*" + AmountPattern + UnitPattern, RegexOptions.IgnoreCase)]
    private static partial Regex Multiplied();

    [GeneratedRegex(@"\(\s*(?:about\s+|~\s*)?" + AmountPattern + UnitPattern + @"\s*\)", RegexOptions.IgnoreCase)]
    private static partial Regex BracketWeight();

    [GeneratedRegex(@"^\(\s*(?:about\s+|~\s*)?\d[\d.,]*\s*(?:g|kg|oz|lbs?)\s*\)\s*", RegexOptions.IgnoreCase)]
    private static partial Regex LeadingWeight();

    [GeneratedRegex(@"[,;]?\s+(?:about\s+|approx\.?\s+|~\s*)?" + AmountPattern + "(?:" + UnitPattern + @"(?:\s*/\s*[\d.]+\s*\p{L}+)?(?:\s+(?:in\s+)?total)?|\s+\p{L}+)\s*(?:\(est\.?\))?$", RegexOptions.IgnoreCase)]
    private static partial Regex TrailingQuantity();

    [GeneratedRegex(@"(?<glyph>[½¼¾⅓⅔⅛])|(?<top>\d+)/(?<over>\d+)|\d+(?:[.,]\d+)*")]
    private static partial Regex NumberPart();

    [GeneratedRegex(@"^\d{1,3}(?:,\d{3})+(?:\.\d+)?$")]
    private static partial Regex Thousands();

    [GeneratedRegex(@"\s*\(\s*(?:to taste|as needed|optional(?:ly)?)\s*\)|(?<=\()\s*(?:to taste|as needed|optional(?:ly)?)\s*,\s*|[,\s]*\b(?:to taste|as needed|optional(?:ly)?)\b", RegexOptions.IgnoreCase)]
    private static partial Regex NoteWords();

    [GeneratedRegex(@"\b(?:spray|water|garnish|to (?:serve|finish|cook|thin|sprinkle|dust|grease))\b", RegexOptions.IgnoreCase)]
    private static partial Regex AsNeededWords();

    [GeneratedRegex(@"\boptional\b", RegexOptions.IgnoreCase)]
    private static partial Regex OptionalWord();

    [GeneratedRegex(@"\(est\.?\)|\best\.", RegexOptions.IgnoreCase)]
    private static partial Regex EstimateMark();

    [GeneratedRegex(@"\s+(?:in\s+)?total\s*$", RegexOptions.IgnoreCase)]
    private static partial Regex InTotal();

    [GeneratedRegex(@"^[\s,;]*(?:(?:about|approx\.?|around|a generous|generous)\s+|~\s*)?", RegexOptions.IgnoreCase)]
    private static partial Regex MeasureLead();

    [GeneratedRegex(@"^of\s+", RegexOptions.IgnoreCase)]
    private static partial Regex LeadingOf();

    [GeneratedRegex(@"\([^)]*\)")]
    private static partial Regex Brackets();

    [GeneratedRegex(@"\p{L}+")]
    private static partial Regex Words();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();
}
