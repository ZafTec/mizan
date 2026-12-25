using System.Globalization;
using System.Text.RegularExpressions;

namespace Mizan.Domain.Recipes;

/// <summary>A time a step gives, to start a timer with. <paramref name="Label"/> is the step's own words.</summary>
public sealed record StepTimer(int Seconds, string Label);

/// <summary>
/// Finds the times in a step: "bake 40 to 50 minutes" (#362). A range counts to its lower end, when it is time
/// to look. A time that is a limit ("keeps up to 3 hours", "within 2 hours") starts nothing.
/// </summary>
public static partial class StepTimers
{
    /// <summary>Longer waits (a marinade overnight) are not timed from a page kept open.</summary>
    private const int MaxSeconds = 4 * 60 * 60;
    private const int MinSeconds = 5;

    public static IReadOnlyList<StepTimer> Read(string text) =>
        Time().Matches(text)
            .Where(match => !Limit().IsMatch(text[..match.Index]))
            .Select(match => new StepTimer(Seconds(match), match.Value.Trim()))
            .Where(timer => timer.Seconds is >= MinSeconds and <= MaxSeconds)
            .DistinctBy(timer => (timer.Seconds, timer.Label.ToLowerInvariant()))
            .ToList();

    private static int Seconds(Match match)
    {
        var main = Number(match.Groups["n"].Value) * UnitSeconds(match.Groups["unit"].Value);
        var rest = match.Groups["n2"].Success ? Number(match.Groups["n2"].Value) * UnitSeconds(match.Groups["unit2"].Value) : 0;
        return (int)Math.Min(main + rest, int.MaxValue);
    }

    private static decimal Number(string written)
    {
        written = written.Trim();
        if (Words.TryGetValue(written.ToLowerInvariant(), out var word)) return word;
        decimal total = 0;
        foreach (Match part in NumberPart().Matches(written))
        {
            if (part.Value is "½") total += 0.5m;
            else if (part.Value is "¼") total += 0.25m;
            else if (part.Value is "¾") total += 0.75m;
            else if (part.Value.Split('/') is [var top, var over])
                total += over.Trim('0').Length == 0 ? 0 : decimal.Parse(top, CultureInfo.InvariantCulture) / decimal.Parse(over, CultureInfo.InvariantCulture);
            else total += decimal.Parse(part.Value, CultureInfo.InvariantCulture);
        }
        return total;
    }

    private static readonly Dictionary<string, decimal> Words = new()
    {
        ["a"] = 1,
        ["an"] = 1,
        ["one"] = 1,
        ["two"] = 2,
        ["three"] = 3,
        ["four"] = 4,
        ["five"] = 5,
        ["ten"] = 10,
        ["half an"] = 0.5m,
    };

    private static int UnitSeconds(string unit) => char.ToLowerInvariant(unit[0]) switch
    {
        'h' => 3600,
        'm' => 60,
        _ => 1,
    };

    private const string NumberPattern = @"(?:\d{1,3}\s+\d/\d|\d/\d|\d{1,3}(?:\.\d+)?\s?[½¼¾]?|[½¼¾])";
    private const string UnitPattern = @"(?:hours?|hrs?|minutes?|mins?|seconds?|secs?)";

    [GeneratedRegex(@"(?<![\d/.,-])(?<n>" + NumberPattern + @"|\b(?:half an|an?|one|two|three|four|five|ten)\b)(?:\s*(?:-|–|to|or)\s*" + NumberPattern + @")?\s*(?:more\s+)?-?(?<unit>" + UnitPattern + @")\b(?:\s*(?:and\s+)?(?<n2>\d{1,2})\s*(?<unit2>minutes?|mins?|seconds?|secs?)\b)?(?:\s+(?:per|each|a|on each|on the first|on the second)\s+side)?(?!\s+(?:less|shorter|before|ago)\b)", RegexOptions.IgnoreCase)]
    private static partial Regex Time();

    [GeneratedRegex(@"\b(?:up to|within|under|less than|no more than|at most|every)\s+(?:the\s+)?(?:about\s+)?$", RegexOptions.IgnoreCase)]
    private static partial Regex Limit();

    [GeneratedRegex(@"\d+/\d+|\d+(?:\.\d+)?|[½¼¾]")]
    private static partial Regex NumberPart();
}
