extern alias telegram;
using System.Net;
using FluentAssertions;
using telegram::Mizan.Telegram.Bot;
using Xunit;
using static Mizan.Tests.Application.TelegramFakeWorld;

namespace Mizan.Tests.Application;

/// <summary>#213: /recipe writes out a recipe through the API and replies with the nutrition the API worked out.</summary>
public class TelegramRecipeTests
{
    private static readonly Guid Steak = Guid.Parse("77777777-7777-4777-8777-777777777777");
    private readonly TelegramFakeWorld _world = new();

    [Fact]
    public async Task Recipe_LinksLinesThatNameAFood_AndRepliesWithTheApisNutrition()
    {
        _world.Foods.Add((Steak, "Lean top round"));
        _world.Foods.Add((Guid.NewGuid(), "Protein pasta, cooked"));
        _world.Foods.Add((Guid.NewGuid(), "Protein pasta, dry"));
        _world.RecipeDetailJson = """
            {"nutrition":{"caloriesPerServing":512.4,"proteinGrams":50,"carbsGrams":40.25,"fatGrams":16},
             "unresolvedIngredients":["565 g protein pasta"]}
            """;

        await _world.Handler().HandleAsync(
            Text("/recipe Chipotle steak alfredo | 10\n1700 g lean top round\n565 g protein pasta\nsalt to taste"),
            CancellationToken.None);

        var posted = _world.RecipesPosted.Should().ContainSingle().Subject;
        posted.GetProperty("title").GetString().Should().Be("Chipotle steak alfredo");
        posted.GetProperty("servings").GetInt32().Should().Be(10);
        var lines = posted.GetProperty("ingredients").EnumerateArray().ToList();
        lines.Should().HaveCount(3);
        lines[0].GetProperty("foodId").GetGuid().Should().Be(Steak);
        lines[0].GetProperty("amount").GetDecimal().Should().Be(1700m);
        lines[0].GetProperty("unit").GetString().Should().Be("g");
        // Two foods match "protein pasta" and neither is exactly it: the line stays unlinked.
        lines[1].GetProperty("foodId").ValueKind.Should().Be(System.Text.Json.JsonValueKind.Null);
        lines[1].GetProperty("amount").GetDecimal().Should().Be(565m);
        lines[2].GetProperty("ingredientText").GetString().Should().Be("salt to taste");
        lines[2].GetProperty("amount").ValueKind.Should().Be(System.Text.Json.JsonValueKind.Null);

        _world.LastText.Should().StartWith("Saved <b>Chipotle steak alfredo</b>, 10 servings.")
            .And.Contain("Per serving: 512.4 kcal, P 50 g, C 40.3 g, F 16 g.")
            .And.Contain("• 1700 g lean top round → Lean top round")
            .And.Contain($"/recipes/{RecipeId}");
        _world.ContextPosted.Should().ContainSingle()
            .Which.GetProperty("note").GetString().Should().Contain("saved the recipe \"Chipotle steak alfredo\"");
    }

    /// <summary>#356: a line that is only a link says where the recipe comes from; it is no ingredient.</summary>
    [Fact]
    public async Task Recipe_KeepsALinkAsItsSource()
    {
        _world.RecipeDetailJson = """{"nutrition":null,"unresolvedIngredients":[]}""";

        await _world.Handler().HandleAsync(Text("/recipe Garbanzos\n2 eggs\nhttps://youtu.be/abc"), CancellationToken.None);

        var posted = _world.RecipesPosted.Should().ContainSingle().Subject;
        posted.GetProperty("ingredients").EnumerateArray().Should().ContainSingle();
        posted.GetProperty("sources")[0].GetProperty("url").GetString().Should().Be("https://youtu.be/abc");
    }

    /// <summary>#361: numbered lines are the method, wherever they stand.</summary>
    [Fact]
    public async Task Recipe_TakesNumberedLinesAsItsSteps()
    {
        _world.RecipeDetailJson = """{"nutrition":null,"unresolvedIngredients":[]}""";

        await _world.Handler().HandleAsync(Text("/recipe Omelette | 1\n2 eggs\n1. Beat the eggs.\n2) Fry for 2 minutes.\n1.5 tbsp butter"), CancellationToken.None);

        var posted = _world.RecipesPosted.Should().ContainSingle().Subject;
        posted.GetProperty("ingredients").EnumerateArray().Select(i => i.GetProperty("ingredientText").GetString()).Should().Equal("2 eggs", "1.5 tbsp butter");
        posted.GetProperty("steps").EnumerateArray().Select(s => s.GetProperty("text").GetString()).Should().Equal("Beat the eggs.", "Fry for 2 minutes.");
        _world.LastText.Should().StartWith("Saved <b>Omelette</b>, 1 serving, 2 steps.");
    }

    [Fact]
    public async Task Recipe_WithoutNutrition_SaysWhichLinesItWaitsOn()
    {
        _world.RecipeDetailJson = """{"nutrition":null,"unresolvedIngredients":["200 g mystery grain"]}""";

        await _world.Handler().HandleAsync(Text("/recipe Bowl\n200 g mystery grain"), CancellationToken.None);

        _world.RecipesPosted.Single().GetProperty("servings").GetInt32().Should().Be(1);
        _world.LastText.Should().StartWith("Saved <b>Bowl</b>, 1 serving.")
            .And.Contain("The nutrition waits on a food for: 200 g mystery grain.");
    }

    [Theory]
    [InlineData("/recipe")]
    [InlineData("/recipe Only a title")]
    [InlineData("/recipe Bowl | none\n100 g rice")]
    [InlineData("/recipe Only a link\nhttps://youtu.be/abc")]
    public async Task Recipe_ThatCannotBeRead_ShowsHowToWriteIt_AndSavesNothing(string message)
    {
        await _world.Handler().HandleAsync(Text(message), CancellationToken.None);

        _world.RecipesPosted.Should().BeEmpty();
        _world.LastText.Should().Be(RecipeHandler.Usage);
    }

    [Fact]
    public async Task Recipe_TheApiRefuses_ShowsItsReason()
    {
        _world.CreateRecipeStatus = HttpStatusCode.BadRequest;

        await _world.Handler().HandleAsync(Text("/recipe Bowl\nrice"), CancellationToken.None);

        _world.LastText.Should().Be("Title is required.");
    }
}
