using System.Globalization;
using System.Net;
using System.Text;
using Microsoft.Extensions.Options;
using Mizan.Contracts.Ai;
using Mizan.Contracts.Meals;
using Mizan.Contracts.Measurements;
using Mizan.Contracts.Notifications;
using Mizan.Contracts.Nutrition;
using Mizan.Contracts.Planning;
using Mizan.Contracts.Telegram;
using Mizan.Contracts.Users;
using Mizan.Domain.Nutrition;
using Mizan.Telegram.Backend;
using Mizan.Domain.Media;

namespace Mizan.Telegram.Bot;

/// <summary>
/// One update in, zero or more Telegram calls out.
///
/// The routing is deliberately shallow: resolve the chat to a user, or refuse.
/// Everything past that point is the API's decision, not this service's - it
/// formats a request, formats a reply, and holds no opinion in between.
/// </summary>
public sealed class UpdateHandler
{
    private readonly TelegramClient _telegram;
    private readonly MizanApiClient _api;
    private readonly TelegramBotOptions _options;
    private readonly ILogger<UpdateHandler> _logger;
    private readonly PlanMeHandler _planMe;
    private readonly RemindHandler _remind;
    private readonly RecipeHandler _recipe;
    private readonly WorkoutHandler _workout;
    private readonly WeekHandler _week;
    private readonly WaterHandler _water;
    private readonly FoldHandler _fold;
    private readonly ChatContext _context;

    public UpdateHandler(
        TelegramClient telegram,
        MizanApiClient api,
        IOptions<TelegramBotOptions> options,
        ILogger<UpdateHandler> logger)
    {
        _telegram = telegram;
        _api = api;
        _options = options.Value;
        _logger = logger;
        _context = new ChatContext(api);
        _planMe = new PlanMeHandler(telegram, api, _context, options.Value);
        _remind = new RemindHandler(telegram, api, _context, ExplainFailure);
        _recipe = new RecipeHandler(telegram, api, _context, options.Value, ExplainFailure);
        _workout = new WorkoutHandler(telegram, api, _context, options.Value, ExplainFailure);
        _week = new WeekHandler(telegram, api, _context);
        _water = new WaterHandler(telegram, api, _context);
        _fold = new FoldHandler(telegram, api, _context, ExplainFailure);
    }

    /// <summary>Handles an update that is not tried again: a failure is told to the person.</summary>
    public Task HandleAsync(Update update, CancellationToken ct) => TryHandleAsync(update, lastAttempt: true, ct);

    /// <summary>
    /// Handles an update and says whether it worked. A failure with an attempt left is only logged. Its writes carry
    /// keys made from the update's id, so the next attempt does not write them twice.
    /// </summary>
    public async Task<bool> TryHandleAsync(Update update, bool lastAttempt, CancellationToken ct)
    {
        _api.KeyWritesBy(update.UpdateId);
        try
        {
            if (update.CallbackQuery is { } callback) await OnCallbackAsync(callback, ct);
            else if (update.Message is { } message) await OnMessageAsync(message, ct);
            return true;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Never the message text or the user id: the log is not the place
            // for either. The update id is enough to correlate.
            _logger.LogError(ex, "Failed to handle update {UpdateId}", update.UpdateId);

            if (lastAttempt) await ApologiseAsync(update, ct);
            return false;
        }
    }

    /// <summary>Tells the person that their message was not handled.</summary>
    public async Task<bool> ApologiseAsync(Update update, CancellationToken ct)
    {
        if (update.ChatId is { } id)
            await _telegram.SendMessageAsync(id, "Something went wrong on my side. Try again in a moment.", ct: ct);
        return true;
    }

    // ---- Messages ---------------------------------------------------------

    private async Task OnMessageAsync(Message message, CancellationToken ct)
    {
        if (message.From is null || message.From.IsBot) return;

        // Personal nutrition data in a group is a leak with extra steps
        // (docs/TELEGRAM.md). Refused outright, and said out loud so it
        // does not look broken.
        if (message.Chat.Type != "private")
        {
            await _telegram.SendMessageAsync(
                message.Chat.Id,
                "I only work in a direct message - your food log is not a group activity.",
                ct: ct);
            return;
        }

        var text = (message.Text ?? message.Caption ?? string.Empty).Trim();

        if (text.StartsWith("/start", StringComparison.OrdinalIgnoreCase))
        {
            await OnStartAsync(message, text, ct);
            return;
        }

        var user = await _api.ResolveAsync(message.From.Id, ct);
        if (user is null)
        {
            await SendSignInPromptAsync(message.Chat.Id, ct);
            return;
        }

        // Telegram is a Pro feature. A lapsed account keeps its link and can
        // still disconnect; everything else points at the upgrade.
        if (!user.IsPro && !IsAlwaysAllowed(text))
        {
            await SendUpgradePromptAsync(message.Chat.Id, ct);
            return;
        }

        if (message.Photo is { Count: > 0 })
        {
            await OnPhotoAsync(message, user, ct);
            return;
        }

        if (text.StartsWith('/'))
        {
            await OnCommandAsync(message.Chat.Id, message.From.Id, user, text, ct);
            return;
        }

        if (text.Length == 0) return;

        await OnChatAsync(message.Chat.Id, user, text, ct);
    }

    /// <summary>
    /// The only thing an unlinked chat can do. A bare /start is somebody who
    /// found the bot before the app, so it points them at the web rather than
    /// inventing a sign-up flow in a chat window.
    /// </summary>
    private async Task OnStartAsync(Message message, string text, CancellationToken ct)
    {
        var code = text.Length > "/start".Length ? text["/start".Length..].Trim() : string.Empty;
        var from = message.From!;

        if (code.Length == 0)
        {
            var existing = await _api.ResolveAsync(from.Id, ct);

            if (existing is not null)
            {
                await _telegram.SendMessageAsync(
                    message.Chat.Id, Greeting(existing.Name), MiniAppKeyboard("Open Mizan"), ct);
                return;
            }

            await SendSignInPromptAsync(message.Chat.Id, ct);
            return;
        }

        var outcome = await _api.LinkAsync(code, from.Id, from.Username, ct);

        if (!outcome.Linked)
        {
            await _telegram.SendMessageAsync(
                message.Chat.Id,
                $"{Escape(outcome.Problem ?? "That link did not work.")}\n\n"
                + $"Get a fresh one at {SettingsUrl()} - they last five minutes.",
                ct: ct);
            return;
        }

        await _telegram.SendMessageAsync(message.Chat.Id, Greeting(outcome.Name), MiniAppKeyboard("Open Mizan"), ct);
    }

    private async Task OnCommandAsync(
        long chatId, long telegramUserId, ResolvedUser user, string text, CancellationToken ct)
    {
        // "/recipe" takes its argument on the lines below, so any whitespace ends the command.
        var space = text.IndexOfAny([' ', '\n', '\r', '\t']);
        var command = (space < 0 ? text : text[..space]).ToLowerInvariant();
        var argument = space < 0 ? string.Empty : text[(space + 1)..].Trim();

        // A command sent to a group-aware bot arrives as /today@mizanbot.
        var at = command.IndexOf('@');
        if (at > 0) command = command[..at];

        switch (command)
        {
            case "/today":
                await OnTodayAsync(chatId, user, ct);
                return;

            case "/weight":
                await OnWeightAsync(chatId, user, argument, ct);
                return;

            case "/plan":
                await OnPlanAsync(chatId, user, argument, ct);
                return;

            case "/shop":
                await OnShopAsync(chatId, user, page: 0, "The /shop command", ct);
                return;

            case FitCommand:
                await OnFitAsync(chatId, user, prefix: null, "The /fit command", ct);
                return;

            case PlanMeHandler.Command:
                await _planMe.HandleCommandAsync(chatId, user, argument, ct);
                return;

            case "/notifications":
                await OnNotificationsAsync(chatId, user, argument, ct);
                return;

            case RemindHandler.Command:
                await _remind.HandleCommandAsync(chatId, user, argument, ct);
                return;

            case RecipeHandler.Command:
                await _recipe.HandleCommandAsync(chatId, user, argument, ct);
                return;

            case WaterHandler.Command:
                await _water.HandleCommandAsync(chatId, user, argument, ct);
                return;

            case WeekHandler.Command:
                await _week.SendAsync(chatId, user, to: null, ct);
                return;

            case FoldHandler.Command:
                await _fold.ListAsync(chatId, user, ct);
                return;

            case WorkoutHandler.Command:
                await _workout.HandleCommandAsync(chatId, user, ct);
                return;

            case RemindHandler.ListCommand:
                await _remind.HandleListAsync(chatId, user, ct);
                return;

            case "/unlink":
                await _api.UnlinkAsync(telegramUserId, ct);
                await _telegram.SendMessageAsync(
                    chatId,
                    $"Disconnected. Your log is untouched - reconnect any time at {SettingsUrl()}.",
                    ct: ct);
                return;

            case "/help":
                await _telegram.SendMessageAsync(chatId, HelpText(), MiniAppKeyboard("Open Mizan"), ct);
                return;

            default:
                // Not a command: the assistant gets it. Somebody typing
                // "/protein target?" meant a question, not a syntax error.
                await OnChatAsync(chatId, user, text, ct);
                return;
        }
    }

