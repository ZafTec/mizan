using System.Text.RegularExpressions;

namespace Mizan.Application.Interfaces;

/// <summary>
/// The fold guides that ship with the badges (design/achievement-badges/README.md). A guide belongs to a badge
/// picture, not to an achievement: an achievement has one while its icon is the shipped badge.
/// </summary>
public interface IFoldGuides
{
    /// <summary>The guide of a shipped badge, or null when there is none.</summary>
    FoldGuide? Find(string key);
}

/// <param name="VideoPath">The MP4 on this server's disk. Only a handler that checked who asks may give it out.</param>
public sealed record FoldGuide(string Model, string Paper, bool Traditional, double Seconds, IReadOnlyList<FoldGuideStep> Steps, string VideoPath);

public sealed record FoldGuideStep(string Text, double Start);

public static partial class ShippedBadge
{
    /// <summary>The key in a shipped badge's address, or null for an uploaded icon or none.</summary>
    public static string? Key(string? iconUrl) =>
        iconUrl is not null && Address().Match(iconUrl) is { Success: true } match ? match.Groups[1].Value : null;

    [GeneratedRegex(@"/badges/(?:128|512)/achievement-([a-z0-9]+(?:-[a-z0-9]+)*)\.png$", RegexOptions.CultureInvariant)]
    private static partial Regex Address();
}
