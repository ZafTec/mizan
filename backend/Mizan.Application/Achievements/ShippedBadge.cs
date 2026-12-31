using System.Text.Json;
using System.Text.RegularExpressions;

namespace Mizan.Application.Achievements;

/// <summary>
/// The pictures of a badge that ships with the app (design/achievement-badges/README.md). A record names only the
/// small one; this is the one place that knows the others, so the web, the Android app and Telegram are told their
/// addresses and never work one out. Each address ends in the revision of its badge, so that a badge that was drawn
/// again reaches everybody: Telegram and browsers keep a picture by its address.
/// </summary>
/// <param name="Folding">The badge folding itself out of a flat sheet, an animated WebP. A level mark has none.</param>
/// <param name="FoldingSticker">The same as a Telegram video sticker.</param>
public sealed partial record ShippedBadge(string Small, string Large, string Sticker, string? Folding, string? FoldingSticker)
{
    private const string Badge = "achievement-";

    /// <summary>The name of each badge that ships, and its revision. package.py writes the file with the pictures.</summary>
    public static IReadOnlyDictionary<string, string> Revisions { get; } = Load();

    /// <summary>The pictures behind the address of a small or large one, on the same origin; null for an uploaded icon or none.</summary>
    public static ShippedBadge? Of(string? address) =>
        Match(address) is { } match ? Named(match.Groups["name"].Value, match.Groups["origin"].Value) : null;

    /// <summary>The mark of a level, or null when it has none.</summary>
    public static ShippedBadge? Level(string level) => Named("level-" + level.ToLowerInvariant());

    /// <summary>The badge of an achievement by its key.</summary>
    public static ShippedBadge? Achievement(string key) => Named(Badge + key);

    /// <summary>The key in the address of an achievement's shipped badge, or null for a level mark, an uploaded icon or none.</summary>
    public static string? Key(string? address) =>
        Match(address)?.Groups["name"].Value is { } name && name.StartsWith(Badge, StringComparison.Ordinal) ? name[Badge.Length..] : null;

    private static Match? Match(string? address) =>
        address is not null && Address().Match(address) is { Success: true } match && Revisions.ContainsKey(match.Groups["name"].Value) ? match : null;

    private static ShippedBadge? Named(string name, string origin = "")
    {
        if (!Revisions.TryGetValue(name, out var revision)) return null;
        string At(string form, string type) => $"{origin}/badges/{form}/{name}.{type}?v={revision}";
        var folds = name.StartsWith(Badge, StringComparison.Ordinal);
        return new ShippedBadge(
            At("128", "png"), At("512", "png"), At("sticker", "webp"), folds ? At("fold", "webp") : null, folds ? At("sticker", "webm") : null);
    }

    private static Dictionary<string, string> Load()
    {
        using var file = typeof(ShippedBadge).Assembly.GetManifestResourceStream("Mizan.Application.Achievements.badges.json")!;
        return JsonSerializer.Deserialize<Dictionary<string, string>>(file)!;
    }

    [GeneratedRegex(@"^(?<origin>.*)/badges/(?:128|512)/(?<name>(?:achievement|level)-[a-z0-9]+(?:-[a-z0-9]+)*)\.png(?:\?v=[0-9a-f]+)?$", RegexOptions.CultureInvariant)]
    private static partial Regex Address();
}