    // ---- The assistant ----------------------------------------------------

    /// <summary>
    /// Same threads as the website, so a conversation started here continues in
    /// the browser. The API says which thread is current (none after a quiet gap,
    /// so the message starts a new one) and whether a step such as a /remind
    /// question is waiting; that step goes with the words as app context
    /// (docs/AI.md#app-context).
    /// </summary>
    private async Task OnChatAsync(long chatId, ResolvedUser user, string text, CancellationToken ct)
    {
        await _telegram.SendTypingAsync(chatId, ct);

        var conversation = await _api.GetAsAsync<AiConversationDto>(user.UserId, "api/Ai/conversation", ct);

        var result = await _api.SendForResultAsync<AiChatTurnDto>(
            user.UserId, HttpMethod.Post, "api/Ai/chat",
            new AiChatRequest(conversation?.ThreadId, text, conversation?.PendingContext), ct);

        if (result is { Ok: true, Value: { Reply.Content: { Length: > 0 } reply } turn })
        {
            // The model answers in markdown, same as it does on the website.
            // Escaping it raw showed people literal asterisks.
            await _telegram.SendMessageAsync(
                chatId,
                TelegramMarkdown.ToHtml(reply) + PerformedLines(turn.Performed) + SourceLines(turn.Sources) + ConsentLine(turn.ConsentRequired),
                ct: ct);
            await _week.SendCardsAsync(chatId, user, turn.Cards, ct);
            return;
        }

        await _telegram.SendMessageAsync(chatId, Escape(ExplainFailure(result)), ct: ct);
    }

    /// <summary>
    /// What the turn did to the log, one line each. The website shows these as
    /// chips; here they ride under the reply, so "make me a shopping list"
    /// ends with proof it happened rather than a sentence claiming it did.
    /// </summary>
    internal static string PerformedLines(IReadOnlyList<AiToolInvocation>? performed)
    {
        if (performed is not { Count: > 0 }) return string.Empty;

        // A failed call has no summary, only its reason, and a model that
        // retries the same call would otherwise print the same line twice.
        var lines = performed
            .Select(action =>
            {
                var parts = new[] { action.Summary, action.Succeeded ? null : action.Error }
                    .Where(part => !string.IsNullOrWhiteSpace(part));
                return (action.Succeeded ? "✓ " : "✗ ") + Escape(string.Join(": ", parts));
            })
            .Distinct();

        return "\n\n" + string.Join('\n', lines);
    }

    /// <summary>The pages the reply rests on, one link each.</summary>
    internal static string SourceLines(IReadOnlyList<AiSourceDto>? sources) => sources is not { Count: > 0 }
        ? string.Empty
        : "\n\n" + string.Join('\n', sources.Select(s =>
            $"Source: <a href=\"{Escape(s.Url)}\">{Escape(s.Title)}</a>, {Escape(s.Publisher)}, {s.Year}"));

    /// <summary>
    /// A tool call the person's consent refused (<c>ai_consent_required</c>), as one line with the
    /// settings link. The reply above already says why in the model's words; this says where.
    /// </summary>
    internal string ConsentLine(IReadOnlyList<AiConsentRequirement>? required)
    {
        if (required is not { Count: > 0 }) return string.Empty;

        var wanted = string.Join(" and ", required.Select(r =>
            (r.Access == "write" ? "record " : "see ") + r.Axis switch
            {
                "training" => "your workouts",
                "body" => "your body measurements",
                _ => "your meals and meal plans",
            }));
        var url = $"{_options.PublicUrl.TrimEnd('/')}/profile/settings#assistant";
        return $"\n\nTo let the assistant {Escape(wanted)}, allow it at {Escape(url)}";
    }

    // ---- Logging ----------------------------------------------------------

    private async Task OnPhotoAsync(Message message, ResolvedUser user, CancellationToken ct)
    {
        // Telegram sends every size it made; the last is the largest.
        var photo = message.Photo!.MaxBy(p => p.Width * p.Height)!;

        await _telegram.SendTypingAsync(message.Chat.Id, ct);

        var bytes = await _telegram.DownloadAsync(photo.FileId, PhotoLimits.MaxBytes, ct);
        if (bytes is null)
        {
            await _telegram.SendMessageAsync(
                message.Chat.Id, "I could not read that photo. Try sending it again.", ct: ct);
            return;
        }

        var result = await _api.PostImageAsAsync<FoodAnalysisResult>(
            user.UserId, "api/Nutrition/ai/analyze-image", "image", bytes, "meal.jpg", ct);

        if (!result.Ok || result.Value is null)
        {
            await _telegram.SendMessageAsync(message.Chat.Id, Escape(ExplainFailure(result)), ct: ct);
            return;
        }

        var analysis = result.Value;
        if (analysis.Foods.Count == 0)
        {
            await _telegram.SendMessageAsync(
                message.Chat.Id, "I could not tell what that was. Try describing it instead.", ct: ct);
            return;
        }

        // A proposal, never a silent write - same rule as everywhere else.
        var photoUrl = PhotoCard.PhotoUrl(analysis);
        await _telegram.SendMessageAsync(
            message.Chat.Id,
            AnalysisCard(analysis) + (photoUrl is null ? string.Empty : "\n\n" + PhotoCard.PhotoLine(photoUrl)),
            ConfirmKeyboard(analysis),
            ct);
    }

    private async Task OnTodayAsync(long chatId, ResolvedUser user, CancellationToken ct)
    {
        var day = await _api.GetAsAsync<DailyNutritionTotals>(user.UserId, "api/Nutrition/daily", ct);

        if (day is null)
        {
            await _telegram.SendMessageAsync(chatId, "I could not read today's totals.", ct: ct);
            return;
        }

        // The words are the domain's; only the bold is ours.
        var text = new StringBuilder().Line("<b>Today</b>");
        foreach (var amount in NutritionText.Daily(
            day.TotalCalories, day.TotalProtein, day.TotalCarbs, day.TotalFat,
            day.TargetCalories, day.TargetProtein, day.TargetCarbs, day.TargetFat))
        {
            text.Line(NutritionText.Describe(amount, actual => $"<b>{actual}</b>"));
        }
        if (await _api.GetAsAsync<HydrationDayDto>(user.UserId, "api/Hydration", ct) is { } water)
            text.Line($"Water: <b>{Hydration.Text(water.TotalMl, water.TargetMl)}</b>");

        await _telegram.SendMessageAsync(chatId, text.ToString(), ct: ct);
        await _context.ReportAsync(user, ChatContext.Showed("The /today command", text.ToString()), ct);
    }

    private async Task OnWeightAsync(long chatId, ResolvedUser user, string argument, CancellationToken ct)
    {
        if (!decimal.TryParse(argument.Replace("kg", "", StringComparison.OrdinalIgnoreCase).Trim(),
                NumberStyles.Number, CultureInfo.InvariantCulture, out var kg) || kg is <= 0 or > 500)
        {
            await _telegram.SendMessageAsync(chatId, "Send it as <code>/weight 82.4</code>.", ct: ct);
            return;
        }

        var result = await _api.LogMeasurementAsync(
            user.UserId,
            new LogMeasurementRequest(null, kg, null, null, null, null, null, null, null, null, null, null),
            ct);

        var reply = result.Ok ? $"Logged {kg.ToString("0.#", CultureInfo.InvariantCulture)} kg." : ExplainFailure(result);
        await _telegram.SendMessageAsync(chatId, Escape(reply), ct: ct);
        await _context.ReportAsync(
            user,
            result.Ok ? $"The /weight command logged a body weight of {kg.ToString("0.#", CultureInfo.InvariantCulture)} kg for today." : $"The /weight command was refused: {reply}",
            ct);
    }

    // ---- Notifications ----------------------------------------------------

    /// <summary>
    /// Whether the app's notifications come to this chat, and which kinds. Bare, it lists each kind
    /// with a button that turns Telegram on or off for it, under the switch for the whole chat;
    /// <c>on</c> and <c>off</c> set that switch, and <c>&lt;kind&gt; on|off</c> one kind. The switch is
    /// <c>/api/Users/me</c> and the kinds are <c>/api/Notifications/preferences</c>, the same the
    /// settings page uses, so the API decides and the bot only reports.
    /// </summary>
    private async Task OnNotificationsAsync(long chatId, ResolvedUser user, string argument, CancellationToken ct)
    {
        var words = argument.ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        switch (words)
        {
            case ["on"]:
                await SetNotificationsAsync(chatId, user, on: true, ct);
                return;
            case ["off"]:
                await SetNotificationsAsync(chatId, user, on: false, ct);
                return;
            case [var kind, "on" or "off"]:
                await SetKindAsync(chatId, user, kind, words[1] == "on", ct);
                return;
            case []:
                break;
            default:
                await _telegram.SendMessageAsync(
                    chatId,
                    "Send <code>/notifications on</code> or <code>/notifications off</code> for this chat, or a kind and on or off, such as <code>/notifications achievements off</code>.",
                    ct: ct);
                return;
        }

        await ShowNotificationsAsync(chatId, user, ct);
    }

