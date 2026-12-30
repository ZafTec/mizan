using System.Globalization;
using System.Text;
using Mizan.Telegram.Backend;

namespace Mizan.Telegram.Bot;

/// <summary>
/// <c>/workout</c>: the last workout and the sessions that come next, each with a button that shows
/// its planned sets, and from there one that logs it as planned. Which session is next, and what it
/// holds, come from the API (<c>GET /api/WorkoutTemplates</c>, <c>next-session</c>); logging goes
/// through <c>POST /api/WorkoutTemplates/{id}/log-planned</c>. The bot works out nothing itself.
/// </summary>
public sealed class WorkoutHandler
{
    public const string Command = "/workout";

    /// <summary>Shows a template's next session (<c>wt:{id}</c>).</summary>
    public const string ShowPrefix = "wt:";

    /// <summary>Logs a template's next session as planned (<c>wl:{id}</c>).</summary>
    public const string LogPrefix = "wl:";

    /// <summary>Logs it as planned and keeps it off the feed (<c>wq:{id}</c>).</summary>
    public const string LogPrivatelyPrefix = "wq:";

    private const int MaxTemplates = 6;

    private readonly TelegramClient _telegram;
    private readonly MizanApiClient _api;
    private readonly ChatContext _context;
    private readonly TelegramBotOptions _options;
    private readonly Func<ApiResult<object>, string> _explain;

    public WorkoutHandler(
        TelegramClient telegram, MizanApiClient api, ChatContext context, TelegramBotOptions options, Func<ApiResult<object>, string> explain)
    {
        _telegram = telegram;
        _api = api;
        _context = context;
        _options = options;
        _explain = explain;
    }

    public async Task HandleCommandAsync(long chatId, ResolvedUser user, CancellationToken ct)
    {
        await _telegram.SendTypingAsync(chatId, ct);
        var history = await _api.GetAsAsync<WorkoutPage>(user.UserId, "api/Workouts?page=1&pageSize=1", ct);
        var templates = await _api.GetAsAsync<List<TemplateRow>>(user.UserId, "api/WorkoutTemplates", ct) ?? [];
        var next = NextUp(templates);

        await _telegram.SendMessageAsync(chatId, OverviewCard(history?.Items.FirstOrDefault(), next, _options.PublicUrl), OverviewKeyboard(next), ct);
    }

    /// <summary>The person's own templates that come next, programs first; built-in programs only when they have none.</summary>
    internal static IReadOnlyList<TemplateRow> NextUp(IReadOnlyList<TemplateRow> templates)
    {
        var own = templates.Where(t => !t.IsBuiltIn && t.IsNext).ToList();
        var pool = own.Count > 0 ? own : templates.Where(t => t.IsNext).ToList();
        return pool
            .OrderBy(t => string.IsNullOrWhiteSpace(t.ProgramName) ? 1 : 0)
            .ThenByDescending(t => t.LastLoggedOn ?? DateOnly.MinValue)
            .ThenBy(t => t.Name, StringComparer.OrdinalIgnoreCase)
            .Take(MaxTemplates)
            .ToList();
    }

    internal static string OverviewCard(WorkoutRow? last, IReadOnlyList<TemplateRow> next, string publicUrl)
    {
        var text = new StringBuilder();
        if (last is null)
        {
            text.Append("No workout logged yet.");
        }
        else
        {
            var sets = last.CompletedSets;
            text.Append("<b>Last workout:</b> ").Append(Escape(last.Name ?? "Workout")).Append(", ")
                .Append(last.WorkoutDate.ToString("ddd d MMM", CultureInfo.InvariantCulture)).Append(" · ")
                .Append(last.Exercises.Count).Append(last.Exercises.Count == 1 ? " exercise · " : " exercises · ")
                .Append(sets).Append(sets == 1 ? " set" : " sets");
            if (last.DurationMinutes is { } minutes) text.Append(" · ").Append(minutes).Append(" min");
        }

        if (next.Count == 0)
        {
            text.Append("\n\nNo templates yet. Make one in the Mizan app. To log a workout you have done, tell me here (\"yesterday, bench press 3 × 8 at 60 kg\") or use ").Append(publicUrl.TrimEnd('/')).Append("/workouts");
            return text.ToString();
        }

        text.Append("\n\n<b>Next up</b>");
        foreach (var template in next)
        {
            text.Append("\n• ").Append(Escape(template.Name));
            if (!string.IsNullOrWhiteSpace(template.ProgramName)) text.Append(" (").Append(Escape(template.ProgramName)).Append(')');
        }
        text.Append("\n\nPick one to see its sets.");
        return text.ToString();
    }

