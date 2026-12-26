using Mizan.Contracts.Achievements;
using Mizan.Contracts.Telegram;
using Mizan.Telegram.Backend;

namespace Mizan.Telegram.Bot;

/// <summary>
/// How to fold an earned badge in paper: <c>/fold</c> lists the badges the person earned, and a button there or under a
/// new badge's message sends that badge's video. The API refuses a badge that is not earned.
/// </summary>
public sealed class FoldHandler
{
    public const string Command = "/fold";

    /// <summary>Telegram shows a longer column of buttons badly; the newest badges come first.</summary>
    private const int Listed = 12;

    private const int VideoWidth = 720;
    private const int VideoHeight = 900;

    private readonly TelegramClient _telegram;
    private readonly MizanApiClient _api;
    private readonly ChatContext _context;
    private readonly Func<ApiResult<object>, string> _explain;

    public FoldHandler(TelegramClient telegram, MizanApiClient api, ChatContext context, Func<ApiResult<object>, string> explain)
    {
        _telegram = telegram;
        _api = api;
        _context = context;
        _explain = explain;
    }

    public async Task ListAsync(long chatId, ResolvedUser user, CancellationToken ct)
    {
        var badges = await _api.GetAsAsync<BadgeList>(user.UserId, "api/Achievements?PageSize=200", ct);
        if (badges is null)
        {
            await _telegram.SendMessageAsync(chatId, "I could not read your badges. Try /fold again.", ct: ct);
            return;
        }

        var earned = badges.Items.Where(badge => badge is { IsEarned: true, HasFoldGuide: true })
            .OrderByDescending(badge => badge.EarnedAt).Take(Listed).ToList();
        var text = earned.Count == 0
            ? "Each badge you earn unlocks a video that shows how to fold it in paper. Your first one is a single logged meal away."
            : "<b>Which badge do you want to fold?</b>\nEach one is a short video.";
        await _telegram.SendMessageAsync(
            chatId,
            text,
            earned.Count == 0 ? null : InlineKeyboardMarkup.Column(
                earned.Select(badge => InlineKeyboardButton.Callback(badge.Name, TelegramFoldCallbacks.Data(badge.Id))).ToArray()),
            ct);
        await _context.ReportAsync(user, ChatContext.Showed("The /fold command", text), ct);
    }

    public async Task SendAsync(long chatId, ResolvedUser user, Guid achievementId, CancellationToken ct)
    {
        await _telegram.SendTypingAsync(chatId, ct);
        var path = $"api/Achievements/{achievementId:D}/fold-guide";
        var answer = await _api.SendForResultAsync<FoldGuideDto>(user.UserId, HttpMethod.Get, path, null, ct);
        if (answer.Value is not { } guide)
        {
            await _telegram.SendMessageAsync(chatId, Escape(_explain(new ApiResult<object>(answer.Ok, null, answer.Problem, answer.Status))), ct: ct);
            return;
        }

        var caption = Caption(guide);
        var video = await _api.GetFileAsync(user.UserId, path + "/video", ct);
        if (video is null || !await _telegram.TrySendVideoAsync(chatId, video, VideoWidth, VideoHeight, (int)Math.Round(guide.Seconds), caption, ct))
            // The words alone still teach the model.
            await _telegram.SendMessageAsync(chatId, caption + "\n\n" + Steps(guide), ct: ct);
        await _context.ReportAsync(user, ChatContext.Showed($"The fold guide for the badge {guide.Achievement}", caption + "\n" + Steps(guide)), ct);
    }

    internal static string Caption(FoldGuideDto guide) =>
        $"<b>{Escape(guide.Achievement)}: {Escape(guide.Model.ToLowerInvariant())}</b>\nYou need {Escape(guide.Paper)}. {guide.Steps.Count} steps.";

    internal static string Steps(FoldGuideDto guide) =>
        string.Join('\n', guide.Steps.Select((step, index) => $"{index + 1}. {Escape(step.Text)}"));

    private static string Escape(string value) => value.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;");

    private sealed record BadgeList(IReadOnlyList<Badge> Items);

    private sealed record Badge(Guid Id, string Name, bool IsEarned, bool HasFoldGuide, DateTime? EarnedAt);
}