    private async Task ShowNotificationsAsync(long chatId, ResolvedUser user, CancellationToken ct)
    {
        var prefs = await _api.SendForResultAsync<NotificationPreferencesDto>(user.UserId, HttpMethod.Get, "api/Notifications/preferences", null, ct);
        if (prefs is not { Ok: true, Value: { } settings })
        {
            await _telegram.SendMessageAsync(chatId, Escape(ExplainFailure(prefs)), ct: ct);
            return;
        }

        var (text, keyboard) = NotificationSettingsCard(settings);
        await _telegram.SendMessageAsync(chatId, text, keyboard, ct);
    }

    /// <summary>The settings as a message: the chat-wide switch, then each kind and whether it comes here.</summary>
    internal static (string Text, InlineKeyboardMarkup Keyboard) NotificationSettingsCard(NotificationPreferencesDto settings)
    {
        var lines = new List<string>
        {
            settings.TelegramEnabled
                ? "Notifications are <b>on</b> in this chat. Choose which kinds come here:"
                : "Notifications are <b>off</b> in this chat: they stay in the app. Turn them on, then choose which kinds come here.",
            "",
        };
        lines.AddRange(settings.Kinds.Select(k => $"{Escape(k.Label)}: <b>{(k.Telegram ? "on" : "off")}</b>"));

        var buttons = new List<InlineKeyboardButton>
        {
            settings.TelegramEnabled
                ? InlineKeyboardButton.Callback("Turn off in this chat", "nt:off")
                : InlineKeyboardButton.Callback("Turn on in this chat", "nt:on"),
        };
        buttons.AddRange(settings.Kinds.Select(k => InlineKeyboardButton.Callback(
            k.Telegram ? $"{k.Label}: turn off" : $"{k.Label}: turn on",
            $"nk:{k.Kind}:{(k.Telegram ? "off" : "on")}")));

        return (string.Join('\n', lines), InlineKeyboardMarkup.Column(buttons.ToArray()));
    }

    private async Task OptOutOfMarketingAsync(long chatId, ResolvedUser user, CancellationToken ct)
    {
        var result = await _api.SendForResultAsync<NotificationPreferencesDto>(
            user.UserId,
            HttpMethod.Put,
            "api/Notifications/preferences",
            new UpdateNotificationPreferencesRequest([new NotificationKindPreferenceUpdate("marketing", false, false, false, false)]),
            ct);

        var reply = result.Ok
            ? "News and offers are off, here, in the app, on your phone and by email. Turn them back on in Settings, Notifications."
            : ExplainFailure(result);
        await _telegram.SendMessageAsync(chatId, Escape(reply), ct: ct);
        await _context.ReportAsync(
            user,
            result.Ok
                ? "The person pressed the opt-out button on a Telegram message: news and offers are now off on every channel."
                : $"The person pressed the news and offers opt-out button in Telegram and it was refused: {reply}",
            ct);
    }

    private async Task SetNotificationsAsync(long chatId, ResolvedUser user, bool on, CancellationToken ct)
    {
        var result = await _api.SendForResultAsync<object>(
            user.UserId, HttpMethod.Put, "api/Users/me", new UpdateUserRequest(null, null, NotifyByTelegram: on), ct);

        var reply = !result.Ok ? Escape(ExplainFailure(result))
            : on ? "Notifications are on. You will get them here as well as in the app. <b>/notifications</b> chooses which kinds; <b>/notifications off</b> stops them."
            : "Notifications are off. They stay in the app. <b>/notifications on</b> brings them back.";
        await _telegram.SendMessageAsync(chatId, reply, ct: ct);
        await _context.ReportAsync(
            user,
            result.Ok
                ? $"In Telegram the person turned notifications in this chat {(on ? "on" : "off")}."
                : $"In Telegram the person tried to turn notifications in this chat {(on ? "on" : "off")} and it was refused: {ChatContext.Plain(reply)}",
            ct);
    }

    private async Task SetKindAsync(long chatId, ResolvedUser user, string kind, bool on, CancellationToken ct)
    {
        var result = await _api.SendForResultAsync<NotificationPreferencesDto>(
            user.UserId,
            HttpMethod.Put,
            "api/Notifications/preferences",
            new UpdateNotificationPreferencesRequest([new NotificationKindPreferenceUpdate(kind, Telegram: on)]),
            ct);
        if (result is not { Ok: true, Value: { } settings })
        {
            var reason = ExplainFailure(result);
            await _telegram.SendMessageAsync(chatId, Escape(reason), ct: ct);
            await _context.ReportAsync(user, $"In Telegram the person tried to turn Telegram notifications for \"{kind}\" {(on ? "on" : "off")} and it was refused: {reason}", ct);
            return;
        }

        var label = settings.Kinds.FirstOrDefault(k => k.Kind == kind)?.Label ?? kind;
        var (text, keyboard) = NotificationSettingsCard(settings);
        await _telegram.SendMessageAsync(
            chatId,
            $"{Escape(label)} {(on ? "now come here" : "no longer come here")}.\n\n{text}",
            keyboard,
            ct);
        await _context.ReportAsync(user, $"In Telegram the person turned Telegram notifications for {label} {(on ? "on" : "off")}.", ct);
    }

    // ---- Inline keyboards -------------------------------------------------

