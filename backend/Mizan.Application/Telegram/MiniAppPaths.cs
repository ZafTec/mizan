using System.Globalization;
using Mizan.Contracts.Telegram;

namespace Mizan.Application.Telegram;

/// <summary>
/// The Mini App page for a notification's web link, for the <b>Open</b> button
/// under a notification sent to Telegram. Only pages the Mini App has are
/// mapped: a plan (<c>/meal-plan/{slug}</c>, optionally <c>?day=yyyy-MM-dd</c>)
/// and a shopping list (<c>/shopping-lists/{slug}</c>). A link stored before
/// slugs names the record by its id, and maps the same way (#288). Anything
/// else answers null, and the bot sends the text without a button.
/// </summary>
public static class MiniAppPaths
{
    public static string? ForLink(string? linkUrl)
    {
        if (string.IsNullOrWhiteSpace(linkUrl)) return null;

        var query = linkUrl.IndexOf('?');
        var path = (query < 0 ? linkUrl : linkUrl[..query]).TrimEnd('/');
        var segments = path.Split('/');
        if (segments is not ["", var page, var raw] || ToKey(raw) is not { } key) return null;

        return page switch
        {
            "meal-plan" => Day(query < 0 ? string.Empty : linkUrl[(query + 1)..]) is { } day
                ? $"{MiniAppPages.Plan}?plan={key}&day={day:yyyy-MM-dd}"
                : $"{MiniAppPages.Plan}?plan={key}",
            "shopping-lists" => $"{MiniAppPages.ShoppingList}?list={key}",
            _ => null,
        };
    }

    /// <summary>An id, or a slug as <c>Slugs</c> makes them; anything else, a route word such as <c>shopping-list</c> included, is not a record's address.</summary>
    private static string? ToKey(string raw)
    {
        if (Guid.TryParse(raw, out var guid)) return guid.ToString("D");
        return raw.Length <= Mizan.Domain.Slugs.MaxLength && Mizan.Domain.Slugs.CanStandAlone(raw)
            && raw.All(c => c is >= 'a' and <= 'z' or >= '0' and <= '9' or '-')
            ? raw
            : null;
    }

    private static DateOnly? Day(string query)
    {
        foreach (var pair in query.Split('&'))
        {
            if (pair.StartsWith("day=", StringComparison.Ordinal)
                && DateOnly.TryParseExact(pair["day=".Length..], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day))
            {
                return day;
            }
        }
        return null;
    }
}
