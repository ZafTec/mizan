namespace Mizan.Domain.Planning;

/// <summary>
/// Picks the catalogue food a written name means. An exact name wins, ignoring case, spacing
/// and punctuation. Otherwise the closest name that contains the written one as whole words
/// ("chicken breast" finds "Chicken breast, raw"), then the closest name the written one contains
/// ("grilled chicken breast" finds "Chicken breast"). Nothing that shares less than whole words
/// with it is picked: a line that finds no food stays text for the person to review, which is
/// better than the wrong food. Words are compared in their <see cref="Canonical"/> form, so a
/// plural or a common other spelling ("eggs", "misir wat") names the same food ("Egg", "Misir wot").
/// </summary>
public static class FoodNameMatch
{
    /// <summary>A candidate shorter than this is never matched inside a longer written name.</summary>
    public const int MinimumContainedLength = 3;

    /// <summary>Lower case with single spaces: the key a written name is looked up by.</summary>
    public static string Normalize(string? value) =>
        string.Join(' ', (value ?? string.Empty).ToLowerInvariant()
            .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    /// <param name="allowContained">
    /// False drops the last tier: a candidate the written name merely contains ("grilled chicken
    /// breast" finding "Chicken") is not picked. Nutrition copied from a food needs the closer match.
    /// </param>
    public static T? Pick<T>(string written, IEnumerable<T> candidates, Func<T, string> name, bool allowContained = true) where T : class
    {
        var wanted = CanonicalWords(written);
        if (wanted.Length == 0) return null;
        var wantedLength = Length(wanted);

        T? best = null;
        var bestScore = int.MaxValue;
        var bestName = string.Empty;
        foreach (var candidate in candidates)
        {
            var have = CanonicalWords(name(candidate));
            if (have.Length == 0) continue;
            var haveLength = Length(have);

            int score;
            if (have.SequenceEqual(wanted)) score = 0;
            else if (Contains(have, wanted)) score = 10_000 + (haveLength - wantedLength);
            else if (allowContained && haveLength >= MinimumContainedLength && Contains(wanted, have)) score = 20_000 + (wantedLength - haveLength);
            else continue;

            // The tie-break name is only needed by a candidate that can still win.
            if (score > bestScore) continue;
            var joined = string.Join(' ', have);
            if (score < bestScore || string.CompareOrdinal(joined, bestName) < 0)
            {
                best = candidate;
                bestScore = score;
                bestName = joined;
            }
        }

        return best;
    }

    /// <summary>
    /// True when the two names are the same once case, plurals and the common other spellings are
    /// ignored. A recipe is taken for an estimated food only on this, never on a title that merely
    /// contains the written words: "baked tilapia" is not "Lemon baked tilapia" (#173).
    /// </summary>
    public static bool SameName(string? written, string? candidate)
    {
        var wanted = CanonicalWords(written);
        return wanted.Length > 0 && wanted.SequenceEqual(CanonicalWords(candidate));
    }

    /// <summary>Words that say how a food was cooked, not which food it is.</summary>
    private static readonly HashSet<string> PreparationWords = new(StringComparer.Ordinal)
    {
        "baked", "boiled", "braised", "broiled", "cooked", "fried", "grilled", "pan", "poached",
        "roast", "roasted", "sauteed", "sautéed", "seared", "steamed", "stewed", "toasted",
    };

    /// <summary>
    /// The written name without the words that only say how it was cooked ("baked tilapia" is
    /// "tilapia"), or null when there are none to drop or nothing would be left.
    /// </summary>
    public static string? WithoutPreparation(string? written)
    {
        var words = Words(written);
        var kept = words.Where(w => !PreparationWords.Contains(w)).ToArray();
        return kept.Length == words.Length || kept.Length == 0 ? null : string.Join(' ', kept);
    }

    /// <summary>The words of a name: runs of letters and digits, lower case.</summary>
    public static string[] Words(string? value)
    {
        var text = (value ?? string.Empty).ToLowerInvariant();
        var words = new List<string>();
        var start = -1;
        for (var i = 0; i < text.Length; i++)
        {
            if (char.IsLetterOrDigit(text[i]))
            {
                if (start < 0) start = i;
                continue;
            }
            if (start >= 0) words.Add(text[start..i]);
            start = -1;
        }
        if (start >= 0) words.Add(text[start..]);
        return words.ToArray();
    }

    /// <summary>Other spellings of one word, each mapped to the one the catalogue uses.</summary>
    private static readonly Dictionary<string, string> Synonyms = new(StringComparer.Ordinal)
    {
        ["wat"] = "wot",
        ["wet"] = "wot",
        ["yoghurt"] = "yogurt",
        ["yogourt"] = "yogurt",
        ["garbanzo"] = "chickpea",
        ["aubergine"] = "eggplant",
        ["courgette"] = "zucchini",
        ["chilli"] = "chili",
        ["chile"] = "chili",
    };

    /// <summary>
    /// A word as names are compared: singular ("eggs" is "egg", "berries" "berry", "tomatoes"
    /// "tomato"), then the common spelling (<c>wat</c> and <c>wet</c> are <c>wot</c>). Both sides go
    /// through the same rule, so an irregular result still compares equal to itself.
    /// </summary>
    public static string Canonical(string word)
    {
        var w = word.ToLowerInvariant();
        if (w.Length > 3)
        {
            // Ordinal: the suffixes are plain letters, and Pick runs this for every word of every candidate.
            if (w.EndsWith("ies", StringComparison.Ordinal) && w.Length > 4) w = string.Concat(w.AsSpan(0, w.Length - 3), "y");
            else if (w.EndsWith("oes", StringComparison.Ordinal) || w.EndsWith("ches", StringComparison.Ordinal)
                || w.EndsWith("shes", StringComparison.Ordinal) || w.EndsWith("xes", StringComparison.Ordinal)
                || w.EndsWith("sses", StringComparison.Ordinal)) w = w[..^2];
            else if (w.EndsWith('s') && !w.EndsWith("ss", StringComparison.Ordinal)
                && !w.EndsWith("us", StringComparison.Ordinal) && !w.EndsWith("is", StringComparison.Ordinal)) w = w[..^1];

            // The singular of a plural the rules above shorten past it: "cookies" is "cooky" and "quiches" is "quich",
            // so "cookie" and "quiche" take the same form (#337).
            if (w.EndsWith("ie", StringComparison.Ordinal) && w.Length > 3) w = string.Concat(w.AsSpan(0, w.Length - 2), "y");
            else if (w.EndsWith("che", StringComparison.Ordinal)) w = w[..^1];
        }
        return Synonyms.GetValueOrDefault(w, w);
    }

    /// <summary>The words of a name in their canonical form.</summary>
    public static string[] CanonicalWords(string? value)
    {
        var words = Words(value);
        for (var i = 0; i < words.Length; i++) words[i] = Canonical(words[i]);
        return words;
    }

    /// <summary>
    /// What to look a written name up by in the database before <see cref="Pick"/> decides: its
    /// longest word's canonical form and the other spellings of it, each of which a matching
    /// name contains. Empty when no word is long enough to search by.
    /// </summary>
    public static IReadOnlyList<string> SearchKeys(string? written)
    {
        var longest = Words(written).OrderByDescending(w => w.Length).FirstOrDefault();
        if (longest is null || longest.Length < MinimumContainedLength) return [];
        var canonical = Canonical(longest);
        // "berry" is the stem of "berries" too once its y is dropped; a written plural searches by its singular.
        var stem = canonical.Length > 4 && canonical.EndsWith('y') ? canonical[..^1] : canonical;
        return Synonyms.Where(s => s.Value == canonical).Select(s => s.Key).Append(canonical).Prepend(stem).Distinct().ToList();
    }

    private static int Length(string[] words) => words.Sum(w => w.Length) + Math.Max(0, words.Length - 1);

    /// <summary>Whether <paramref name="outer"/> holds <paramref name="inner"/> as consecutive whole words.</summary>
    private static bool Contains(string[] outer, string[] inner)
    {
        if (inner.Length > outer.Length) return false;
        for (var start = 0; start + inner.Length <= outer.Length; start++)
        {
            var all = true;
            for (var i = 0; i < inner.Length && all; i++) all = outer[start + i] == inner[i];
            if (all) return true;
        }
        return false;
    }
}
