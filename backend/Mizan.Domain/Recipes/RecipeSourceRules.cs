namespace Mizan.Domain.Recipes;

/// <summary>
/// What counts as a recipe's source, and which site it is on (#356). Every surface that writes or shows one
/// uses this, so a link is cleaned and named the same way everywhere.
/// </summary>
public static class RecipeSourceRules
{
    public const int MaxSources = 10;
    public const int MaxUrlLength = 2048;
    public const int MaxLabelLength = 120;

    /// <summary>The key of a site with no icon of its own.</summary>
    public const string Web = "web";

    private static readonly (string Host, string Key, string Name)[] Sites =
    [
        ("youtube.com", "youtube", "YouTube"),
        ("youtu.be", "youtube", "YouTube"),
        ("instagram.com", "instagram", "Instagram"),
        ("tiktok.com", "tiktok", "TikTok"),
        ("facebook.com", "facebook", "Facebook"),
        ("fb.watch", "facebook", "Facebook"),
        ("pinterest.com", "pinterest", "Pinterest"),
        ("pin.it", "pinterest", "Pinterest"),
        ("reddit.com", Web, "Reddit"),
        ("x.com", "x", "X"),
        ("twitter.com", "x", "X"),
        ("docs.google.com", "google-docs", "Google Docs"),
    ];

    /// <summary>Parts of a shared link that follow the person who shared it, not the page.</summary>
    private static readonly HashSet<string> Tracking = new(StringComparer.OrdinalIgnoreCase) { "si", "igsh", "igshid", "fbclid", "gclid", "feature" };

    /// <summary>
    /// The address to store: http or https with a real host, without tracking. An address with no scheme
    /// ("youtu.be/abc") gets https. Null when it is not a web address.
    /// </summary>
    public static string? Clean(string? written)
    {
        var text = written?.Trim();
        if (string.IsNullOrEmpty(text) || text.Any(char.IsWhiteSpace)) return null;
        if (!text.Contains("://", StringComparison.Ordinal)) text = "https://" + text;
        if (!Uri.TryCreate(text, UriKind.Absolute, out var uri)
            || (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp)
            || uri.UserInfo.Length > 0
            || uri.HostNameType != UriHostNameType.Dns
            || !uri.Host.Contains('.'))
            return null;

        var kept = uri.Query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries)
            .Where(p => p.Split('=', 2)[0] is var name && !Tracking.Contains(name) && !name.StartsWith("utm_", StringComparison.OrdinalIgnoreCase));
        var query = string.Join('&', kept);
        var clean = uri.GetLeftPart(UriPartial.Path) + (query.Length > 0 ? "?" + query : string.Empty) + uri.Fragment;
        return clean.Length <= MaxUrlLength ? clean : null;
    }

    /// <summary>The site a stored address is on: a key for its icon, and the name to show.</summary>
    public static (string Key, string Name) SiteOf(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri)) return (Web, url);
        var host = uri.Host.StartsWith("www.", StringComparison.OrdinalIgnoreCase) ? uri.Host[4..] : uri.Host;
        foreach (var site in Sites)
            if (host.Equals(site.Host, StringComparison.OrdinalIgnoreCase) || host.EndsWith("." + site.Host, StringComparison.OrdinalIgnoreCase))
                return (site.Key, site.Name);
        return (Web, host.ToLowerInvariant());
    }
}
