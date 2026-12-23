namespace Mizan.Mcp.Server;

/// <summary>
/// The web app's addresses as the MCP service tells them to a model. One place, so a deployment
/// on another host never points its users at the wrong site. <c>App:PublicUrl</c> names the app;
/// without it the service takes <c>Mcp:PublicUrl</c> minus its trailing <c>/mcp</c>, since both
/// sit on the one public host in production.
/// </summary>
public sealed class McpLinks
{
    public const string DefaultAppUrl = "http://localhost:3000";

    public McpLinks(IConfiguration? configuration)
        : this(configuration?["App:PublicUrl"], configuration?["Mcp:PublicUrl"]) { }

    public McpLinks(string? appPublicUrl, string? mcpPublicUrl) => AppUrl = Resolve(appPublicUrl, mcpPublicUrl);

    /// <summary>The web app's origin, without a trailing slash.</summary>
    public string AppUrl { get; }

    public string Billing => $"{AppUrl}/billing";

    /// <summary>Web pages of slugged records, the path before the slug, as the API's tool replies name them (#317).</summary>
    public const string RecipePage = "/recipes/", MealPlanPage = "/meal-plan/", ShoppingListPage = "/shopping-lists/";

    /// <summary>
    /// The API's JSON for one record with <c>webUrl</c>, its page on the web app, added beside its <c>slug</c> (#317).
    /// Anything that is not an object with a slug comes back as it was.
    /// </summary>
    public string WithWebUrl(string json, string pagePath)
    {
        try
        {
            if (System.Text.Json.Nodes.JsonNode.Parse(json) is not System.Text.Json.Nodes.JsonObject record
                || record["slug"]?.GetValueKind() != System.Text.Json.JsonValueKind.String
                || record["slug"]!.GetValue<string>() is not { Length: > 0 } slug)
            {
                return json;
            }
            record["webUrl"] = AppUrl + pagePath + Uri.EscapeDataString(slug);
            return record.ToJsonString();
        }
        catch (System.Text.Json.JsonException)
        {
            return json;
        }
    }

    public string LimitReached(int monthlyLimit) =>
        $"[MONTHLY LIMIT REACHED] The free plan includes {monthlyLimit} MCP calls per month. Upgrade at {Billing}.";

    public string UpgradeRequired(string message) =>
        $"[UPGRADE REQUIRED] {message} Manage plan: {Billing}";

    internal static string Resolve(string? appPublicUrl, string? mcpPublicUrl)
    {
        if (!string.IsNullOrWhiteSpace(appPublicUrl)) return appPublicUrl.Trim().TrimEnd('/');

        if (!string.IsNullOrWhiteSpace(mcpPublicUrl))
        {
            var origin = mcpPublicUrl.Trim().TrimEnd('/');
            if (origin.EndsWith("/mcp", StringComparison.OrdinalIgnoreCase)) origin = origin[..^"/mcp".Length];
            return origin;
        }

        return DefaultAppUrl;
    }
}