    private async Task OnCallbackAsync(CallbackQuery callback, CancellationToken ct)
    {
        await _telegram.AnswerCallbackAsync(callback.Id, ct: ct);

        if (callback.From is null || callback.Message is null) return;

        var chatId = callback.Message.Chat.Id;
        // The shopping card is edited in place; every other card loses its keyboard once pressed.
        var shoppingCard = callback.Data is { } pressed
            && (pressed.StartsWith("sh:", StringComparison.Ordinal) || pressed.StartsWith("sp:", StringComparison.Ordinal));
        if (!shoppingCard) await _telegram.ClearKeyboardAsync(chatId, callback.Message.MessageId, ct);

        var user = await _api.ResolveAsync(callback.From.Id, ct);
        if (user is null)
        {
            await SendSignInPromptAsync(chatId, ct);
            return;
        }

        var data = callback.Data ?? string.Empty;

        // Opting out of news and offers works on any plan: nobody needs Pro to stop marketing.
        if (data == TelegramMarketingCallbacks.OptOut)
        {
            await OptOutOfMarketingAsync(chatId, user, ct);
            return;
        }

        if (!user.IsPro)
        {
            await SendUpgradePromptAsync(chatId, ct);
            return;
        }

        var card = callback.Message;

        if (data == PhotoCard.Discard)
        {
            await SendRestOfCardAsync(chatId, card, data, "Discarded. Nothing was logged.", ct);
            await _context.ReportAsync(user, "The person pressed Discard on a meal photo estimate in Telegram: nothing was logged.", ct);
            return;
        }

        if (data == PhotoCard.Done)
        {
            await SendRestOfCardAsync(chatId, card, data, "Done. Nothing else was logged.", ct);
            await _context.ReportAsync(user, "The person pressed That's all on a meal photo estimate in Telegram: nothing else was logged.", ct);
            return;
        }

        if (data == PhotoCard.DeletePhoto)
        {
            await DeletePhotoAsync(chatId, user, card, ct);
            return;
        }

        if (data.StartsWith(PhotoCard.RecipePrefix, StringComparison.Ordinal))
        {
            await LogRecipeMatchAsync(chatId, user, card, data, ct);
            return;
        }

        if (data.StartsWith(PhotoCard.DrinkPrefix, StringComparison.Ordinal))
        {
            await LogDrinkMatchAsync(chatId, user, card, data, ct);
            return;
        }

        if (WaterHandler.IsCallback(data))
        {
            await _water.HandleCallbackAsync(chatId, user, data, ct);
            return;
        }

        if (TelegramFoldCallbacks.TryParse(data, out var badge))
        {
            await _fold.SendAsync(chatId, user, badge, ct);
            return;
        }

        if (data.StartsWith(WeekHandler.Prefix, StringComparison.Ordinal))
        {
            await _week.HandleCallbackAsync(chatId, user, data, ct);
            return;
        }

        if (data.StartsWith(WorkoutHandler.ShowPrefix, StringComparison.Ordinal))
        {
            await _workout.ShowAsync(chatId, user, data, ct);
            return;
        }

        if (data.StartsWith(WorkoutHandler.LogPrefix, StringComparison.Ordinal)
            || data.StartsWith(WorkoutHandler.LogPrivatelyPrefix, StringComparison.Ordinal))
        {
            await _workout.LogAsync(chatId, user, data, ct);
            return;
        }

        if (data.StartsWith(FitPrefix, StringComparison.Ordinal))
        {
            await LogFitRecipeAsync(chatId, user, card, data, ct);
            return;
        }

        // "Split" asks how many people share the meal, then logs one share.
        if (data.StartsWith("split:", StringComparison.Ordinal))
        {
            if (!TryParseTotals(data["split:".Length..], out var whole))
            {
                await _telegram.SendMessageAsync(
                    chatId, "That card is too old to use. Send the photo again.", ct: ct);
                return;
            }

            var carried = PhotoCard.CarriedUnderSplit(card.ReplyMarkup).ToList();
            var link = PhotoCard.LinkIn(card);
            await _telegram.SendMessageAsync(
                chatId,
                "<b>Split this meal</b>\nHow many people are sharing it? I will log your share only."
                + (link is not null && carried.Any(r => r.Any(b => b.CallbackData == PhotoCard.DeletePhoto)) ? "\n\n" + PhotoCard.PhotoLine(link) : string.Empty),
                SplitKeyboard(data["split:".Length..], carried),
                ct);
            return;
        }

        if (data.StartsWith("share:", StringComparison.Ordinal))
        {
            await LogShareAsync(chatId, user, card, data, ct);
            return;
        }

        // The plan and shopping cards. Each button carries one id, because two
        // guids do not fit in 64 bytes; the rest is read back from the API.
        if (data.StartsWith("pe:", StringComparison.Ordinal))
        {
            await LogPlanEntryAsync(chatId, user, data["pe:".Length..], ct);
            return;
        }

        if (data.StartsWith("pd:", StringComparison.Ordinal))
        {
            if (!TryParseDate(data["pd:".Length..], out var day))
            {
                await SendStaleCardAsync(chatId, "/plan", ct);
                return;
            }

            await SendPlanDayAsync(chatId, user, day, prefix: null, "Pressing Tomorrow on the Telegram plan card", ct);
            return;
        }

        if (data.StartsWith("sh:", StringComparison.Ordinal))
        {
            await ToggleShoppingItemAsync(chatId, user, data["sh:".Length..], callback.Message.MessageId, ct);
            return;
        }

        if (data.StartsWith("sp:", StringComparison.Ordinal))
        {
            if (!int.TryParse(data["sp:".Length..], NumberStyles.None, CultureInfo.InvariantCulture, out var page))
            {
                await SendStaleCardAsync(chatId, "/shop", ct);
                return;
            }

            await OnShopAsync(chatId, user, page, "Paging the Telegram shopping card", ct, callback.Message.MessageId);
            return;
        }

        if (data is "nt:on" or "nt:off")
        {
            await SetNotificationsAsync(chatId, user, on: data == "nt:on", ct);
            return;
        }

        if (data.StartsWith("nk:", StringComparison.Ordinal) && data.Split(':') is [_, var kind, "on" or "off"] parts)
        {
            await SetKindAsync(chatId, user, kind, parts[2] == "on", ct);
            return;
        }

        if (RemindHandler.IsCallback(data))
        {
            await _remind.HandleCallbackAsync(chatId, user, data, callback.Message.Text ?? callback.Message.Caption, ct);
            return;
        }

        if (PlanMeHandler.IsCallback(data))
        {
            await _planMe.HandleCallbackAsync(chatId, user, data, ct);
            return;
        }

        if (!data.StartsWith("log:", StringComparison.Ordinal))
        {
            return;
        }

        // The card carries its own numbers, because Telegram gives us 64 bytes
        // of callback data and no server-side state. Re-parsed here rather
        // than cached, so a button pressed an hour later still means what it
        // said - and the API validates it regardless.
        if (!TryParseLog(data, out var request))
        {
            await _telegram.SendMessageAsync(
                chatId, "That card is too old to use. Send the photo again.", ct: ct);
            return;
        }

        var result = await _api.SendForResultAsync<object>(
            user.UserId, HttpMethod.Post, "api/Meals", request, ct);

        var reply = result.Ok ? $"Logged {request.Name}." : ExplainFailure(result);
        if (result.Ok) await SendRestOfCardAsync(chatId, card, data, Escape(reply), ct);
        else await _telegram.SendMessageAsync(chatId, Escape(reply), ct: ct);
        await _context.ReportAsync(
            user,
            result.Ok
                ? $"The person pressed Log it on a meal photo estimate in Telegram: logged {request.Name}, {request.Calories?.ToString("0", CultureInfo.InvariantCulture)} kcal, as a snack."
                : $"The person pressed Log it on a meal photo estimate in Telegram and it was refused: {reply}",
            ct);
    }

    /// <summary>
    /// The photo card's buttons (<see cref="PhotoCard"/>). The totals of the foods that are not recipe matches
    /// ride in the callback data, rounded to whole numbers so they fit inside Telegram's 64-byte limit.
    /// </summary>
    internal static InlineKeyboardMarkup ConfirmKeyboard(FoodAnalysisResult analysis)
    {
        var recipes = PhotoCard.Recipes(analysis);
        // Water has nothing for the meal log; a drink with calories stays in it, and its volume has a button of its own.
        var rest = analysis.Foods.Where(f => !recipes.Contains(f) && !f.HydrationOnly).ToList();
        string? restData = null;

        if (rest.Count > 0)
        {
            // Beside a recipe only the other foods are logged this way; alone, the analysis's own total.
            var calories = recipes.Count == 0 ? analysis.TotalCalories : rest.Sum(f => f.Calories);
            var numbers = $"{Math.Round(calories)}|{Math.Round(rest.Sum(f => f.Protein))}|{Math.Round(rest.Sum(f => f.Carbs))}|{Math.Round(rest.Sum(f => f.Fat))}|";

            // The longest button is "share:5|" plus this, and Telegram refuses the whole message over 64 bytes. The
            // name is cut by bytes, not characters, so a name in another script cannot push a button over the limit.
            var name = TruncateUtf8(string.Join(", ", rest.Select(f => f.Name)).Replace('|', '/'), 64 - "share:5|".Length - numbers.Length);
            restData = numbers + name;
        }

        return PhotoCard.Keyboard(analysis, restData, PhotoCard.PhotoUrl(analysis) is not null);
    }

    /// <summary>People to choose from when a meal is shared. Larger groups can log it by hand on the website.</summary>
    internal static readonly int[] SplitChoices = [2, 3, 4, 5];

    /// <summary>
    /// The count picker. Each button carries the whole meal's totals and the number of people, so one tap logs
    /// one share and the bot needs no state. "Log it all" is there because a tap on Split can be a mistake.
    /// </summary>
    internal static InlineKeyboardMarkup SplitKeyboard(string totals, IEnumerable<IReadOnlyList<InlineKeyboardButton>>? carried = null) => new()
    {
        InlineKeyboard =
        [
            SplitChoices.Select(n => InlineKeyboardButton.Callback(n.ToString(CultureInfo.InvariantCulture), $"share:{n}|{totals}")).ToList(),
            [InlineKeyboardButton.Callback("Log it all", "log:" + totals), InlineKeyboardButton.Callback("Discard", PhotoCard.Discard)],
            .. carried ?? [],
        ],
    };

    /// <summary>A drink on the photo card: its volume goes to the hydration log. Its nutrition, if any, is the meal's.</summary>
    private async Task LogDrinkMatchAsync(long chatId, ResolvedUser user, Message card, string data, CancellationToken ct)
    {
        if (!PhotoCard.TryParseDrink(data, out var volume, out var name))
        {
            await _telegram.SendMessageAsync(chatId, "That card is too old to use. Send the photo again.", ct: ct);
            return;
        }

        var (reply, drink) = await _water.SaveAsync(user, volume, name, ct);
        if (drink is not null) await SendRestOfCardAsync(chatId, card, data, Escape(reply), ct);
        else await _telegram.SendMessageAsync(chatId, Escape(reply), ct: ct);
        await _context.ReportAsync(user, $"The person pressed a drink on a meal photo estimate in Telegram. {reply}", ct);
    }

    private async Task LogShareAsync(long chatId, ResolvedUser user, Message card, string pressed, CancellationToken ct)
    {
        var data = pressed["share:".Length..];
        var bar = data.IndexOf('|');
        if (bar < 1
            || !int.TryParse(data[..bar], NumberStyles.None, CultureInfo.InvariantCulture, out var people)
            || !SplitChoices.Contains(people)
            || !TryParseTotals(data[(bar + 1)..], out var whole))
        {
            await _telegram.SendMessageAsync(
                chatId, "That card is too old to use. Send the photo again.", ct: ct);
            return;
        }

        // The whole meal goes over the wire with the head count; the API divides
        // and labels the share, so this number means the same thing everywhere.
        var result = await _api.SendForResultAsync<object>(
            user.UserId, HttpMethod.Post, "api/Meals", whole with { SharedBetween = people }, ct);

        var reply = result.Ok ? $"Logged your 1/{people} share of {whole.Name}." : ExplainFailure(result);
        if (result.Ok) await SendRestOfCardAsync(chatId, card, pressed, Escape(reply), ct);
        else await _telegram.SendMessageAsync(chatId, Escape(reply), ct: ct);
        await _context.ReportAsync(
            user,
            result.Ok
                ? $"The person split a meal photo estimate in Telegram between {people} people: logged their 1/{people} share of {whole.Name}."
                : $"The person split a meal photo estimate in Telegram and it was refused: {reply}",
            ct);
    }

