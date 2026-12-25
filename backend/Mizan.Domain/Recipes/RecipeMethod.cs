using System.Text.RegularExpressions;

namespace Mizan.Domain.Recipes;

/// <summary>One step of a recipe: what to do, the part it belongs to, and whether it is an estimate.</summary>
public sealed record RecipeStep(string Text, string? Section = null, bool Estimated = false);

/// <summary>
/// A recipe's method, read from and written to its one text column (#360). A line is a step; a line that is
/// only a name and a colon ("Blueberry topping:") starts a part; lines under "Notes:" are notes; and
/// "(est.)" at the end of a step marks an estimate. The text stays readable wherever it is shown whole.
/// Every surface goes through <see cref="Read"/> and <see cref="Write"/>, so none splits the text itself.
/// </summary>
public sealed partial record RecipeMethod(IReadOnlyList<RecipeStep> Steps, IReadOnlyList<string> Notes)
{
    public const int MaxSteps = 60;
    public const int MaxStepLength = 1000;
    public const int MaxSectionLength = 60;
    public const int MaxNotes = 20;

    private const string NotesHeading = "Notes:";

    public static readonly RecipeMethod Empty = new([], []);

    /// <summary>
    /// Reads a method as people write it: numbered or not, one line or many. <paramref name="sections"/> are
    /// the parts the ingredients name, so "Sauce: blend the yogurt" joins the sauce while "Tip: ..." is a note
    /// and "Meanwhile: ..." stays a sentence.
    /// </summary>
    public static RecipeMethod Read(string? text, IEnumerable<string?>? sections = null)
    {
        if (string.IsNullOrWhiteSpace(text)) return Empty;
        var known = (sections ?? []).OfType<string>().Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var steps = new List<RecipeStep>();
        var notes = new List<string>();
        string? section = null;
        var inNotes = false;
        var topic = string.Empty;

        foreach (var raw in Lines(text))
        {
            var line = Bullet().Replace(raw, string.Empty).Trim();
            if (!line.Any(char.IsLetterOrDigit)) continue;

            if (Heading().Match(line) is { Success: true } heading)
            {
                var name = heading.Groups["name"].Value.Trim();
                inNotes = NoteName().IsMatch(name);
                // "Storage: keeps 3 days" needs its first word; "Note: keeps 3 days" does not.
                topic = PlainNote().IsMatch(name) ? string.Empty : name + ": ";
                if (!inNotes) section = Known(name, known) ?? name;
                continue;
            }

            if (Prefix().Match(line) is { Success: true } prefix)
            {
                var name = prefix.Groups["name"].Value.Trim();
                var body = prefix.Groups["body"].Value.Trim();
                if (NoteName().IsMatch(name))
                {
                    notes.Add(PlainNote().IsMatch(name) ? Capital(body) : line);
                    continue;
                }
                if (!inNotes && Known(name, known) is { } part)
                {
                    steps.Add(Step(Capital(body), part));
                    continue;
                }
            }

            if (inNotes) notes.Add(topic + line);
            else steps.Add(Step(line, section));
        }
        return new RecipeMethod(steps, notes);
    }

    /// <summary>The text to store. A step with no part joins the part before it, as it reads on the page.</summary>
    public static string? Write(IEnumerable<RecipeStep> steps, IEnumerable<string>? notes = null)
    {
        var lines = new List<string>();
        string? section = null;
        foreach (var step in steps)
        {
            var text = OneLine(step.Text);
            if (text.Length == 0) continue;
            var part = step.Section is null ? string.Empty : OneLine(step.Section).TrimEnd(':').Trim();
            if (part.Length > 0 && !string.Equals(part, section, StringComparison.OrdinalIgnoreCase))
            {
                if (lines.Count > 0) lines.Add(string.Empty);
                lines.Add(part + ":");
                section = part;
            }
            lines.Add(step.Estimated && !EstimateMark().IsMatch(text) ? text + " (est.)" : text);
        }

        var kept = (notes ?? []).Select(note => OneLine(note).TrimEnd(':')).Where(note => note.Length > 0).ToList();
        if (kept.Count > 0)
        {
            if (lines.Count > 0) lines.Add(string.Empty);
            lines.Add(NotesHeading);
            lines.AddRange(kept);
        }
        return lines.Count == 0 ? null : string.Join('\n', lines);
    }

