using Mizan.Application.Interfaces;

namespace Mizan.Application.Mail;

/// <summary>
/// Pure. The emails an administrator or a notification causes, in the one layout (<see cref="EmailLayout"/>).
/// </summary>
public static class MailTemplates
{
    private const string OptOutLabel = "Turn them off";

    public static OutgoingEmail Announcement(string to, string? name, string subject, string body) =>
        EmailLayout.Build(to, subject, name, [new EmailPart.Words(body)], "You receive this because you have a Mizan account.");

    /// <summary>
    /// A notification as an email: the body, its facts as a table, then its first link as the button and the others
    /// under it. A marketing message carries <paramref name="optOutUrl"/>, which turns news and offers off in one tap.
    /// </summary>
    public static OutgoingEmail Notification(
        string to,
        string? name,
        string title,
        string? body,
        IEnumerable<(string Label, string Value)> facts,
        IEnumerable<(string Label, string Url)> links,
        string? optOutUrl = null)
    {
        var parts = new List<EmailPart> { new EmailPart.Words(string.IsNullOrWhiteSpace(body) ? title : body) };
        if (facts.ToList() is { Count: > 0 } rows) parts.Add(new EmailPart.Facts(rows));
        var addresses = links.ToList();
        if (addresses.Count > 0) parts.Add(new EmailPart.Action(addresses[0].Label, addresses[0].Url));
        if (addresses.Count > 1) parts.Add(new EmailPart.Links(addresses[1..]));
        return EmailLayout.Build(to, title, name, parts, FooterWords(optOutUrl),
            optOutUrl is { Length: > 0 } ? (OptOutLabel, optOutUrl) : null);
    }

    /// <summary>The line under a notification email: where to choose, and for marketing the one-tap opt-out link.</summary>
    public static string NotificationFooter(string? optOutUrl) =>
        optOutUrl is { Length: > 0 } ? $"{FooterWords(optOutUrl)} {OptOutLabel}: {optOutUrl}" : FooterWords(optOutUrl);

    private static string FooterWords(string? optOutUrl) =>
        optOutUrl is { Length: > 0 }
            ? "You get news and offers because you turned them on."
            : "Choose which notifications reach you by email in Mizan, Settings, Notifications.";

    public static OutgoingEmail ContactReceived(
        string to, string fromName, string fromEmail, string subject, string message, string adminLink) =>
        EmailLayout.Build(to, $"Contact: {subject}", null,
            [
                new EmailPart.Words($"{fromName} <{fromEmail}> wrote through the contact form."),
                new EmailPart.Words($"Subject: {subject}\n\n{message}"),
                new EmailPart.Action("Reply from the admin area", adminLink),
            ],
            "Replies go out from the admin area, so the sender sees the Mizan address.");

    public static OutgoingEmail ContactReply(string to, string? name, string originalSubject, string reply) =>
        EmailLayout.Build(
            to,
            originalSubject.StartsWith("Re:", StringComparison.OrdinalIgnoreCase) ? originalSubject : $"Re: {originalSubject}",
            name,
            [new EmailPart.Words(reply)],
            "This is a reply to the message you sent through the Mizan contact form.");

    public static OutgoingEmail SettingsTest(string to, string sentAt) =>
        EmailLayout.Build(to, "Mizan test email", null,
            [new EmailPart.Words($"This is a test message from the Mizan admin area, sent {sentAt}. The SMTP settings work.")],
            "You asked for this in Admin, Settings.");
}
