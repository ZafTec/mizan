using FluentAssertions;
using Xunit;

namespace Mizan.Tests.Application;

/// <summary>Folding an earned badge from a Telegram chat.</summary>
public class TelegramFoldTests
{
    private readonly TelegramFakeWorld _world = new();

    /// <summary><c>/fold</c> lists the earned badges that have a guide; a press sends that badge's video, or its steps in words when Telegram refuses the video.</summary>
    [Fact]
    public async Task APersonPicksAnEarnedBadge_AndGetsItsVideo()
    {
        await _world.Handler().HandleAsync(TelegramFakeWorld.Text("/fold"), CancellationToken.None);
        _world.LastText.Should().StartWith("<b>Which badge do you want to fold?</b>");
        var buttons = _world.LastSend.GetProperty("reply_markup").ToString();
        buttons.Should().Contain("Quarter-Year Habit").And.Contain($"fg:{TelegramFakeWorld.EarnedBadge:N}");
        buttons.Should().NotContain("Iron Habit", "it is not earned").And.NotContain("Club", "an uploaded badge has no guide");

        await _world.Handler().HandleAsync(TelegramFakeWorld.Press($"fg:{TelegramFakeWorld.EarnedBadge:N}"), CancellationToken.None);
        _world.PicturesSent.Should().ContainSingle().Which.Should()
            .Contain("fold-guide.mp4").And.Contain("Quarter-Year Habit: crane").And.Contain("one square sheet, 15 cm").And.Contain("2 steps");

        _world.RefusedByTelegram.Add("sendVideo");
        await _world.Handler().HandleAsync(TelegramFakeWorld.Press($"fg:{TelegramFakeWorld.EarnedBadge:N}"), CancellationToken.None);
        _world.LastText.Should().Contain("1. Fold in half.\n2. Lift the wings.");
    }

    /// <summary>A button kept from somewhere else does not open a badge that is not earned: the API's answer is shown.</summary>
    [Fact]
    public async Task ABadgeThatIsNotEarned_StaysLocked()
    {
        await _world.Handler().HandleAsync(TelegramFakeWorld.Press($"fg:{Guid.NewGuid():N}"), CancellationToken.None);

        _world.PicturesSent.Should().BeEmpty();
        _world.LastText.Should().Be("Earn this badge first. Its fold guide unlocks with it.");
    }
}