    /// <summary>
    /// Whether the words read back as a step. "Sauce:" alone would become a part, and "Note: ..." a note.
    /// </summary>
    public static bool IsStep(string text) => Read(OneLine(text)) is { Steps.Count: > 0, Notes.Count: 0 };

    /// <summary>Whether the words can name a part: short, no sentence, and not the name of the notes.</summary>
    public static bool IsSection(string name) => OneLine(name).TrimEnd(':').Trim() is var part && Heading().IsMatch(part + ":") && !NoteName().IsMatch(part);

    private static RecipeStep Step(string line, string? section)
    {
        var estimated = EstimateMark().Match(line);
        return estimated.Success
            ? new RecipeStep(line[..estimated.Index].TrimEnd(), section, true)
            : new RecipeStep(line, section);
    }

    /// <summary>The lines of the text. "1. Mix. 2. Bake." on one line is two.</summary>
    private static IEnumerable<string> Lines(string text)
    {
        var lines = text.Replace("\r", string.Empty).Split('\n');
        if (lines.Count(line => line.Trim().Length > 0) > 1) return lines;
        var starts = InlineNumber().Matches(text).Where((match, index) => match.Groups["n"].Value == (index + 1).ToString()).ToList();
        if (starts.Count < 2 || text[..starts[0].Index].Trim().Length > 0) return lines;
        return starts.Select((start, i) => text[start.Index..(i + 1 < starts.Count ? starts[i + 1].Index : text.Length)]);
    }

    private static string? Known(string name, List<string> sections) =>
        sections.FirstOrDefault(section => string.Equals(section, name, StringComparison.OrdinalIgnoreCase));

    private static string OneLine(string text) => Spaces().Replace(text, " ").Trim();

    private static string Capital(string text) => text.Length == 0 ? text : char.ToUpperInvariant(text[0]) + text[1..];

    /// <summary>"1. ", "2) ", "Step 3: ", "- ", "• " before a step. "1.5 cups" and "2 eggs" are not.</summary>
    [GeneratedRegex(@"^\s*(?:(?:step\s*)?\d{1,2}\s*[.):](?!\d)\s*|step\s+\d{1,2}\s*-\s+|[-*•–]\s+)", RegexOptions.IgnoreCase)]
    private static partial Regex Bullet();

    [GeneratedRegex(@"(?:^|(?<=[.!?]\s)|(?<=\s))(?<n>\d{1,2})[.)]\s+(?=\p{L})")]
    private static partial Regex InlineNumber();

    [GeneratedRegex(@"^(?<name>\p{L}[^:.!?]{0,59}):$")]
    private static partial Regex Heading();

    [GeneratedRegex(@"^(?<name>\p{L}[^:.!?]{0,59}):\s+(?<body>\S.*)$")]
    private static partial Regex Prefix();

    [GeneratedRegex(@"^(?:notes?|(?:chef'?s |cook'?s )?tips?|storage(?: tips?| notes?)?|to (?:store|freeze|reheat)|storing|reheating|freezing|make[- ]ahead)$", RegexOptions.IgnoreCase)]
    private static partial Regex NoteName();

    [GeneratedRegex(@"^(?:notes?|tips?)$", RegexOptions.IgnoreCase)]
    private static partial Regex PlainNote();

    [GeneratedRegex(@"\s*\(est(?:\.|imated)?\)\.?$", RegexOptions.IgnoreCase)]
    private static partial Regex EstimateMark();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();
}
