using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace Mizan.Domain;

/// <summary>
/// A record a page or a link names by a readable slug instead of its id (#279). The slug is set once, when the
/// record is first saved, from <see cref="SlugSource"/>, and stays when the name changes so a shared link keeps
/// working.
/// </summary>
public interface ISlugged
{
    Guid Id { get; }

    string Slug { get; set; }

    /// <summary>The words the slug is made from: the record's name.</summary>
    string? SlugSource { get; }

    /// <summary>A word for the kind of record, used when the name has no letter or digit a slug can keep.</summary>
    string SlugKind { get; }
}

/// <summary>
/// How a name becomes a slug: lower case, accents folded, any run of other characters one <c>-</c>, at most
/// <see cref="MaxLength"/> characters. A slug that is taken, empty, reads as an id, or is a word a route already
/// uses gets a short random suffix.
/// </summary>
public static class Slugs
{
    public const int MaxLength = 60;
    public const int SuffixLength = 6;

    /// <summary>Literal route segments beside a slug segment (<c>/recipes/add</c>, <c>/meal-plan/new</c>, ...).</summary>
    private static readonly HashSet<string> Reserved = new(StringComparer.Ordinal)
    {
        "add", "new", "edit", "create", "favorites", "shopping-list", "plan", "public", "mine", "search", "settings",
    };

    private const string SuffixAlphabet = "abcdefghijkmnpqrstuvwxyz23456789";

    /// <summary>The slug the words would get if nothing else had it; empty when no letter or digit survives.</summary>
    public static string Base(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return string.Empty;

        var folded = text.Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(Math.Min(folded.Length, MaxLength + 1));
        var dash = false;
        foreach (var raw in folded)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(raw) == UnicodeCategory.NonSpacingMark) continue;
            var c = char.ToLowerInvariant(raw);
            if (c is >= 'a' and <= 'z' or >= '0' and <= '9')
            {
                if (dash && builder.Length > 0) builder.Append('-');
                dash = false;
                builder.Append(c);
                if (builder.Length >= MaxLength) break;
            }
            else
            {
                dash = true;
            }
        }

        return builder.ToString(0, Math.Min(builder.Length, MaxLength)).Trim('-');
    }

    /// <summary>Whether the slug can stand as it is: not empty, not a route word, and not shaped like an id.</summary>
    public static bool CanStandAlone(string slug) =>
        slug.Length > 0 && !Reserved.Contains(slug) && !Guid.TryParse(slug, out _);

    /// <summary>The base with a random suffix, shortened so the whole stays within <see cref="MaxLength"/>.</summary>
    public static string WithSuffix(string @base, string suffix)
    {
        var room = MaxLength - suffix.Length - 1;
        var head = @base.Length > room ? @base[..room].TrimEnd('-') : @base;
        return head.Length == 0 ? suffix : $"{head}-{suffix}";
    }

    public static string RandomSuffix()
    {
        Span<char> chars = stackalloc char[SuffixLength];
        for (var i = 0; i < chars.Length; i++) chars[i] = SuffixAlphabet[RandomNumberGenerator.GetInt32(SuffixAlphabet.Length)];
        return new string(chars);
    }

    /// <summary>
    /// The first slug for <paramref name="source"/> that <paramref name="isTaken"/> rejects: the plain base when it
    /// can stand alone and is free, otherwise the base with a random suffix. A name with nothing to keep uses
    /// <paramref name="kind"/>.
    /// </summary>
    public static async Task<string> PickAsync(string? source, string kind, Func<string, Task<bool>> isTaken)
    {
        var @base = Base(source);
        if (@base.Length == 0) @base = Base(kind);
        if (CanStandAlone(@base) && !await isTaken(@base)) return @base;

        while (true)
        {
            var candidate = WithSuffix(@base, RandomSuffix());
            if (!await isTaken(candidate)) return candidate;
        }
    }

    /// <summary>The key a page was opened with, as it is looked up: an id stays an id, a slug is compared in lower case.</summary>
    public static string NormalizeKey(string key) => key.Trim().ToLowerInvariant();
}
