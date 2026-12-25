using FluentAssertions;
using Mizan.Application.Notifications;
using Xunit;

namespace Mizan.Tests.Application;

/// <summary>
/// The bot's internal send, at its two wires: what the API's outbox posts, and what reaches Telegram.
/// Only a caller holding the service key gets a message sent.
/// </summary>
public class TelegramNotifyEndpointTests
{
    private readonly TelegramFakeWorld _world = new();

    private const string Reminder = """{ "telegramUserId": 42, "text": "Your window closes at 20:00. Today: 1,640 of 1,800 kcal.", "openPath": "plan?planId=55555555-5555-4555-8555-555555555555&day=2026-10-22" }""";

    [Fact]
    public async Task TheApisReminder_ReachesTheLinkedChat_WithAnOpenButtonToThePlanDay()
    {
        (await _world.PostNotifyAsync(Reminder, "key")).Should().Be(204);

        _world.LastSend.GetProperty("chat_id").GetInt64().Should().Be(42);
        _world.LastText.Should().Be("Your window closes at 20:00. Today: 1,640 of 1,800 kcal.");
        _world.LastWebAppButtons().Should().Equal(("Open", "https://mizan.test/tg/plan?planId=55555555-5555-4555-8555-555555555555&day=2026-10-22"));
    }

    /// <summary>
    /// A badge arrives as a silent sticker with its text and buttons in the message under it. When Telegram does not
    /// take the sticker it is the text's photo, as an uploaded badge is.
    /// </summary>
    [Fact]
    public async Task ABadgeIsAStickerAboveItsText_OrItsPhotoWhenTheStickerIsRefused()
    {
        const string unlocked = """
            { "telegramUserId": 42, "text": "x", "card": { "title": "Achievement unlocked: First Meal", "body": null, "buttons": [], "facts": [],
              "imageUrl": "https://mizan.test/badges/512/achievement-first-meal.png",
              "stickerUrl": "https://mizan.test/badges/sticker/achievement-first-meal.webp" } }
            """;

        (await _world.PostNotifyAsync(unlocked, "key")).Should().Be(204);
        _world.TelegramCalls.Select(call => call.Method).Should().Equal("sendSticker", "sendMessage");
        _world.TelegramCalls[0].Body.GetProperty("sticker").GetString().Should().EndWith("/badges/sticker/achievement-first-meal.webp");
        _world.TelegramCalls[0].Body.GetProperty("disable_notification").GetBoolean().Should().BeTrue();
        _world.LastText.Should().Be("<b>Achievement unlocked: First Meal</b>");

        _world.TelegramCalls.Clear();
        _world.RefusedByTelegram.Add("sendSticker");
        (await _world.PostNotifyAsync(unlocked, "key")).Should().Be(204);
        _world.TelegramCalls.Select(call => call.Method).Should().Equal("sendSticker", "sendPhoto");
    }

    /// <summary>Every badge the app ships has its sticker, a WebP of 512 px that Telegram takes.</summary>
    [Fact]
    public void EveryShippedBadgeHasItsSticker()
    {
        var badges = Path.Combine(RepositoryRoot(), "frontend", "public", "badges");
        var large = Directory.GetFiles(Path.Combine(badges, "512"), "*.png");
        large.Should().NotBeEmpty();
        foreach (var file in large)
        {
            var sticker = NotificationMessages.BadgeSticker($"https://mizan.test/badges/512/{Path.GetFileName(file)}")!;
            var bytes = File.ReadAllBytes(Path.Combine(badges, "sticker", Path.GetFileName(sticker)));
            using var image = SkiaSharp.SKBitmap.Decode(bytes);
            (image.Width, image.Height, bytes.Length <= 512_000).Should().Be((512, 512, true), file);
            image.GetPixel(0, 0).Alpha.Should().Be(0, "a sticker has a clear background");
        }

        NotificationMessages.BadgeSticker("https://media.mizan.test/achievements/card-1.png").Should().BeNull();
        NotificationMessages.BadgeSticker(null).Should().BeNull();
    }

    private static string RepositoryRoot()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder is not null && !Directory.Exists(Path.Combine(folder.FullName, "frontend", "public"))) folder = folder.Parent;
        return folder?.FullName ?? throw new InvalidOperationException("The repository was not found above the tests.");
    }

    [Fact]
    public async Task WithoutTheServiceKey_NothingIsSent()
    {
        (await _world.PostNotifyAsync(Reminder, null)).Should().Be(401);
        (await _world.PostNotifyAsync(Reminder, "kez")).Should().Be(401);
        (await _world.PostNotifyAsync("""{ "telegramUserId": 42 }""", "key")).Should().Be(400);

        _world.MessagesSent.Should().Be(0);
    }
}
