using System.Text.RegularExpressions;

namespace Mizan.Domain.Recipes;

/// <summary>An ingredient a step uses, with the amount its line gives.</summary>
public sealed record StepIngredient(string Name, string Amount);

/// <summary>
/// Matches each step to the measured ingredients it names, so "add the oil" shows "Olive oil, 3 tbsp" beside it
/// (#360). An ingredient is listed once, at the first step that names it, and not at all when that step gives an
/// amount itself. A word two ingredients share ("garlic" for cloves and powder) names neither: a missing line is
/// better than a wrong one.
/// </summary>
public static partial class StepIngredients
{
    /// <summary>A line as the matcher sees it: its part, the name to show and to match, and its amount in words.</summary>
    public sealed record Line(string? Section, string Name, string Words, string? Amount);

    /// <summary>The words between an amount and what it measures: "200 g of the fresh, chopped spinach".</summary>
    private const int AmountReach = 7;

    private static readonly HashSet<string> Generic = new(StringComparer.OrdinalIgnoreCase)
    {
        "a", "an", "and", "or", "of", "the", "for", "to", "in", "with", "into", "plus", "from", "about", "each", "all", "your", "any",
        "fresh", "freshly", "dried", "dry", "raw", "cooked", "canned", "frozen", "ground", "grated", "shredded", "chopped", "diced", "sliced",
        "minced", "cubed", "peeled", "crushed", "melted", "softened", "warm", "hot", "cold", "boiling", "room", "temperature", "ripe", "lean",
        "large", "small", "medium", "big", "whole", "half", "extra", "virgin", "light", "low", "zero", "full", "reduced", "fat", "free", "nonfat",
        "skim", "calorie", "sodium", "sugar-free", "unsalted", "salted", "boneless", "skinless", "thick", "thin", "thinly", "finely", "roughly",
        "black", "white", "red", "green", "yellow", "brown", "golden", "dark", "sweet", "smoked", "plain", "pure", "powder", "sauce", "paste",
        "seasoning", "mix", "total", "drained", "rinsed", "optional", "taste", "serving", "garnish", "topping", "style", "real", "instant",
        "cup", "cups", "tbsp", "tsp", "clove", "cloves", "slice", "slices", "piece", "pieces", "can", "cans", "stick", "sticks", "pack", "bag",
        "side", "sides", "top", "pan", "water", "heat", "oven", "minutes", "sheet", "spray", "per", "est", "more", "extra-virgin", "stated", "amount",
        "bake", "baking", "blend", "blended", "boil", "boiled", "broil", "chill", "chilled", "chop", "cook", "cooking", "cover", "cut", "divided", "dressing", "equal", "fill", "filling", "fry", "frying",
        "grate", "grill", "grilled", "heated", "just", "leaf", "leave", "leaves", "leftover", "little", "long", "make", "mixed", "not", "paper", "pat", "peel", "press", "preferred", "roast", "roasted",
        "season", "separate", "slightly", "squeeze", "squeezed", "steam", "store", "stir", "strip", "strips", "thickness", "toast", "toasted", "trimmed", "use", "used", "weighed", "wash", "washed", "wedge", "wedges", "zest",
        "one", "two", "three", "four", "until", "through", "after", "before", "then", "them", "spread", "coat", "drain", "couple", "few",
    };

    public static IReadOnlyList<IReadOnlyList<StepIngredient>> Match(IReadOnlyList<RecipeStep> steps, IReadOnlyList<Line> lines)
    {
        var words = lines.Select(line => WordsOf(Written(line.Words)).Concat(WordsOf(line.Name)).ToHashSet(StringComparer.OrdinalIgnoreCase)).ToList();
        var placed = new bool[lines.Count];
        return steps.Select(step => (IReadOnlyList<StepIngredient>)InStep(step)).ToList();

        List<StepIngredient> InStep(RecipeStep step)
        {
            // Within a part, its own lines and the main list are what "the garlic" can mean.
            var inPart = Enumerable.Range(0, lines.Count)
                .Where(i => step.Section is null || lines[i].Section is null || Same(lines[i].Section, step.Section)).ToList();
            var tokens = Token().Matches(step.Text);
            var found = new List<StepIngredient>();
            foreach (var i in inPart)
            {
                if (placed[i]) continue;
                var own = words[i].Where(word => !inPart.Any(other => other != i && words[other].Contains(word)
                    // The same ingredient in this part and in the main list: the part's own line is meant.
                    && !(step.Section is not null && lines[i].Section is not null && lines[other].Section is null))).ToHashSet(StringComparer.OrdinalIgnoreCase);
                var at = tokens.Select((token, index) => (token, index)).Where(t => own.Contains(Singular(t.token.Value))).Select(t => t.index).ToList();
                // "Baking powder" is made of words that mean nothing alone; together they name it.
                if (words[i].Count == 0 && lines[i].Name.Contains(' ') && step.Text.IndexOf(lines[i].Name, StringComparison.OrdinalIgnoreCase) is var whole && whole >= 0)
                    at = tokens.Select((token, index) => (token, index)).Where(t => t.token.Index == whole).Select(t => t.index).ToList();
                if (at.Count == 0) continue;
                placed[i] = true;
                if (lines[i].Amount is { } amount && !at.Any(index => HasAmount(step.Text, tokens, index)))
                    found.Add(new StepIngredient(lines[i].Name, amount));
            }
            return found;
        }
    }

