namespace Mizan.Domain.Ai;

/// <summary>
/// The name of a conversation (#369): the opening message until the assistant has answered, then a
/// short name written from the conversation. One place cleans both, so a list never shows a name
/// that is empty, quoted or too long.
/// </summary>
public static class ChatTitle
{
    /// <summary>The longest name a person may give.</summary>
    public const int MaxLength = 80;

    /// <summary>The longest name Mizan gives itself.</summary>
    public const int MaxGenerated = 60;

    /// <summary>The name of a conversation that opened with a photo and no words.</summary>
    public const string Photo = "Photo";

    private static readonly char[] Wrapping = ['"', '\'', '“', '”', '‘', '’', '«', '»', '`', '*', '_', '#', ' '];

    /// <summary>The opening message, trimmed to something that fits a list.</summary>
    public static string FromMessage(string? message)
    {
        var single = OneLine(message);
        if (single.Length == 0) return Photo;
        return single.Length <= MaxGenerated ? single : single[..(MaxGenerated - 3)].TrimEnd() + "…";
    }

    /// <summary>
    /// A name a model wrote, or null when it holds none: the first line with words, without quotes,
    /// markup, a leading "Title:" or a closing full stop, cut at a word when it is too long.
    /// </summary>
    public static string? FromModel(string? answer)
    {
        var line = (answer ?? string.Empty).Split('\n').Select(OneLine).FirstOrDefault(l => l.Trim(Wrapping).Length > 0);
        if (line is null) return null;

        line = line.Trim(Wrapping);
        foreach (var label in new[] { "Title:", "Name:" })
        {
            if (line.StartsWith(label, StringComparison.OrdinalIgnoreCase)) line = line[label.Length..].Trim(Wrapping);
        }
        line = line.TrimEnd('.').Trim(Wrapping);
        if (line.Length == 0) return null;
        if (line.Length <= MaxGenerated) return line;

        var cut = line.LastIndexOf(' ', MaxGenerated - 1);
        return (cut > 0 ? line[..cut] : line[..(MaxGenerated - 1)]).TrimEnd(' ', ',', ';', ':') + "…";
    }

    /// <summary>A name a person typed, on one line.</summary>
    public static string FromPerson(string? title) => OneLine(title);

    private static string OneLine(string? text) =>
        string.Join(' ', (text ?? string.Empty).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
}