    internal static InlineKeyboardMarkup? OverviewKeyboard(IReadOnlyList<TemplateRow> next) =>
        next.Count == 0
            ? null
            : InlineKeyboardMarkup.Column(next.Select(t => InlineKeyboardButton.Callback(Label(t.Name), $"{ShowPrefix}{t.Id:N}")).ToArray());

    public async Task ShowAsync(long chatId, ResolvedUser user, string data, CancellationToken ct)
    {
        if (!Guid.TryParseExact(data[ShowPrefix.Length..], "N", out var templateId)) return;
        var session = await _api.GetAsAsync<SessionRow>(user.UserId, $"api/WorkoutTemplates/{templateId}/next-session", ct);
        if (session is null)
        {
            await _telegram.SendMessageAsync(chatId, "That template is gone. Send /workout for the current list.", ct: ct);
            return;
        }

        var profile = await _api.GetAsAsync<ProfileRow>(user.UserId, "api/Social/profile", ct);
        var shares = profile?.DefaultPublishWorkouts == true;
        await _telegram.SendMessageAsync(chatId, SessionCard(session, shares), SessionKeyboard(templateId, shares), ct);
    }

    /// <summary>One button to log it; for someone whose workouts go to their feed, a second one that keeps this one off it.</summary>
    internal static InlineKeyboardMarkup SessionKeyboard(Guid templateId, bool shares) => shares
        ? InlineKeyboardMarkup.Column(
            InlineKeyboardButton.Callback("Log it and share it", $"{LogPrefix}{templateId:N}"),
            InlineKeyboardButton.Callback("Log it, don't share", $"{LogPrivatelyPrefix}{templateId:N}"))
        : InlineKeyboardMarkup.Column(InlineKeyboardButton.Callback("Log it as planned", $"{LogPrefix}{templateId:N}"));

    internal static string SessionCard(SessionRow session, bool shares = false)
    {
        var text = new StringBuilder("<b>").Append(Escape(session.Name)).Append("</b>");
        foreach (var exercise in session.Exercises)
            text.Append("\n• ").Append(Escape(exercise.Name)).Append(": ").Append(Sets(exercise));
        if (session.WeightNote is { } note) text.Append("\n\n").Append(Escape(note));
        text.Append("\n\nLog it as planned when you have done every set. To change a set, log it in the app.");
        if (shares) text.Append(" Your workouts go to your feed.");
        return text.ToString();
    }

    /// <summary>"3 × 10 @ 60 kg", "1 × 30", "3 × 45 s", "1 × 5 km"; a set that differs is listed on its own.</summary>
    internal static string Sets(SessionExercise exercise)
    {
        var described = exercise.Sets.Select(set => Describe(exercise.Tracking, set)).ToList();
        if (described.Count == 0) return "no sets";
        return described.Distinct().Count() == 1
            ? $"{described.Count} × {described[0]}"
            : string.Join(", ", described);
    }

    private static string Describe(string tracking, PlannedSet set) => tracking switch
    {
        "Time" => $"{set.TargetSeconds ?? 0} s",
        "Distance" => set.TargetDistanceMeters is { } metres
            ? metres >= 1000 ? $"{(metres / 1000m).ToString("0.##", CultureInfo.InvariantCulture)} km" : $"{metres.ToString("0", CultureInfo.InvariantCulture)} m"
            : set.TargetSeconds is { } seconds ? $"{seconds / 60} min" : "as far as you go",
        "WeightReps" when set.WeightKg is > 0 and var kg => $"{set.TargetReps?.ToString(CultureInfo.InvariantCulture) ?? "?"} @ {kg.ToString("0.##", CultureInfo.InvariantCulture)} kg",
        _ => set.TargetReps?.ToString(CultureInfo.InvariantCulture) ?? "as many as you can",
    };