    /// <summary>The food's name without its remark: "Oats (dry)" is "Oats".</summary>
    public static string ShortName(string name) => Brackets().Replace(name, string.Empty).Trim() is { Length: > 0 } plain ? plain : name;

    /// <summary>A number a few words before the ingredient in the same clause, or in brackets right after it.</summary>
    private static bool HasAmount(string text, MatchCollection tokens, int index)
    {
        var start = tokens[Math.Max(0, index - AmountReach)].Index;
        var before = text[start..tokens[index].Index];
        var clause = before[(before.LastIndexOfAny([',', ';', '.', ':']) is var cut && cut >= 0 && !DecimalAt(before, cut) ? cut + 1 : 0)..];
        var sentence = text[(text.LastIndexOfAny(['.', ';'], Math.Max(0, tokens[index].Index - 1)) is var stop && !DecimalAt(text, stop) ? stop + 1 : 0)..tokens[index].Index];
        return Amount().IsMatch(clause) || EachOf().IsMatch(sentence) || AmountAfter().IsMatch(text[(tokens[index].Index + tokens[index].Length)..]);
    }

    private static bool DecimalAt(string text, int at) => at > 0 && at + 1 < text.Length && char.IsDigit(text[at - 1]) && char.IsDigit(text[at + 1]);

    private static IEnumerable<string> WordsOf(string text) =>
        Token().Matches(Brackets().Replace(text, " ")).Select(token => token.Value).Select(Singular)
            .Where(word => word.Length > 2 && !char.IsDigit(word[0]) && !Generic.Contains(word));

    /// <summary>The line's words up to its first remark: "Sauce: 2 tomatoes, cut in wedges" is "2 tomatoes".</summary>
    private static string Written(string text)
    {
        var body = text[(text.IndexOf(": ", StringComparison.Ordinal) + 1)..];
        var comma = body.IndexOf(", ", StringComparison.Ordinal);
        return comma > 0 ? body[..comma] : body;
    }

    private static bool Same(string? a, string? b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

    private static string Singular(string word) =>
        word.Length <= 3 || !word.EndsWith('s') || word.EndsWith("ss", StringComparison.OrdinalIgnoreCase) ? word
        : word.EndsWith("oes", StringComparison.OrdinalIgnoreCase) ? word[..^2]
        : word.EndsWith("ies", StringComparison.OrdinalIgnoreCase) && word.Length > 4 ? word[..^3] + "y"
        : word[..^1];

    [GeneratedRegex(@"[\p{L}\d][\p{L}\d'’-]*")]
    private static partial Regex Token();

    [GeneratedRegex(@"\d|[½¼¾⅓⅔⅛]|\b(?:half|quarter|one|two|three|four|pinch|dash|splash|drizzle|handful|rest|remaining|reserved|some|few|couple|bit|little|squeeze|spoonful|bunch|sprinkle|more|no|without)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Amount();

    /// <summary>"1 tsp each of paprika, cumin and" before the ingredient.</summary>
    [GeneratedRegex(@"[\d½¼¾⅓⅔⅛][^.;]*\beach\b")]
    private static partial Regex EachOf();

    [GeneratedRegex(@"^(?:[^,.;()]{0,20}\(\s*(?:about\s+)?[\d½¼¾⅓⅔⅛]|[^,.;()]{0,14}\bof\s+[\d½¼¾⅓⅔⅛]|,\s+about\s+[\d½¼¾⅓⅔⅛])")]
    private static partial Regex AmountAfter();

    [GeneratedRegex(@"\([^)]*\)")]
    private static partial Regex Brackets();
}
