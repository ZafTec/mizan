using Mizan.Application.Achievements;
using Mizan.Application.Interfaces;
using Mizan.Application.Notifications;
using Mizan.Contracts.Notifications;
using Mizan.Contracts.Telegram;
using Mizan.Domain.Notifications;

namespace Mizan.Application.Telegram;

/// <summary>
/// A notification as a Telegram message (docs/TELEGRAM.md#notifications-in-telegram): the plain text
/// (title, then body) every message keeps, the Mini App page of its link, and the card the bot
/// renders. Each action becomes a button; a notice without actions gets one <b>Open</b> button for
/// its link. A button's Mini App page comes from <see cref="MiniAppPaths"/>; a link the Mini App has
/// no page for keeps its web path, which the bot opens in the browser. A reminder also gets
/// <b>Done</b>, <b>Snooze 30 min</b> and <b>Skip today</b>, news and offers get <b>Turn off news and offers</b>,
/// and a new badge gets <b>Send me the fold guide</b>, all of which the bot answers itself.
/// </summary>
public static class TelegramCards
{
    public static TelegramOutgoing For(NotificationMessage message, string? linkUrl, Guid? reminderId = null)
    {
        var text = message.Body is { Length: > 0 } body ? $"{message.Title}\n{body}" : message.Title;
        var openPath = MiniAppPaths.ForLink(linkUrl);
        // An uploaded or drawn picture has no sticker.
        var badge = ShippedBadge.Of(message.ImageUrl);

        IReadOnlyList<TelegramNotifyButton> buttons = message.Actions is { Count: > 0 } actions
            // The bot sends the fold guide in the chat, so the link to it is left out.
            ? actions.Take(NotificationMessage.MaxActions).Skip(message.FoldGuideOf is null ? 0 : 1)
                .Select(a => new TelegramNotifyButton(a.Label, MiniAppPaths.ForLink(a.Path), a.Path))
                .ToList()
            : linkUrl is { Length: > 0 } link
                ? [new TelegramNotifyButton("Open", openPath, link)]
                : [];

        return new TelegramOutgoing(
            text,
            openPath,
            new TelegramNotifyCard(
                message.Title,
                message.Body,
                message.ImageUrl,
                buttons,
                message.Facts ?? [],
                reminderId is { } id ? TelegramReminderCallbacks.For(id)
                : message.Kind == NotificationKinds.Marketing ? TelegramMarketingCallbacks.For()
                : message.FoldGuideOf is { } achievement ? TelegramFoldCallbacks.For(achievement)
                : null,
                badge?.Sticker,
                badge?.FoldingSticker));
    }
}
