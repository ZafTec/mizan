using System.Globalization;
using Mizan.Contracts.Ai;
using Mizan.Contracts.Nutrition;
using Mizan.Telegram.Backend;

namespace Mizan.Telegram.Bot;

/// <summary>
/// The week in a picture: <c>/week</c>, its button for the week before, and the picture under an assistant reply
/// that reported on a week. The API adds up the numbers, writes the words and draws the picture
/// (<c>GET /api/Nutrition/week-report</c> and <c>/image</c>); the bot sends them, only when the person asks.
/// </summary>
public sealed class WeekHandler
{
    public const string Command = "/week";

    /// <summary>Shows the seven days that end on a date (<c>wk:yyyy-MM-dd</c>).</summary>
    public const string Prefix = "wk:";

    private readonly TelegramClient _telegram;
    private readonly MizanApiClient _api;
    private readonly ChatContext _context;

    public WeekHandler(TelegramClient telegram, MizanApiClient api, ChatContext context)
    {
        _telegram = telegram;
        _api = api;
        _context = context;
    }

    public async Task HandleCallbackAsync(long chatId, ResolvedUser user, string data, CancellationToken ct)
    {
        if (DateOnly.TryParseExact(data[Prefix.Length..], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var to))
            await SendAsync(chatId, user, to, ct);
    }

    /// <summary>The seven days that end on <paramref name="to"/>, the person's today when null.</summary>
    public async Task SendAsync(long chatId, ResolvedUser user, DateOnly? to, CancellationToken ct)
    {
        await _telegram.SendTypingAsync(chatId, ct);
        var report = await _api.GetAsAsync<WeekReportDto>(user.UserId, "api/Nutrition/week-report" + Query(to), ct);
        if (report is null)
        {
            await _telegram.SendMessageAsync(chatId, "I could not read that week. Try /week again.", ct: ct);
            return;
        }

        var caption = Caption(report);
        var before = InlineKeyboardMarkup.Column(
            InlineKeyboardButton.Callback("The week before", $"{Prefix}{report.From.AddDays(-1):yyyy-MM-dd}"));
        var picture = await _api.GetImageAsync(user.UserId, "api/Nutrition/week-report/image" + Query(report.To), ct);
        // The words hold the whole report, so a picture that fails takes nothing away.
        if (picture is null || !await _telegram.TrySendPictureAsync(chatId, picture, caption, before, ct))
            await _telegram.SendMessageAsync(chatId, caption, before, ct);
        await _context.ReportAsync(user, ChatContext.Showed("The /week command", caption), ct);
    }

    /// <summary>The picture for each week the assistant reported on. Its reply already holds the words.</summary>
    public async Task SendCardsAsync(long chatId, ResolvedUser user, IReadOnlyList<AiCardDto>? cards, CancellationToken ct)
    {
        foreach (var to in Weeks(cards))
        {
            if (await _api.GetImageAsync(user.UserId, "api/Nutrition/week-report/image" + Query(to), ct) is { } picture)
                await _telegram.TrySendPictureAsync(chatId, picture, string.Empty, ct: ct);
        }
    }

    /// <summary>The last day of each different week in the cards, two at most: a comparison needs no more.</summary>
    internal static IReadOnlyList<DateOnly> Weeks(IReadOnlyList<AiCardDto>? cards) => (cards ?? [])
        .Where(card => card.Type == AiCardTypes.WeekReport && card.Data.TryGetProperty("to", out _))
        .Select(card => DateOnly.TryParse(card.Data.GetProperty("to").GetString(), CultureInfo.InvariantCulture, out var to) ? to : (DateOnly?)null)
        .OfType<DateOnly>().Distinct().Take(2).ToList();

    internal static string Caption(WeekReportDto report) =>
        $"<b>{report.From.ToString("d MMM", CultureInfo.InvariantCulture)} to {report.To.ToString("d MMM", CultureInfo.InvariantCulture)}</b>\n"
        + string.Join('\n', report.Summary.Select(line => line.Replace("&", "&amp;").Replace("<", "&lt;")));

    private static string Query(DateOnly? to) => to is { } date ? $"?to={date:yyyy-MM-dd}" : string.Empty;
}
