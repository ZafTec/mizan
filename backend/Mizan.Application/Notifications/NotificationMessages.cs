using System.Globalization;
using Mizan.Application.Achievements;
using Mizan.Application.Interfaces;
using Mizan.Contracts.Notifications;
using Mizan.Domain.Entities;
using Mizan.Domain.Goals;
using Mizan.Domain.Notifications;

namespace Mizan.Application.Notifications;

/// <summary>
/// The content of each structured notification, built once here and carried to every channel
/// (docs/ARCHITECTURE.md#notifications). Images are absolute URLs: a shipped badge is turned into one
/// by the caller through <c>IAppUrls.Asset</c>, because Telegram fetches it itself.
/// </summary>
public static class NotificationMessages
{
    public const string AchievementsPath = "/achievements";

    public static NotificationMessage Achievement(Achievement achievement, string? imageUrl)
    {
        var facts = new List<NotificationFact> { new("Points", $"+{achievement.Points.ToString(CultureInfo.InvariantCulture)}") };
        var foldable = ShippedBadge.Key(achievement.IconUrl) is not null && achievement.Slug.Length > 0;
        if (!string.IsNullOrWhiteSpace(achievement.Category)) facts.Add(new("Category", Capitalise(achievement.Category)));

        return new NotificationMessage(
            NotificationKinds.Achievements,
            $"Achievement unlocked: {achievement.Name}",
            achievement.Description,
            imageUrl,
            foldable
                ? [new NotificationAction("See how to fold it", BadgePath(achievement)), new NotificationAction("See achievements", AchievementsPath)]
                : [new NotificationAction("See achievements", AchievementsPath)],
            facts,
            foldable ? achievement.Id : null);
    }

    /// <summary>The achievements page with this badge open.</summary>
    public static string BadgePath(Achievement achievement) =>
        achievement.Slug.Length > 0 ? $"{AchievementsPath}?badge={achievement.Slug}" : AchievementsPath;

    public const string GoalPath = "/goal";

    /// <summary>A body target of the person's goal reached by a measurement, with the target and the logged value.</summary>
    public static NotificationMessage GoalReached(GoalMetric metric, string target, string logged)
    {
        var (title, what) = metric switch
        {
            GoalMetric.Weight => ("You reached your target weight", "target weight"),
            GoalMetric.BodyFat => ("You reached your body fat target", "body fat target"),
            _ => ("You reached your muscle mass target", "muscle mass target"),
        };
        return new NotificationMessage(
            NotificationKinds.Achievements,
            title,
            $"You logged {logged}, which meets your {what} of {target}.",
            Actions: [new NotificationAction("Open goal", GoalPath)],
            Facts: [new NotificationFact("Target", target), new NotificationFact("Logged", logged)]);
    }

    public static NotificationMessage StreakMilestone(int days, string streakType, string? imageUrl) =>
        new(
            NotificationKinds.Achievements,
            $"{days}-day {streakType} streak",
            "Keep the momentum going.",
            imageUrl,
            [new NotificationAction("See achievements", AchievementsPath)],
            [new NotificationFact("Streak", $"{days} days")]);

    public const string MessageType = "coach_message";
    private const int MessageStart = 140;

    /// <summary>The conversation with this person, on the web and in the app.</summary>
    public static string MessagesPath(User other) => $"/messaging?with={(other.Slug.Length > 0 ? other.Slug : other.Id)}";

    /// <summary>A message from a coach or a client, with the start of its text.</summary>
    public static NotificationMessage Message(User writer, ChatMessage message)
    {
        var text = message.MessageType == "text" ? string.Join(' ', message.Content.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)) : null;
        if (text?.Length > MessageStart)
        {
            // Never half of an emoji.
            var end = char.IsHighSurrogate(text[MessageStart - 1]) ? MessageStart - 1 : MessageStart;
            text = $"{text[..end].TrimEnd()}…";
        }
        return new NotificationMessage(
            NotificationKinds.Coaching,
            string.IsNullOrWhiteSpace(writer.Name) ? "You have a new message" : $"{writer.Name} sent you a message",
            text);
    }

    /// <summary>The shipped badge for a streak milestone, as a site-relative path.</summary>
    public static string StreakBadge(int days) => ShippedBadge.Achievement(days switch
    {
        >= 100 => "gold-badge",
        >= 30 => "monthly-master",
        _ => "one-week-warrior",
    })!.Large;

    public static NotificationMessage PlanDrafted(string coachName, MealPlan plan) =>
        new(
            NotificationKinds.Planning,
            $"{coachName} drafted a meal plan for you",
            string.IsNullOrWhiteSpace(plan.Name) ? "Open it to accept or decline." : $"\"{plan.Name}\" is waiting for you to accept or decline.",
            Actions: [new NotificationAction("Open plan", $"/meal-plan/{plan.Slug}")],
            Facts: plan.StartDate is { } start
                ? [new NotificationFact("Starts", start.ToString("ddd d MMM", CultureInfo.InvariantCulture)), new NotificationFact("Days", plan.DurationDays.ToString(CultureInfo.InvariantCulture))]
                : null);

    public static NotificationMessage EveningReminder(string title, string text, TimeOnly windowEnd, decimal calories, decimal? target, string linkUrl)
    {
        var eaten = Math.Round(calories, MidpointRounding.AwayFromZero).ToString("N0", CultureInfo.InvariantCulture);
        var today = target is { } goal
            ? $"{eaten} of {Math.Round(goal, MidpointRounding.AwayFromZero).ToString("N0", CultureInfo.InvariantCulture)} kcal"
            : $"{eaten} kcal";
        return new NotificationMessage(
            NotificationKinds.Reminders,
            title,
            text,
            Actions: [new NotificationAction("Open plan", linkUrl)],
            Facts: [new NotificationFact("Window closes", windowEnd.ToString("HH:mm", CultureInfo.InvariantCulture)), new NotificationFact("Today", today)]);
    }

    /// <summary>The message a plain notification becomes: its kind from its type, and nothing but the words.</summary>
    public static NotificationMessage Plain(string type, string title, string? body) =>
        new(NotificationKinds.ForType(type), title, body);

    private static string Capitalise(string value) =>
        value.Length == 0 ? value : char.ToUpperInvariant(value[0]) + value[1..];
}