    public async Task LogAsync(long chatId, ResolvedUser user, string data, CancellationToken ct)
    {
        // Both prefixes have the same length.
        if (!Guid.TryParseExact(data[LogPrefix.Length..], "N", out var templateId)) return;
        var keepPrivate = data.StartsWith(LogPrivatelyPrefix, StringComparison.Ordinal);
        var path = $"api/WorkoutTemplates/{templateId}/log-planned" + (keepPrivate ? "?publish=false" : string.Empty);
        var result = await _api.SendForResultAsync<LoggedRow>(user.UserId, HttpMethod.Post, path, null, ct);
        if (!result.Ok || result.Value is not { } logged)
        {
            await _telegram.SendMessageAsync(chatId, Escape(_explain(new ApiResult<object>(false, null, result.Problem, result.Status))), ct: ct);
            return;
        }

        await _telegram.SendMessageAsync(chatId, LoggedCard(logged), ct: ct);
        await _context.ReportAsync(user,
            $"The person logged a workout from Telegram as planned ({logged.Id}): {logged.TotalExercises} exercises, {logged.TotalSets} sets.", ct);
    }

    internal static string LoggedCard(LoggedRow logged)
    {
        var text = new StringBuilder("Logged: ").Append(logged.TotalExercises).Append(logged.TotalExercises == 1 ? " exercise, " : " exercises, ")
            .Append(logged.TotalSets).Append(logged.TotalSets == 1 ? " set." : " sets.");
        foreach (var record in logged.PersonalRecords)
            text.Append("\nNew best: ").Append(Escape(record.ExerciseName)).Append(", ").Append(Record(record.Measure, record.Value));
        if (logged.FeedItemId is not null) text.Append("\nIt is on your feed.");
        else if (logged.FeedNote is { } note) text.Append('\n').Append(Escape(note));
        return text.ToString();
    }

    private static string Record(string measure, decimal value) => measure switch
    {
        "Weight" => $"{value.ToString("0.##", CultureInfo.InvariantCulture)} kg",
        "Reps" => $"{value.ToString("0", CultureInfo.InvariantCulture)} reps",
        "Distance" => $"{value.ToString("0", CultureInfo.InvariantCulture)} m",
        _ => $"{value.ToString("0", CultureInfo.InvariantCulture)} s",
    };

    /// <summary>Telegram shows about 40 characters of a button; a longer name is cut with an ellipsis.</summary>
    private static string Label(string name) => name.Length <= 40 ? name : name[..39] + "…";

    private static string Escape(string value) =>
        value.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;");

    internal sealed record WorkoutPage(List<WorkoutRow> Items);
    internal sealed record WorkoutRow(Guid Id, string? Name, DateOnly WorkoutDate, int? DurationMinutes, int CompletedSets, List<object> Exercises);
    internal sealed record TemplateRow(Guid Id, string Name, string? ProgramName, bool IsBuiltIn, bool IsNext, DateOnly? LastLoggedOn);
    internal sealed record PlannedSet(int SetNumber, int? TargetReps, decimal? WeightKg, int? TargetSeconds, decimal? TargetDistanceMeters);
    internal sealed record SessionExercise(string Name, string Tracking, List<PlannedSet> Sets);
    internal sealed record SessionRow(Guid TemplateId, string Name, List<SessionExercise> Exercises, string? WeightNote = null);
    internal sealed record RecordRow(string ExerciseName, string Measure, decimal Value);
    internal sealed record LoggedRow(Guid Id, int TotalExercises, int TotalSets, List<RecordRow> PersonalRecords, Guid? FeedItemId = null, string? FeedNote = null);
    internal sealed record ProfileRow(bool DefaultPublishWorkouts);
}