    /// <summary>
    /// The reply to a photo card's button, with what the card still offers under it (<see cref="PhotoCard.Remaining"/>)
    /// and, while Delete the photo is among it, the line that carries the photo's address.
    /// </summary>
    private async Task SendRestOfCardAsync(long chatId, Message card, string pressed, string html, CancellationToken ct)
    {
        var rest = PhotoCard.Remaining(card.ReplyMarkup, pressed);
        var link = PhotoCard.LinkIn(card);
        if (link is null && PhotoCard.HasDelete(rest)) rest = PhotoCard.Remaining(rest, PhotoCard.DeletePhoto);

        var text = html;
        if (rest is not null && rest.InlineKeyboard.SelectMany(r => r).Any(b => b.CallbackData is PhotoCard.Discard or PhotoCard.Done))
        {
            text += "\n\nThe rest of the estimate is below.";
        }
        if (link is not null && PhotoCard.HasDelete(rest)) text += "\n\n" + PhotoCard.PhotoLine(link);

        await _telegram.SendMessageAsync(chatId, text, rest, ct);
    }

    /// <summary>
    /// Delete the photo: the card's link is the photo's address, and the API deletes it with the same command as
    /// <c>DELETE /api/Nutrition/ai/photo</c> on the web, so only its owner can, and only once.
    /// </summary>
    private async Task DeletePhotoAsync(long chatId, ResolvedUser user, Message card, CancellationToken ct)
    {
        var link = PhotoCard.LinkIn(card);
        if (link is null)
        {
            await _telegram.SendMessageAsync(chatId, "That card is too old to use.", ct: ct);
            return;
        }

        var result = await _api.SendForResultAsync<object>(
            user.UserId, HttpMethod.Delete, $"api/Nutrition/ai/photo?imageUrl={Uri.EscapeDataString(link)}", null, ct);

        var gone = result.Status == HttpStatusCode.NotFound;
        var reply = result.Ok ? "Photo deleted." : gone ? "That photo is already gone." : ExplainFailure(result);
        if (result.Ok || gone) await SendRestOfCardAsync(chatId, card, PhotoCard.DeletePhoto, Escape(reply), ct);
        else await _telegram.SendMessageAsync(chatId, Escape(reply), ct: ct);

        await _context.ReportAsync(
            user,
            result.Ok
                ? "The person deleted the photo of a meal photo estimate in Telegram."
                : $"The person tried to delete the photo of a meal photo estimate in Telegram: {reply}",
            ct);
    }

    /// <summary>
    /// A food the API matched to one of the person's recipes, logged as that recipe at the servings it proposed,
    /// so the diary gets the recipe's own rows and nutrition rather than an estimate.
    /// </summary>
    private async Task LogRecipeMatchAsync(long chatId, ResolvedUser user, Message card, string data, CancellationToken ct)
    {
        if (!PhotoCard.TryParseRecipe(data[PhotoCard.RecipePrefix.Length..], out var recipeId, out var servings))
        {
            await _telegram.SendMessageAsync(chatId, "That card is too old to use. Send the photo again.", ct: ct);
            return;
        }

        var result = await _api.SendForResultAsync<object>(
            user.UserId, HttpMethod.Post, "api/Meals", new LogMealRequest { RecipeId = recipeId, Servings = servings, MealType = "SNACK" }, ct);

        var what = ButtonLabel(card, data, "the recipe");
        var reply = result.Ok ? $"Logged {what}." : ExplainFailure(result);
        if (result.Ok) await SendRestOfCardAsync(chatId, card, data, Escape(reply), ct);
        else await _telegram.SendMessageAsync(chatId, Escape(reply), ct: ct);
        await _context.ReportAsync(
            user,
            result.Ok
                ? $"The person logged {what} from a meal photo estimate in Telegram, as their recipe, as a snack."
                : $"The person tried to log {what} from a meal photo estimate in Telegram and it was refused: {reply}",
            ct);
    }

    /// <summary>"Doro wat, 1.5 servings" from the pressed "Log ..." button, so the reply names what was logged.</summary>
    private static string ButtonLabel(Message card, string data, string fallback)
    {
        var text = card.ReplyMarkup?.InlineKeyboard.SelectMany(r => r).FirstOrDefault(b => b.CallbackData == data)?.Text;
        return text is { Length: > 4 } && text.StartsWith("Log ", StringComparison.Ordinal) ? text[4..] : fallback;
    }

    // ---- Recipes that fit -------------------------------------------------

    internal const string FitCommand = "/fit";
    internal const string FitPrefix = "fr:";

    /// <summary>
    /// /fit: the saved recipes ranked by how well a serving fits what is left today, as
    /// <c>GET /api/Recipes/fit</c> ranks them (RecipeFit in Domain), with a Log button each.
    /// </summary>
    private async Task OnFitAsync(long chatId, ResolvedUser user, string? prefix, string source, CancellationToken ct)
    {
        var result = await _api.SendForResultAsync<RecipeFitResult>(user.UserId, HttpMethod.Get, "api/Recipes/fit?count=5", null, ct);
        if (result is not { Ok: true, Value: { } fit })
        {
            await _telegram.SendMessageAsync(chatId, (prefix ?? string.Empty) + Escape(ExplainFailure(result)), ct: ct);
            return;
        }

        var card = (prefix ?? string.Empty) + FitCard(fit);
        await _telegram.SendMessageAsync(chatId, card, FitKeyboard(fit), ct);
        await _context.ReportAsync(user, ChatContext.Showed(source, card), ct);
    }

    /// <summary>What is left, then each recipe in the API's order with one serving and what it would leave.</summary>
    internal static string FitCard(RecipeFitResult fit)
    {
        var text = new StringBuilder("<b>Recipes that fit what is left today</b>").Line();

        var left = new[]
        {
            Amount(fit.CaloriesLeft, "kcal"), Amount(fit.ProteinLeft, "g protein"),
            Amount(fit.CarbsLeft, "g carbs"), Amount(fit.FatLeft, "g fat"),
        }.Where(part => part is not null).ToList();
        if (left.Count > 0) text.Append("Left: ").Line(string.Join(", ", left));

        if (fit.Recipes.Count == 0)
        {
            text.Line().Line(Escape(fit.Note ?? "There is nothing to rank yet."));
            return text.ToString();
        }

        text.Line();
        foreach (var recipe in fit.Recipes)
        {
            text.Append(recipe.Rank.ToString(CultureInfo.InvariantCulture)).Append(". <b>").Append(Escape(recipe.Title)).Append("</b>: ")
                .Append(recipe.Calories.ToString("0", CultureInfo.InvariantCulture)).Append(" kcal, ")
                .Append(recipe.Protein.ToString("0", CultureInfo.InvariantCulture)).Append(" g protein a serving");
            if (Amount(recipe.CaloriesLeftAfter, "kcal") is { } after) text.Append("; leaves ").Append(after);
            text.Line();
        }

        return text.ToString();
    }

    /// <summary>"640 kcal", or "120 kcal over" for a figure the API reports below zero.</summary>
    private static string? Amount(decimal? value, string unit) => value switch
    {
        null => null,
        < 0 => $"{(-value.Value).ToString("0", CultureInfo.InvariantCulture)} {unit} over",
        _ => $"{value.Value.ToString("0", CultureInfo.InvariantCulture)} {unit}",
    };

    internal static InlineKeyboardMarkup? FitKeyboard(RecipeFitResult fit) =>
        fit.Recipes.Count == 0
            ? null
            : InlineKeyboardMarkup.Column(fit.Recipes
                .Select(r => InlineKeyboardButton.Callback(PhotoCard.RecipeLabel(r.Title, 1), $"{FitPrefix}{r.RecipeId:N}"))
                .ToArray());

    /// <summary>One serving of a ranked recipe, then the ranking again, since what is left has changed.</summary>
    private async Task LogFitRecipeAsync(long chatId, ResolvedUser user, Message card, string data, CancellationToken ct)
    {
        if (!Guid.TryParseExact(data[FitPrefix.Length..], "N", out var recipeId))
        {
            await SendStaleCardAsync(chatId, FitCommand, ct);
            return;
        }

        var result = await _api.SendForResultAsync<object>(
            user.UserId, HttpMethod.Post, "api/Meals", new LogMealRequest { RecipeId = recipeId, Servings = 1, MealType = "SNACK" }, ct);
        if (!result.Ok)
        {
            await _telegram.SendMessageAsync(chatId, Escape(ExplainFailure(result)), ct: ct);
            return;
        }

        await OnFitAsync(chatId, user, $"Logged {Escape(ButtonLabel(card, data, "one serving"))}.\n\n", "Pressing Log on the Telegram /fit card", ct);
    }

