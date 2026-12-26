using System.Collections.Concurrent;
using System.Text.Json;
using Mizan.Application.Interfaces;

namespace Mizan.Infrastructure.Services;

/// <summary>Reads the guides that are copied beside the application: <c>FoldGuides/{key}.json</c> and <c>.mp4</c>.</summary>
public sealed class FoldGuideLibrary : IFoldGuides
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private readonly ConcurrentDictionary<string, FoldGuide?> _guides = new();

    public FoldGuide? Find(string key) => _guides.GetOrAdd(key, Load);

    private static FoldGuide? Load(string key)
    {
        var folder = Path.Combine(AppContext.BaseDirectory, "FoldGuides");
        var words = Path.Combine(folder, key + ".json");
        var video = Path.Combine(folder, key + ".mp4");
        if (!File.Exists(words) || !File.Exists(video)) return null;

        var file = JsonSerializer.Deserialize<GuideFile>(File.ReadAllText(words), Json)!;
        return new FoldGuide(file.Title, file.Paper, file.Origin == "Traditional", file.Seconds, file.Steps, video);
    }

    private sealed record GuideFile(string Title, string Paper, string Origin, double Seconds, List<FoldGuideStep> Steps);
}
