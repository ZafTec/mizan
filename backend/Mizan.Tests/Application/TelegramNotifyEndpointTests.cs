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

    /// <summary>
    /// A new badge folds itself: the bot uploads the video sticker, since Telegram does not fetch one, and falls back to
    /// the still sticker. The message has the button that sends the fold guide.
    /// </summary>
    [Fact]
    public async Task ANewBadgeFoldsItself_AndOffersItsGuide()
    {
        const string unlocked = """
            { "telegramUserId": 42, "text": "x", "card": { "title": "Achievement unlocked: First Meal", "body": null, "buttons": [], "facts": [],
              "callbacks": [{ "label": "Send me the fold guide", "data": "fg:99999999000040008000000000000001" }],
              "imageUrl": "https://mizan.test/badges/512/achievement-first-meal.png",
              "stickerUrl": "https://mizan.test/badges/sticker/achievement-first-meal.webp",
              "videoStickerUrl": "https://mizan.test/badges/sticker/achievement-first-meal.webm" } }
            """;

        (await _world.PostNotifyAsync(unlocked, "key")).Should().Be(204);
        _world.TelegramCalls.Select(call => call.Method).Should().Equal("sendSticker", "sendMessage");
        _world.PicturesSent.Should().ContainSingle().Which.Should().Contain("badge.webm").And.Contain("disable_notification");
        _world.LastSend.GetProperty("reply_markup").ToString().Should().Contain("fg:99999999000040008000000000000001");

        // An address that is not the app's own is never fetched.
        _world.PicturesSent.Clear();
        (await _world.PostNotifyAsync(unlocked.Replace("https://mizan.test/badges/sticker/achievement-first-meal.webm", "https://elsewhere.test/badges/a.webm"), "key")).Should().Be(204);
        _world.PicturesSent.Should().BeEmpty();

        _world.TelegramCalls.Clear();
        _world.RefusedByTelegram.Add("sendSticker");
        (await _world.PostNotifyAsync(unlocked, "key")).Should().Be(204);
        _world.TelegramCalls.Select(call => call.Method).Should().Equal("sendSticker", "sendSticker", "sendPhoto");
    }

    /// <summary>
    /// Every badge the app ships folds itself, in the app and as a Telegram video sticker of at most 256 KB, and has a
    /// guide whose steps follow one another inside its video.
    /// </summary>
    [Fact]
    public void EveryShippedBadgeFoldsItself_AndHasItsGuide()
    {
        var badges = Path.Combine(RepositoryRoot(), "frontend", "public", "badges");
        var guides = new Mizan.Infrastructure.Services.FoldGuideLibrary();
        foreach (var file in Directory.GetFiles(Path.Combine(badges, "512"), "achievement-*.png"))
        {
            var address = $"https://mizan.test/badges/512/{Path.GetFileName(file)}";
            var key = Mizan.Application.Interfaces.ShippedBadge.Key(address)!;
            new FileInfo(Path.Combine(badges, "fold", $"achievement-{key}.webp")).Length.Should().BeInRange(1, 400_000, key);
            new FileInfo(Path.Combine(badges, "sticker", Path.GetFileName(NotificationMessages.BadgeVideoSticker(address)!))).Length.Should().BeInRange(1, 256 * 1024, key);

            var guide = guides.Find(key);
            guide.Should().NotBeNull(key);
            guide!.Steps.Should().HaveCountGreaterThanOrEqualTo(2, key);
            guide.Steps.Select(step => step.Start).Should().BeInAscendingOrder(key).And.OnlyContain(start => start > 0 && start < guide.Seconds, key);
            guide.Steps.Should().OnlyContain(step => step.Text.Length > 0 && !step.Text.Contains('—'), key);
        }

        NotificationMessages.BadgeVideoSticker("https://mizan.test/badges/512/level-gold.png").Should().BeNull();
        Mizan.Application.Interfaces.ShippedBadge.Key("https://media.mizan.test/achievements/mine.png").Should().BeNull();
        Mizan.Application.Interfaces.ShippedBadge.Key("/badges/128/achievement-../../secrets.png").Should().BeNull();
        guides.Find("no-such-badge").Should().BeNull();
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