    /// <summary>The longest prefix of the text that fits in the given number of UTF-8 bytes, never cutting a character.</summary>
    internal static string TruncateUtf8(string value, int maxBytes)
    {
        if (maxBytes <= 0) return string.Empty;
        if (Encoding.UTF8.GetByteCount(value) <= maxBytes) return value;

        var builder = new StringBuilder();
        var used = 0;
        foreach (var rune in value.EnumerateRunes())
        {
            var size = rune.Utf8SequenceLength;
            if (used + size > maxBytes) break;
            builder.Append(rune.ToString());
            used += size;
        }

        return builder.ToString();
    }

    private static bool TryParseTotals(string data, out LogMealRequest request) =>
        TryParseLog("log:" + data, out request);

    /// <summary>The card's numbers back into the shared wire record: a whole meal, logged as one snack.</summary>
    internal static bool TryParseLog(string data, out LogMealRequest request)
    {
        request = default!;

        var parts = data["log:".Length..].Split('|');
        if (parts.Length != 5) return false;

        if (!decimal.TryParse(parts[0], CultureInfo.InvariantCulture, out var calories)) return false;
        if (!decimal.TryParse(parts[1], CultureInfo.InvariantCulture, out var protein)) return false;
        if (!decimal.TryParse(parts[2], CultureInfo.InvariantCulture, out var carbs)) return false;
        if (!decimal.TryParse(parts[3], CultureInfo.InvariantCulture, out var fat)) return false;

        request = new LogMealRequest
        {
            Name = parts[4].Length == 0 ? "Meal" : parts[4],
            MealType = "SNACK",
            Servings = 1,
            Calories = calories,
            ProteinGrams = protein,
            CarbsGrams = carbs,
            FatGrams = fat,
        };
        return true;
    }

    // ---- Meal plan --------------------------------------------------------

    /// <summary>
    /// /plan, /plan tomorrow, /plan 2026-10-23. Without a date the API picks the
    /// user's today in their own time zone; the bot never works that out itself.
    /// </summary>
    private async Task OnPlanAsync(long chatId, ResolvedUser user, string argument, CancellationToken ct)
    {
        DateOnly? date = null;

        if (argument.Equals("tomorrow", StringComparison.OrdinalIgnoreCase))
        {
            date = (await TodayAsync(user, ct)).AddDays(1);
        }
        else if (argument.Length > 0)
        {
            if (!TryParseDate(argument, out var parsed))
            {
                await _telegram.SendMessageAsync(
                    chatId,
                    "Send it as <code>/plan</code>, <code>/plan tomorrow</code> or <code>/plan 2026-10-23</code>.",
                    ct: ct);
                return;
            }

            date = parsed;
        }

        await SendPlanDayAsync(chatId, user, date, prefix: null, "The /plan command", ct);
    }

    private async Task SendPlanDayAsync(
        long chatId, ResolvedUser user, DateOnly? date, string? prefix, string source, CancellationToken ct)
    {
        var result = await GetPlanDayAsync(user, date, ct);

        if (result.Status == HttpStatusCode.NotFound)
        {
            var none = (prefix ?? string.Empty)
                + $"No active plan covers {(date is { } d ? Escape(DayLabel(d)) : "today")}. "
                + $"Set one up at {_options.PublicUrl.TrimEnd('/')}/meal-plan.";
            await _telegram.SendMessageAsync(chatId, none, ct: ct);
            await _context.ReportAsync(user, ChatContext.Showed(source, none), ct);
            return;
        }

        if (!result.Ok || result.Value is null)
        {
            var failed = (prefix ?? string.Empty) + Escape(ExplainFailure(result));
            await _telegram.SendMessageAsync(chatId, failed, ct: ct);
            await _context.ReportAsync(user, ChatContext.Showed(source, failed), ct);
            return;
        }

        var card = (prefix ?? string.Empty) + PlanDayCard(result.Value);
        await _telegram.SendMessageAsync(
            chatId,
            card,
            PlanDayKeyboard(result.Value, MiniAppLink($"{MiniAppPages.Plan}?plan={MiniAppPages.Key(result.Value.PlanSlug, result.Value.PlanId)}&day={result.Value.Date:yyyy-MM-dd}")),
            ct);
        await _context.ReportAsync(user, ChatContext.Showed(source, card), ct);
    }

    private Task<ApiResult<PlanDayViewDto>> GetPlanDayAsync(ResolvedUser user, DateOnly? date, CancellationToken ct) =>
        _api.SendForResultAsync<PlanDayViewDto>(
            user.UserId,
            HttpMethod.Get,
            date is { } d ? $"api/MealPlans/day?date={d:yyyy-MM-dd}" : "api/MealPlans/day",
            null,
            ct);

    /// <summary>
    /// The user's today, as the API says it: the plan day without a date is dated
    /// in their time zone. Neither the resolve call nor /api/Users/me exposes the
    /// zone to a service caller, so without a plan today UTC is the fallback.
    /// </summary>
    private async Task<DateOnly> TodayAsync(ResolvedUser user, CancellationToken ct)
    {
        var today = await GetPlanDayAsync(user, null, ct);
        return today.Value?.Date ?? DateOnly.FromDateTime(DateTime.UtcNow);
    }

    /// <summary>
    /// A Log button carries the entry id alone. The plan it belongs to is found
    /// again on today's or tomorrow's card, the days a button is sent for; an
    /// older button is refused rather than guessed at.
    /// </summary>
    private async Task LogPlanEntryAsync(long chatId, ResolvedUser user, string id, CancellationToken ct)
    {
        if (!Guid.TryParseExact(id, "D", out var entryId))
        {
            await SendStaleCardAsync(chatId, "/plan", ct);
            return;
        }

        var today = await GetPlanDayAsync(user, null, ct);
        var found = FindEntry(today.Value, entryId);

        if (found is null)
        {
            var tomorrow = (today.Value?.Date ?? DateOnly.FromDateTime(DateTime.UtcNow)).AddDays(1);
            found = FindEntry((await GetPlanDayAsync(user, tomorrow, ct)).Value, entryId);
        }

        if (found is null)
        {
            await SendStaleCardAsync(chatId, "/plan", ct);
            return;
        }

        var (view, entry) = found.Value;

        // An empty body: the API dates and types the diary row from the entry.
        var result = await _api.SendForResultAsync<object>(
            user.UserId, HttpMethod.Post, $"api/MealPlans/{view.PlanId:D}/entries/{entry.Id:D}/log", new { }, ct);

        if (!result.Ok)
        {
            await _telegram.SendMessageAsync(chatId, Escape(ExplainFailure(result)), ct: ct);
            return;
        }

        await SendPlanDayAsync(chatId, user, view.Date, $"Logged {Escape(EntryName(entry))}.\n\n", "Pressing Log on the Telegram plan card", ct);
    }

    private static (PlanDayViewDto View, PlanEntryDto Entry)? FindEntry(PlanDayViewDto? view, Guid entryId)
    {
        var entry = view?.Day.Slots.SelectMany(s => s.Entries).FirstOrDefault(e => e.Id == entryId);
        return view is not null && entry is not null ? (view, entry) : null;
    }

    /// <summary>The day as text: name and date, a block per slot, totals against the rules, then violations and the window.</summary>
    internal static string PlanDayCard(PlanDayViewDto view)
    {
        var text = new StringBuilder();
        var day = view.Day;

        text.Append("<b>").Append(Escape(view.PlanName ?? "Meal plan")).Append("</b> · ").Append(Escape(DayLabel(view.Date)));
        if (day.EntryCount > 0)
        {
            text.Append(" · ").Append(day.LoggedCount).Append(" of ").Append(day.EntryCount).Append(" logged");
        }
        text.Line();

        foreach (var slot in day.Slots.Where(s => s.Entries.Count > 0))
        {
            text.Line().Append("<b>").Append(Escape(SlotLabel(slot.Slot))).Line("</b>");
            foreach (var entry in slot.Entries)
            {
                text.Line(EntryLine(entry));
            }
        }

        if (day.EntryCount == 0)
        {
            text.Line().Line("Nothing is planned for this day.");
        }

        // The words are the domain's; only the bold is ours. The plan's effective
        // targets are shown, because that is what the plan is held to.
        text.Line();
        var targets = view.EffectiveTargets;
        foreach (var amount in NutritionText.Daily(
            day.Totals.Calories, day.Totals.ProteinGrams, day.Totals.CarbsGrams, day.Totals.FatGrams,
            targets.Calories.Value, targets.Protein.Value, targets.MaxCarbs.Value, targets.Fat.Value))
        {
            text.Line(NutritionText.Describe(amount, actual => $"<b>{actual}</b>"));
        }

        if (PlanCostText.Day(view) is { } cost)
        {
            text.Line(Escape(cost));
        }

        if (day.Violations.Count > 0)
        {
            text.Line();
            foreach (var violation in day.Violations)
            {
                text.Append("⚠ ").Line(Escape(violation.Message));
            }
        }

        if (view.Rules is { EatingWindowStart: { } start, EatingWindowEnd: { } end })
        {
            text.Line().Append("Eating window ")
                .Append(start.ToString("HH:mm", CultureInfo.InvariantCulture))
                .Append('–')
                .Line(end.ToString("HH:mm", CultureInfo.InvariantCulture));
        }

        return text.ToString();
    }

