using System.Text;
using FluentAssertions;
using Xunit;
using static Mizan.Tests.Application.TelegramFakeWorld;

namespace Mizan.Tests.Application;

/// <summary>Water and drinks in Telegram (#88): /water, its buttons, and the drinks on a photo card.</summary>
public class TelegramWaterTests
{
    private readonly TelegramFakeWorld _world = new();

    [Fact]
    public async Task Water_ShowsTheDay_AddsWithOneTap_AndTakesItBack()
    {
        var handler = _world.Handler();
        await handler.HandleAsync(Text("/water"), CancellationToken.None);
        _world.LastText.Should().Contain("<b>0 ml</b> of 2,000 ml (0%)");
        _world.LastKeyboard().Select(b => b.Text).Should().Equal("+ 250 ml", "+ 500 ml", "+ 750 ml");

        await handler.HandleAsync(_world.PressOnLast(_world.LastKeyboard()[1].Data), CancellationToken.None);
        _world.LastText.Should().Be("Added water, 500 ml. 500 of 2,000 ml today.");
        _world.LastKeyboard()[^1].Text.Should().Be("Undo");

        await handler.HandleAsync(_world.PressOnLast(_world.LastKeyboard()[^1].Data), CancellationToken.None);
        _world.LastText.Should().Be("Removed. 0 of 2,000 ml today.");
        _world.Drinks.Should().BeEmpty();
    }

    [Fact]
    public async Task Water_TakesAnAmountAndAName_AndAsksWhenTheAmountIsUnclear()
    {
        var handler = _world.Handler();

        await handler.HandleAsync(Text("/water 330 ml coffee"), CancellationToken.None);
        _world.Drinks.Should().ContainSingle().Which.Should().Match<(Guid, string Name, int VolumeMl)>(d => d.Name == "coffee" && d.VolumeMl == 330);

        await handler.HandleAsync(Text("/water 2"), CancellationToken.None);
        _world.LastText.Should().StartWith("Say how much");
        _world.Drinks.Should().ContainSingle();

        await handler.HandleAsync(Text("/today"), CancellationToken.None);
        _world.LastText.Should().Contain("Water: <b>330 of 2,000 ml</b>");
    }

    [Fact]
    public async Task AMixedPhoto_LogsTheMealAndEachDrink_WithTheColasNutritionOnlyInTheMeal()
    {
        _world.AnalysisJson = """
            {"foods":[
              {"name":"Rice","portionGrams":200,"calories":260,"protein":5,"carbs":56,"fat":1},
              {"name":"Water","isDrink":true,"hydrationOnly":true,"volumeMl":null,"portionGrams":0,"calories":0,"protein":0,"carbs":0,"fat":0},
              {"name":"Cola","isDrink":true,"hydrationOnly":false,"volumeMl":330,"portionGrams":330,"calories":139,"protein":0,"carbs":35,"fat":0}],
             "totalCalories":399,"confidence":0.8,"note":null,"imageUrl":null}
            """;
        var handler = _world.Handler();
        await handler.HandleAsync(Photo(), CancellationToken.None);

        _world.LastText.Should().Contain("Water, how much?").And.Contain("Cola, 330 ml, 139 kcal");
        var card = _world.LastKeyboard();
        card.Select(b => b.Text).Should().Equal("Water: 250 ml", "Water: 500 ml", "Cola: 330 ml", "Log it", "Split", "Discard");
        card.Should().OnlyContain(b => Encoding.UTF8.GetByteCount(b.Data) <= 64);

        // One amount of the water: the other goes with it, so it cannot be logged twice.
        await handler.HandleAsync(_world.PressOnLast(card[1].Data), CancellationToken.None);
        _world.LastText.Should().StartWith("Added water, 500 ml. 500 of 2,000 ml today.");
        _world.LastKeyboard().Select(b => b.Text).Should().Equal("Cola: 330 ml", "Log it", "Split", "That's all");

        await handler.HandleAsync(_world.PressOnLast(_world.LastKeyboard()[0].Data), CancellationToken.None);
        await handler.HandleAsync(_world.PressOnLast(_world.LastKeyboard()[0].Data), CancellationToken.None);

        _world.Drinks.Select(d => (d.Name, d.VolumeMl)).Should().Equal(("Water", 500), ("Cola", 330));
        var meal = _world.MealsPosted.Should().ContainSingle().Subject;
        meal.GetProperty("name").GetString().Should().Be("Rice, Cola");
        meal.GetProperty("calories").GetDecimal().Should().Be(399m);
        _world.LastKeyboard().Should().BeEmpty();
    }

    [Fact]
    public async Task APhotoOfWaterAlone_OffersNoMeal()
    {
        _world.AnalysisJson = """
            {"foods":[{"name":"Mineral water","isDrink":true,"hydrationOnly":true,"volumeMl":500,"portionGrams":500,"calories":0,"protein":0,"carbs":0,"fat":0}],
             "totalCalories":0,"confidence":0.9,"note":null,"imageUrl":null}
            """;
        var handler = _world.Handler();

        await handler.HandleAsync(Photo(), CancellationToken.None);

        _world.LastKeyboard().Select(b => b.Text).Should().Equal("Mineral water: 500 ml", "Discard");
    }
}
