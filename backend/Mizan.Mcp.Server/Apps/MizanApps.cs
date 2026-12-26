using ModelContextProtocol.Extensions.Apps;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace Mizan.Mcp.Server.Apps;

/// <summary>
/// The small interactive views Mizan shows inside a chat (MCP Apps). Each one is a
/// single HTML page the host renders in a sandbox. A page can only call tools
/// through its host, so it never holds a credential and can do no more than the
/// connection allows.
/// </summary>
public static class MizanApps
{
    public const string NutritionDay = "ui://mizan/nutrition-day.html";
    public const string FoodPhoto = "ui://mizan/food-photo.html";
    public const string BodyTrend = "ui://mizan/body-trend.html";
    public const string MealPlan = "ui://mizan/meal-plan.html";

    private static readonly string[] Pages = ["nutrition-day", "food-photo", "body-trend", "meal-plan"];

    /// <summary>Where a page takes the shared host bridge (<c>_bridge.js</c>) when it is served.</summary>
    public const string BridgeMarker = "<!-- mizan:bridge -->";

    public static IEnumerable<McpServerResource> Resources(McpToolset toolset = McpToolset.Legacy, McpLinks? links = null) => Pages.Select(page =>
    {
        var html = Page(page, toolset);
        var uri = $"ui://mizan/{page}.html";
        // A host reads the page's limits from the page it was served, so they are on it as well as on the listing.
        McpServerResource? resource = null;
        resource = McpServerResource.Create(
            () => new TextResourceContents { Uri = uri, MimeType = McpApps.HtmlMimeType, Text = html, Meta = resource!.ProtocolResourceTemplate.Meta },
            new McpServerResourceCreateOptions
            {
                UriTemplate = uri,
                Name = page,
                MimeType = McpApps.HtmlMimeType,
            });
        var ui = new McpUiResourceMeta { PrefersBorder = false };
        // The photo view sends the chosen file to its one-time address on the app's origin (docs/MCP.md#images).
        // Every other page, and this one with the legacy tools, reaches nothing.
        if (page == "food-photo" && toolset == McpToolset.Tasks && links is not null)
            ui.Csp = new McpUiResourceCsp { ConnectDomains = [links.AppUrl] };
        return McpApps.SetResourceUi(resource, ui);
    });

    private static readonly Lazy<string> Bridge = new(() => Read("apps/_bridge.js"));

    /// <summary>
    /// The page with the shared host bridge inlined at its marker. Served pages stay one file each,
    /// because the host blocks network requests, while the bridge is kept once in the source.
    /// The bridge is preceded by <c>const toolset</c>, "legacy" or "tasks": a page that calls tools itself
    /// (the day arrows, Log, Shopping list) calls the ones this server serves. The server knows its toolset
    /// when it serves the page, so the page does not depend on a host passing a result's metadata through.
    /// </summary>
    internal static string Page(string page, McpToolset toolset = McpToolset.Legacy)
    {
        var html = Read($"apps/{page}.html");
        if (!html.Contains(BridgeMarker, StringComparison.Ordinal))
            throw new InvalidOperationException($"The app page {page} has no {BridgeMarker} marker, so it would be served without its host bridge.");
        var bridge = $"const toolset = \"{McpToolsets.Name(toolset)}\";\n" + Bridge.Value;
        return html.Replace(BridgeMarker, bridge, StringComparison.Ordinal);
    }

    private static string Read(string resource)
    {
        var assembly = typeof(MizanApps).Assembly;
        using var stream = assembly.GetManifestResourceStream(resource)
            ?? throw new InvalidOperationException($"The app resource {resource} is not embedded.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
