extern alias telegram;
using System.Text.Json;
using FluentAssertions;
using Mizan.Contracts.Ai;
using Mizan.Contracts.Nutrition;
using telegram::Mizan.Telegram.Bot;
using Xunit;

namespace Mizan.Tests.Application;

public class TelegramWeekTests
{
    [Fact]
    public void TheCaptionIsTheReportsOwnWordsUnderItsDates() =>
        WeekHandler.Caption(new WeekReportDto { From = new(2026, 12, 19), To = new(2026, 12, 25), Summary = ["Food logged on 3 of 7 days.", "1 workout, 2 sets done."] })
            .Should().Be("<b>19 Dec to 25 Dec</b>\nFood logged on 3 of 7 days.\n1 workout, 2 sets done.");

    /// <summary><c>/week</c> and its button upload the picture with the words as its caption; the words go alone when Telegram refuses it.</summary>
    [Fact]
    public async Task TheWeekIsSentAsAPicture_AndAsWordsWhenThePictureIsRefused()
    {
        var world = new TelegramFakeWorld();
        await world.Handler().HandleAsync(TelegramFakeWorld.Text("/week"), CancellationToken.None);
        await world.Handler().HandleAsync(TelegramFakeWorld.Press("wk:2026-10-15"), CancellationToken.None);
        world.PicturesSent.Should().HaveCount(2);
        world.PicturesSent[0].Should().Contain("Food logged on 3 of 7 days.").And.Contain("wk:2026-10-15").And.Contain("week.png");
        world.MessagesSent.Should().Be(0);

        world.RefusedByTelegram.Add("sendPhoto");
        await world.Handler().HandleAsync(TelegramFakeWorld.Text("/week"), CancellationToken.None);
        world.LastText.Should().StartWith("<b>16 Oct to 22 Oct</b>").And.Contain("1 workout, 2 sets done.");
    }

    /// <summary>One picture for each week an answer reported on, however often the model asked for it, and none for other cards.</summary>
    [Fact]
    public void AnAnswerSendsEachWeekOnce()
    {
        static AiCardDto Card(string type, object data) => new(type, JsonSerializer.SerializeToElement(data));
        WeekHandler.Weeks([
            Card(AiCardTypes.WeekReport, new { from = "2026-12-19", to = "2026-12-25" }),
            Card(AiCardTypes.ShoppingList, new { listId = Guid.NewGuid() }),
            Card(AiCardTypes.WeekReport, new { from = "2026-12-19", to = "2026-12-25" }),
            Card(AiCardTypes.WeekReport, new { from = "2026-12-12", to = "2026-12-18" }),
        ]).Should().Equal(new DateOnly(2026, 12, 25), new DateOnly(2026, 12, 18));
        WeekHandler.Weeks(null).Should().BeEmpty();
    }
}
