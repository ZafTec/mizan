using System.Globalization;
using System.Text.RegularExpressions;

namespace Mizan.Domain.Nutrition;

/// <summary>
/// A drink typed as words: "300", "0.5 l", "330 ml coffee", "2 glasses". A glass is
/// <see cref="GlassMl"/>, the amount the web's button adds. Null when the amount cannot be told, so the
/// caller asks instead of guessing.
/// </summary>
public static partial class DrinkText
{
    public const int GlassMl = 250;
    public const int BottleMl = 500;

    /// <summary>A bare number below this is more likely litres or glasses than ml, so it needs its unit.</summary>
    private const int LeastBareMl = 30;

    public static (int VolumeMl, string? Name)? Parse(string? text)
    {
        var match = Shape().Match(text?.Trim() ?? string.Empty);
        if (!match.Success
            || !decimal.TryParse(match.Groups["n"].Value.Replace(',', '.'), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var number))
            return null;

        var unit = match.Groups["u"].Value.ToLowerInvariant();
        decimal? factor = unit switch
        {
            "" => number >= LeastBareMl ? 1 : null,
            "ml" => 1,
            "cl" => 10,
            "dl" => 100,
            "l" or "liter" or "liters" or "litre" or "litres" => 1000,
            _ => GlassMl,
        };
        if (factor is null || Hydration.EstimatedVolume(number * factor.Value) is not { } volume) return null;

        var name = match.Groups["name"].Value.Trim();
        if (name.StartsWith("of ", StringComparison.OrdinalIgnoreCase)) name = name[3..].Trim();
        return (volume, name.Length == 0 ? null : Hydration.Name(name));
    }

    [GeneratedRegex(@"^(?<n>\d{1,5}(?:[.,]\d{1,2})?)\s*(?<u>ml|cl|dl|lit(?:er|re)s?|l|glass(?:es)?)?(?![\p{L}\d.,])(?<name>.*)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Singleline)]
    private static partial Regex Shape();
}
