using System.Globalization;
using System.Net;
using System.Text;
using Mizan.Contracts.Nutrition;
using Mizan.Domain.Nutrition;
using Mizan.Telegram.Backend;

namespace Mizan.Telegram.Bot;

/// <summary>
/// Water and other drinks: <c>/water</c> shows the day with a button per usual amount, <c>/water 330 ml coffee</c>
/// logs one, and a photo card's drink buttons (<see cref="PhotoCard.DrinkPrefix"/>) log what was recognised. The API
/// adds the day up; every reply shows its total.
/// </summary>
public sealed class WaterHandler
{
    public const string Command = "/water";

    /// <summary>Adds that many ml of water (<c>wt:250</c>).</summary>
    public const string AddPrefix = "wt:";

    /// <summary>Takes one drink back out (<c>wu:{id}</c>).</summary>
    public const string UndoPrefix = "wu:";

    private static readonly int[] Amounts = [DrinkText.GlassMl, DrinkText.BottleMl, 750];

    private readonly TelegramClient _telegram;
    private readonly MizanApiClient _api;
    private readonly ChatContext _context;

    public WaterHandler(TelegramClient telegram, MizanApiClient api, ChatContext context)
    {
        _telegram = telegram;
        _api = api;
        _context = context;
    }

    public static bool IsCallback(string data) =>
        data.StartsWith(AddPrefix, StringComparison.Ordinal) || data.StartsWith(UndoPrefix, StringComparison.Ordinal);

    public async Task HandleCommandAsync(long chatId, ResolvedUser user, string argument, CancellationToken ct)
    {
        if (argument.Length == 0)
        {
            var day = await _api.GetAsAsync<HydrationDayDto>(user.UserId, "api/Hydration", ct);
            var text = day is null ? "I could not read your water. Try /water again." : Card(day);
            await _telegram.SendMessageAsync(chatId, text, day is null ? null : Keyboard(), ct);
            await _context.ReportAsync(user, ChatContext.Showed("The /water command", text), ct);
            return;
        }

        if (DrinkText.Parse(argument) is not { } drink)
        {
            await _telegram.SendMessageAsync(
                chatId,
                "Say how much, such as <code>/water 300</code>, <code>/water 0.5 l</code> or <code>/water 330 ml coffee</code>.",
                Keyboard(), ct);
            return;
        }

        await LogAsync(chatId, user, drink.VolumeMl, drink.Name, ct);
    }

    public async Task HandleCallbackAsync(long chatId, ResolvedUser user, string data, CancellationToken ct)
    {
        if (data.StartsWith(AddPrefix, StringComparison.Ordinal))
        {
            if (int.TryParse(data[AddPrefix.Length..], NumberStyles.None, CultureInfo.InvariantCulture, out var volume))
                await LogAsync(chatId, user, volume, null, ct);
            return;
        }

        if (!Guid.TryParseExact(data[UndoPrefix.Length..], "N", out var id)) return;
        var result = await _api.SendForResultAsync<HydrationDayDto>(user.UserId, HttpMethod.Delete, $"api/Hydration/drinks/{id}", null, ct);
        var text = result switch
        {
            { Ok: true, Value: { } day } => $"Removed. {Total(day)}",
            { Status: HttpStatusCode.NotFound } => "That drink is already gone.",
            _ => result.Problem ?? "I could not remove that. Try again.",
        };
        await _telegram.SendMessageAsync(chatId, Escape(text), result.Ok ? Keyboard() : null, ct);
        await _context.ReportAsync(user, $"In Telegram the person pressed Undo on a drink: {text}", ct);
    }

    /// <summary>Logs a drink and says what the day comes to, or why the API refused it.</summary>
    private async Task LogAsync(long chatId, ResolvedUser user, int volumeMl, string? name, CancellationToken ct)
    {
        var (text, drink) = await SaveAsync(user, volumeMl, name, ct);
        await _telegram.SendMessageAsync(
            chatId,
            Escape(text),
            drink is null ? null : new InlineKeyboardMarkup
            {
                InlineKeyboard =
                [
                    Amounts.Select(Add).ToList(),
                    [InlineKeyboardButton.Callback("Undo", $"{UndoPrefix}{drink.Id:N}")],
                ],
            },
            ct);
        await _context.ReportAsync(user, $"In Telegram the person logged a drink. {text}", ct);
    }

    /// <summary>Saves the drink for whichever card asked. The words say what happened either way.</summary>
    public async Task<(string Text, DrinkDto? Drink)> SaveAsync(ResolvedUser user, int volumeMl, string? name, CancellationToken ct)
    {
        var result = await _api.SendForResultAsync<DrinkResult>(
            user.UserId, HttpMethod.Post, "api/Hydration/drinks", new LogDrinkRequest { VolumeMl = volumeMl, Name = name }, ct);
        return result is { Ok: true, Value: { } saved }
            ? ($"Added {saved.Drink.Name.ToLowerInvariant()}, {Ml(saved.Drink.VolumeMl)}. {Total(saved.Day)}", saved.Drink)
            : (result.Problem ?? "I could not add that. Try again.", null);
    }

    internal static string Card(HydrationDayDto day)
    {
        var text = new StringBuilder("<b>Water and drinks today</b>\n").Append("<b>").Append(Ml(day.TotalMl)).Append("</b> of ")
            .Append(Ml(day.TargetMl)).Append(" (").Append(day.Percent).Append("%)");
        foreach (var drink in day.Drinks.TakeLast(12))
            text.Append("\n• ").Append(Escape(drink.Name)).Append(", ").Append(Ml(drink.VolumeMl));
        return text.ToString();
    }

    internal static string Total(HydrationDayDto day) => day.RemainingMl > 0
        ? $"{Hydration.Text(day.TotalMl, day.TargetMl)} today."
        : $"{Ml(day.TotalMl)} today, target reached.";

    internal static string Ml(int volume) => volume.ToString("#,0", CultureInfo.InvariantCulture) + " ml";

    private static InlineKeyboardMarkup Keyboard() => new() { InlineKeyboard = [Amounts.Select(Add).ToList()] };

    private static InlineKeyboardButton Add(int volume) =>
        InlineKeyboardButton.Callback($"+ {Ml(volume)}", AddPrefix + volume.ToString(CultureInfo.InvariantCulture));

    private static string Escape(string value) => value.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;");
}