    /// <summary>"Oats with milk, 80 g, 300 kcal ✓" - the tick marks an entry already in the diary.</summary>
    internal static string EntryLine(PlanEntryDto entry)
    {
        var parts = new List<string> { Escape(EntryName(entry)) };

        if (entry.Grams is { } grams)
        {
            parts.Add(grams.ToString("0.#", CultureInfo.InvariantCulture) + " g");
        }
        else if (entry.Servings is { } servings)
        {
            parts.Add(servings == 1
                ? "1 serving"
                : servings.ToString("0.#", CultureInfo.InvariantCulture) + " servings");
        }

        if (entry.Nutrition is { } nutrition)
        {
            parts.Add(nutrition.Calories.ToString("0", CultureInfo.InvariantCulture) + " kcal");
        }

        var line = string.Join(", ", parts);
        return entry.Logged ? line + " ✓" : line;
    }

    internal static string EntryName(PlanEntryDto entry) =>
        entry.RecipeTitle ?? entry.FoodName ?? entry.Text ?? "Entry";

    /// <summary>One Log button per entry the API would accept: unlogged, and a recipe or a food.</summary>
    internal static bool CanLog(PlanEntryDto entry) =>
        !entry.Logged && (entry.Kind.ToLowerInvariant() is "recipe" or "food");

    /// <summary>
    /// A Log row per loggable entry, then Tomorrow, then Open when the Mini App is reachable.
    /// Each payload is a prefix and one id: well under 64 bytes. Open carries a URL, not callback data.
    /// </summary>
    internal static object PlanDayKeyboard(PlanDayViewDto view, string? openUrl = null)
    {
        var rows = new List<object[]>();

        foreach (var entry in view.Day.Slots.SelectMany(s => s.Entries).Where(CanLog))
        {
            rows.Add([new { text = "Log " + TruncateUtf8(EntryName(entry), 40), callback_data = $"pe:{entry.Id:D}" }]);
        }

        rows.Add([new { text = "Tomorrow", callback_data = $"pd:{view.Date.AddDays(1):yyyy-MM-dd}" }]);
        if (openUrl is not null) rows.Add([OpenButton(openUrl)]);

        return new { inline_keyboard = rows };
    }

    /// <summary>BREAKFAST, the diary's slot name, shown as Breakfast.</summary>
    private static string SlotLabel(string slot) =>
        slot.Length == 0 ? "Meal" : char.ToUpperInvariant(slot[0]) + slot[1..].ToLowerInvariant();

    private static string DayLabel(DateOnly date) => date.ToString("ddd d MMM", CultureInfo.InvariantCulture);

    private static bool TryParseDate(string value, out DateOnly date) =>
        DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out date);

    // ---- Shopping list ----------------------------------------------------

    /// <summary>Items on one shopping page. Ten rows of buttons is what a phone screen shows without scrolling.</summary>
    internal const int ShopPageSize = 10;

    /// <summary>/shop and the More button: the newest list, one page of what is still to buy.</summary>
    private async Task OnShopAsync(long chatId, ResolvedUser user, int page, string source, CancellationToken ct, long? editMessageId = null)
    {
        var list = await NewestShoppingListAsync(user, ct);

        if (list is null)
        {
            var none = $"You have no shopping list yet. Make one from your plan at {_options.PublicUrl.TrimEnd('/')}/meal-plan.";
            await _telegram.SendMessageAsync(chatId, none, ct: ct);
            await _context.ReportAsync(user, ChatContext.Showed(source, none), ct);
            return;
        }

        var card = ShoppingCard(list, page);
        await ShowShoppingCardAsync(chatId, editMessageId, card, ShoppingKeyboard(list, page, ShoppingListLink(list)), ct);
        await _context.ReportAsync(user, ChatContext.Showed(source, card), ct);
    }

    /// <summary>
    /// A toggle button carries the item id alone, so the page it sat on is worked
    /// out from the item's place among the unticked items before it moves.
    /// </summary>
    private async Task ToggleShoppingItemAsync(long chatId, ResolvedUser user, string id, long messageId, CancellationToken ct)
    {
        if (!Guid.TryParseExact(id, "D", out var itemId))
        {
            await SendStaleCardAsync(chatId, "/shop", ct);
            return;
        }

        var list = await NewestShoppingListAsync(user, ct);
        var index = list is null ? -1 : Unchecked(list).FindIndex(i => i.Id == itemId);

        if (list is null || index < 0)
        {
            await SendStaleCardAsync(chatId, "/shop", ct);
            return;
        }

        var result = await _api.SendForResultAsync<object>(
            user.UserId, HttpMethod.Patch, $"api/ShoppingLists/items/{itemId:D}/toggle",
            new ToggleShoppingListItemRequest(true), ct);

        if (!result.Ok)
        {
            await _telegram.SendMessageAsync(chatId, Escape(ExplainFailure(result)), ct: ct);
            return;
        }

        // Read back rather than ticked locally: the list is the API's, and a
        // household member may have changed it in the meantime.
        var updated = await _api.GetAsAsync<ShoppingListDetailDto>(user.UserId, $"api/ShoppingLists/{list.Id:D}", ct);
        if (updated is null)
        {
            await _telegram.SendMessageAsync(chatId, "Ticked, but I could not read the list back. Send /shop.", ct: ct);
            return;
        }

        var page = index / ShopPageSize;
        var card = ShoppingCard(updated, page);
        await ShowShoppingCardAsync(chatId, messageId, card, ShoppingKeyboard(updated, page, ShoppingListLink(updated)), ct);
        await _context.ReportAsync(user, ChatContext.Showed($"Ticking off {list.Items.First(i => i.Id == itemId).ItemName} on the Telegram shopping card", card), ct);
    }

    /// <summary>The shopping card in place of the one pressed, or a new card when there is none or the edit fails (#232).</summary>
    private async Task ShowShoppingCardAsync(long chatId, long? messageId, string card, object keyboard, CancellationToken ct)
    {
        if (messageId is { } id && await _telegram.TryEditMessageAsync(chatId, id, card, keyboard, ct)) return;
        await _telegram.SendMessageAsync(chatId, card, keyboard, ct);
    }

    /// <summary>The most recently changed list, in full. Null when there is none.</summary>
    private async Task<ShoppingListDetailDto?> NewestShoppingListAsync(ResolvedUser user, CancellationToken ct)
    {
        // The page envelope is the API's own paging record, read as JSON rather
        // than redeclared here; one id is all the bot needs from it.
        var lists = await _api.GetAsAsync<System.Text.Json.JsonElement>(user.UserId, "api/ShoppingLists?pageSize=1", ct);

        if (lists.ValueKind != System.Text.Json.JsonValueKind.Object
            || !lists.TryGetProperty("items", out var items)
            || items.ValueKind != System.Text.Json.JsonValueKind.Array
            || items.GetArrayLength() == 0
            || !items[0].TryGetProperty("id", out var id)
            || !id.TryGetGuid(out var listId))
        {
            return null;
        }

        return await _api.GetAsAsync<ShoppingListDetailDto>(user.UserId, $"api/ShoppingLists/{listId:D}", ct);
    }

    internal static List<ShoppingListItemDto> Unchecked(ShoppingListDetailDto list) =>
        list.Items.Where(i => !i.IsChecked && !i.HaveAtHome).ToList();

    /// <summary>The page's items, with the page number clamped to what is left, so a card pressed after ticking still lands somewhere.</summary>
    internal static (List<ShoppingListItemDto> Shown, int Page, int Left, bool More) ShopPage(ShoppingListDetailDto list, int page)
    {
        var left = Unchecked(list);
        var lastPage = Math.Max(0, (left.Count - 1) / ShopPageSize);
        page = Math.Clamp(page, 0, lastPage);

        return (left.Skip(page * ShopPageSize).Take(ShopPageSize).ToList(), page, left.Count, page < lastPage);
    }

    /// <summary>Unticked items grouped under their prep session, each with its amount, then "N left of M".</summary>
    internal static string ShoppingCard(ShoppingListDetailDto list, int page)
    {
        var (shown, _, left, _) = ShopPage(list, page);
        var text = new StringBuilder("<b>").Append(Escape(list.Name ?? "Shopping list")).Line("</b>");

        if (shown.Count == 0)
        {
            text.Line().Line("Everything is ticked off.");
        }

        string? session = null;
        foreach (var item in shown)
        {
            if (item.PrepSessionTitle is { Length: > 0 } title && title != session)
            {
                text.Line().Append("<b>").Append(Escape(title)).Line("</b>");
            }
            else if (session is not null && item.PrepSessionTitle is null or "")
            {
                text.Line();
            }
            else if (session is null && text.Length > 0 && shown[0] == item)
            {
                text.Line();
            }

            session = item.PrepSessionTitle is { Length: > 0 } ? item.PrepSessionTitle : null;
            text.Append("• ").Append(ItemLine(item)).Line(Escape(PlanCostText.Item(item, list.Currency)));
        }

        text.Line().Append(left).Append(" left of ").Append(list.TotalItems);
        if (PlanCostText.List(list) is { } total)
        {
            text.Line().Append(Escape(total));
        }
        return text.ToString();
    }

    /// <summary>"500 g Teff", "2 cups Rice", or just the name; "needs review" when the generator was unsure.</summary>
    internal static string ItemLine(ShoppingListItemDto item)
    {
        // The API's own words for the amount (kilograms, or pounds in a US region), else the raw figures (#226).
        var amount = item.AmountText is { Length: > 0 } text
            ? Escape(text)
            : item.Grams is { } grams
            ? grams.ToString("0.#", CultureInfo.InvariantCulture) + " g"
            : item.Amount is { } quantity
                ? quantity.ToString("0.##", CultureInfo.InvariantCulture)
                  + (item.Unit is { Length: > 0 } unit ? " " + unit : string.Empty)
                : null;

        var line = amount is null ? Escape(item.ItemName) : amount + " " + Escape(item.ItemName);
        return item.NeedsReview ? line + " (needs review)" : line;
    }

    /// <summary>
    /// One toggle per shown item, then Back and More as the pages allow, then Open when the Mini App
    /// is reachable. More re-resolves the newest list: a list id does not fit beside a page.
    /// </summary>
    internal static object ShoppingKeyboard(ShoppingListDetailDto list, int page, string? openUrl = null)
    {
        var (shown, current, _, more) = ShopPage(list, page);
        var rows = new List<object[]>();

        foreach (var item in shown)
        {
            rows.Add([new { text = "☐ " + TruncateUtf8(item.ItemName, 40), callback_data = $"sh:{item.Id:D}" }]);
        }

        var paging = new List<object>();
        if (current > 0) paging.Add(new { text = "Back", callback_data = $"sp:{current - 1}" });
        if (more) paging.Add(new { text = "More", callback_data = $"sp:{current + 1}" });
        if (paging.Count > 0) rows.Add(paging.ToArray());
        if (openUrl is not null) rows.Add([OpenButton(openUrl)]);

        return new { inline_keyboard = rows };
    }

    private async Task SendStaleCardAsync(long chatId, string command, CancellationToken ct) =>
        await _telegram.SendMessageAsync(
            chatId, $"That card is too old to use. Send <b>{command}</b> for a fresh one.", ct: ct);

    // ---- Text -------------------------------------------------------------

    private async Task SendSignInPromptAsync(long chatId, CancellationToken ct) =>
        await _telegram.SendMessageAsync(
            chatId,
            "This chat is not connected to a Mizan account yet.\n\n"
            + $"1. Sign in at {_options.PublicUrl.TrimEnd('/')}\n"
            + "2. Open <b>Settings → Telegram</b>\n"
            + "3. Tap <b>Connect</b> and follow the link back here\n\n"
            + "No account? Sign up on the same page - it takes a minute.",
            ct: ct);

    private async Task SendUpgradePromptAsync(long chatId, CancellationToken ct) =>
        await _telegram.SendMessageAsync(
            chatId,
            "The Telegram bot is part of Mizan Pro.\n\n"
            + $"Upgrade at {_options.PublicUrl.TrimEnd('/')}/billing and this chat works right away. "
            + "Logging on the website stays free.\n\n"
            + "<b>/unlink</b> - disconnect this chat",
            ct: ct);

    private static bool IsAlwaysAllowed(string text)
    {
        var command = text.Split(' ', 2)[0].Split('@', 2)[0].ToLowerInvariant();
        return command is "/unlink" or "/help";
    }

    private static string Greeting(string? name) =>
        (name is { Length: > 0 } ? $"Connected. Hello {Escape(name)}.\n\n" : "Connected.\n\n") + HelpText();

    private static string HelpText() =>
        "Send me a photo of a meal and I will estimate it. You choose to log it, split it with the people you ate with, or discard it.\n"
        + "Ask me anything the way you would on the website; it is the same conversation.\n\n"
        + "<b>/today</b> - totals against your targets\n"
        + "<b>/week</b> - your last 7 days in a picture; ask me for a report in your own words too\n"
        + "<b>/weight 82.4</b> - log a weigh-in\n"
        + "<b>/water</b> - what you drank today, with buttons to add more (<b>/water 330 ml coffee</b> works too)\n"
        + "<b>/plan</b> - today's meal plan, with a Log button per entry (<b>/plan tomorrow</b> works too)\n"
        + "<b>/shop</b> - your shopping list, tick items off as you go\n"
        + "<b>/fit</b> - your recipes that best fit what is left today, with a Log button each\n"
        + "<b>/planme high protein, cheap</b> - draft a week of meals to confirm\n"
        + "<b>/recipe</b> - write out a recipe: the title and servings, then one ingredient per line\n"
        + "<b>/workout</b> - your last workout and what comes next, with its sets and a button to log it as planned\n"
        + "<b>/fold</b> - how to fold a badge you earned in paper, as a short video\n"
        + "<b>/notifications</b> - get the app's notifications here too (<b>on</b> or <b>off</b>), and choose which kinds\n"
        + "<b>/remind</b> - set a reminder (<b>/remind drink water</b> for your own words); <b>/reminders</b> lists them\n"
        + "<b>/unlink</b> - disconnect this chat";

    private static string AnalysisCard(FoodAnalysisResult analysis)
    {
        var text = new StringBuilder("<b>Looks like:</b>\n");

        foreach (var food in analysis.Foods)
        {
            text.Line(food.IsDrink
                ? $"• {Escape(food.Name)}, {(food.VolumeMl is { } ml ? WaterHandler.Ml((int)ml) : "how much?")}"
                    + (food.HydrationOnly ? string.Empty : $", {food.Calories:0} kcal")
                : $"• {Escape(food.Name)} — {food.PortionGrams:0}g, {food.Calories:0} kcal");
        }

        text.Line();
        text.Line(
            $"<b>{analysis.TotalCalories:0} kcal</b> · "
            + $"P {analysis.Foods.Sum(f => f.Protein):0}g · "
            + $"C {analysis.Foods.Sum(f => f.Carbs):0}g · "
            + $"F {analysis.Foods.Sum(f => f.Fat):0}g");

        if (analysis.Note is { Length: > 0 })
        {
            text.Line().Append("<i>").Append(Escape(analysis.Note)).Append("</i>");
        }

        return text.ToString();
    }

    /// <summary>
    /// Turns an API failure into something a person can act on. A quota or
    /// upgrade wall is the common one and deserves better than "failed".
    /// </summary>
    private string ExplainFailure<T>(ApiResult<T> result) => result.Status switch
    {
        // The API would not act for this account: suspended, deleted, or the bot's own key is wrong.
        // "Unauthorized" tells the person nothing they can do.
        HttpStatusCode.Unauthorized =>
            $"I could not act for your Mizan account just now. Check that you can sign in at {_options.PublicUrl.TrimEnd('/')}, "
            + $"then reconnect this chat at {SettingsUrl()} if it keeps happening.",
        HttpStatusCode.Forbidden => result.Problem
            ?? $"That needs a Pro plan. Manage it at {_options.PublicUrl.TrimEnd('/')}/billing.",
        HttpStatusCode.TooManyRequests => result.Problem
            ?? "You have used today's assistant allowance. It resets tomorrow.",
        _ => result.Problem ?? "That did not work. Try again in a moment.",
    };

    private string SettingsUrl() => $"{_options.PublicUrl.TrimEnd('/')}/profile/settings/telegram";

    /// <summary>
    /// One button that opens the Mini App at <paramref name="path"/> under the
    /// configured base. Telegram accepts <c>web_app</c> URLs over HTTPS only and
    /// refuses the whole message otherwise, so a plain-HTTP development setup
    /// gets the text without the button rather than no text at all.
    /// </summary>
    internal InlineKeyboardMarkup? MiniAppKeyboard(string text, string path = MiniAppPages.Home) =>
        MiniAppLink(path) is { } url ? InlineKeyboardMarkup.Column(InlineKeyboardButton.OpenWebApp(text, url)) : null;

    /// <summary>The Mini App URL for <paramref name="path"/>, or null when it is not HTTPS and Telegram would refuse it.</summary>
    internal string? MiniAppLink(string path = "") => _options.MiniAppButtonUrl(path);

    private string? ShoppingListLink(ShoppingListDetailDto list) => MiniAppLink($"{MiniAppPages.ShoppingList}?list={MiniAppPages.Key(list.Slug, list.Id)}");

    /// <summary>A <c>web_app</c> button in its own row, the shape the /help button has.</summary>
    private static object OpenButton(string url) => InlineKeyboardButton.OpenWebApp("Open", url);

    internal string MiniAppUrl(string path = "") => _options.MiniAppPageUrl(path);

    /// <summary>
    /// Messages go out as HTML, and every one of them contains something a
    /// user or a model wrote. Escaped, or a reply containing a stray angle
    /// bracket fails to send at all.
    /// </summary>
    private static string Escape(string value) =>
        value.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;");
}
