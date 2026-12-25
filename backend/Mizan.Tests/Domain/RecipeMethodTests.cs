using CsCheck;
using FluentAssertions;
using Mizan.Domain.Recipes;
using Xunit;

namespace Mizan.Tests.PlanningRules;

/// <summary>#360: a method is read into numbered steps, their parts, notes, times and the amounts a step needs.</summary>
public class RecipeMethodTests
{
    private static string Shown(RecipeMethod method) => string.Join(" | ",
        method.Steps.Select(s => $"{(s.Section is null ? "" : $"[{s.Section}] ")}{s.Text}{(s.Estimated ? " ~" : "")}").Concat(method.Notes.Select(n => $"({n})")));

    [Theory]
    // Numbered or not, with bullets, blank lines or "Step 1:"; a quantity at the start is no number.
    [InlineData("Mix.\nBake.", "Mix. | Bake.")]
    [InlineData("1. Rinse lentils.\r\n2) Season the chicken.\r\n\r\nStep 3: Fry.\n- Serve.", "Rinse lentils. | Season the chicken. | Fry. | Serve.")]
    [InlineData("2 eggs go in first.\n1.5 cups of milk next.", "2 eggs go in first. | 1.5 cups of milk next.")]
    [InlineData("1. Mix the oats. 2. Bake at 175 C. 3. Cool.", "Mix the oats. | Bake at 175 C. | Cool.")]
    [InlineData("Stir the yogurt and oats together. Serve chilled.", "Stir the yogurt and oats together. Serve chilled.")]
    // Parts.
    [InlineData("Boil the pasta.\nSauce:\nBlend it.\nWarm it.\n\nAssembly:\nMix.", "Boil the pasta. | [Sauce] Blend it. | [Sauce] Warm it. | [Assembly] Mix.")]
    [InlineData("garlic SAUCE: blend it.\nMeanwhile: boil the rice.", "[Garlic sauce] Blend it. | Meanwhile: boil the rice.")]
    // Notes are not steps.
    [InlineData("Bake.\nNotes:\nKeeps 3 days.\nFreezes well.", "Bake. | (Keeps 3 days.) | (Freezes well.)")]
    [InlineData("Bake.\nStorage: up to 4 days in the fridge.\nTip: use day-old rice.", "Bake. | (Storage: up to 4 days in the fridge.) | (Use day-old rice.)")]
    [InlineData("Bake.\nTo reheat:\n2 minutes in the microwave.", "Bake. | (To reheat: 2 minutes in the microwave.)")]
    // Estimates.
    [InlineData("Roast for 40 minutes. (est.)\nServe.", "Roast for 40 minutes. ~ | Serve.")]
    [InlineData("  \n ", "")]
    public void AMethodIsReadAsPeopleWriteIt(string text, string shown) =>
        Shown(RecipeMethod.Read(text, [null, "Garlic sauce"])).Should().Be(shown);

    [Fact]
    public void AMethodIsWrittenAsPlainText()
    {
        RecipeMethod.Write(
            [new("Boil  the\npasta."), new("Blend it.", "Sauce"), new("Warm it."), new("Mix.", "Assembly", true), new("  ")],
            ["Keeps 3 days.", ""])
            .Should().Be("Boil the pasta.\n\nSauce:\nBlend it.\nWarm it.\n\nAssembly:\nMix. (est.)\n\nNotes:\nKeeps 3 days.");
        RecipeMethod.Write([]).Should().BeNull();
    }

    [Theory]
    [InlineData("Mix.", true)]
    [InlineData("Meanwhile: boil the rice.", true)]
    [InlineData("Sauce:", false)]
    [InlineData("Note: keeps 3 days", false)]
    [InlineData("- ", false)]
    public void AStepSaysWhatToDo(string text, bool step) => RecipeMethod.IsStep(text).Should().Be(step);

    [Theory]
    [InlineData("Garlic sauce", true)]
    [InlineData("Sauce:", true)]
    [InlineData("Notes", false)]
    [InlineData("Mix it. Then bake", false)]
    [InlineData("12", false)]
    public void APartHasAShortName(string name, bool section) => RecipeMethod.IsSection(name).Should().Be(section);

    /// <summary>Law: what is written reads back the same, so an edit on any surface loses nothing.</summary>
    [Fact]
    public void AWrittenMethod_ReadsBackTheSame()
    {
        var text = Gen.OneOf("Mix.", "Bake at 175 C for 40 minutes.", "Add 1 tbsp oil: slowly.", "2 eggs go in.", "Meanwhile: stir", "Serve (hot).", "Keep 3. Discard 4.");
        var step = Gen.Select(text, Gen.OneOf<string?>(null, "Sauce", "Dough, day 1", "To serve"), Gen.Bool, (t, s, e) => new RecipeStep(t, s, e));
        Gen.Select(step.List[1, 12], Gen.OneOf("Keeps 3 days.", "Storage: freeze it.", "Use rice.").List[0, 4]).Sample((steps, notes) =>
        {
            string? part = null;
            var expected = steps.Select(s => s with { Section = part = s.Section ?? part }).ToList();
            var read = RecipeMethod.Read(RecipeMethod.Write(steps, notes));
            read.Steps.Should().Equal(expected);
            read.Notes.Should().Equal(notes);
        }, iter: 2_000);
    }

    [Theory]
    [InlineData("Bake uncovered for 40 to 50 minutes, until golden.", "2400:40 to 50 minutes")]
    [InlineData("Sear 2-3 minutes per side, then rest 10 min.", "120:2-3 minutes per side|600:10 min")]
    [InlineData("Simmer 1 hour 30 minutes.", "5400:1 hour 30 minutes")]
    [InlineData("Simmer for 1 1/2 hours.", "5400:1 1/2 hours")]
    [InlineData("Chill for half an hour.", "1800:half an hour")]
    [InlineData("Microwave 30 seconds and stir.", "30:30 seconds")]
    [InlineData("A 10-minute rest is enough.", "600:10-minute")]
    [InlineData("Keeps up to 3 hours; eat within 2 hours.", "")]
    [InlineData("Marinate for 24 hours.", "")]
    [InlineData("Boil the pasta 1 minute less than the packet says.", "")]
    [InlineData("Heat the oven to 180 C and use 2 hot pans.", "")]
    [InlineData("Add 2 minced cloves and 3 mint leaves.", "")]
    public void AStepsTimesAreFound(string text, string timers) =>
        string.Join('|', StepTimers.Read(text).Select(t => $"{t.Seconds}:{t.Label}")).Should().Be(timers);

    [Fact]
    public void AStepListsTheAmountsItDoesNotGive()
    {
        StepIngredients.Line Line(string text, string name, string? amount, string? section = null) => new(section, name, text, amount);
        var lines = new[]
        {
            Line("800 g chicken breast, cubed", "Chicken breast", "800 g"),
            Line("3 tbsp olive oil", "Olive oil", "3 tbsp"),
            Line("4 garlic cloves", "Garlic", "4 cloves"),
            Line("1 tsp garlic powder", "Garlic powder", "1 tsp"),
            Line("2 tomatoes", "Tomato", "2"),
            Line("salt to taste", "Salt", null),
            Line("Sauce: 200 g Greek yogurt", "Greek yogurt", "200 g", "Sauce"),
            Line("Sauce: 1 tbsp olive oil", "Olive oil", "1 tbsp", "Sauce"),
        };
        var steps = new RecipeStep[]
        {
            new("Season the chicken with salt and garlic."),       // garlic could be the cloves or the powder
            new("Fry it in 2 tbsp of the olive oil."),              // the step gives the amount
            new("Add the tomatoes, then the rest of the chicken."), // the chicken was listed already
            new("Blend the yogurt with the oil.", "Sauce"),
        };

        string.Join(" | ", StepIngredients.Match(steps, lines).Select(uses => string.Join(", ", uses.Select(u => $"{u.Name} {u.Amount}"))))
            .Should().Be("Chicken breast 800 g |  | Tomato 2 | Greek yogurt 200 g, Olive oil 1 tbsp");
    }

    /// <summary>A step that gives an amount in any of these ways needs no line under it, and a verb is no ingredient.</summary>
    [Theory]
    [InlineData("Add 1 tsp each of cumin, paprika and oregano.")]
    [InlineData("Fry it with some of the paprika.")]
    [InlineData("Season with paprika, about 1 tsp.")]
    [InlineData("Air fry without paprika.")]
    [InlineData("Line the tin with baking paper and blend.")]
    public void AStepThatGivesTheAmount_ListsNothing(string step) =>
        StepIngredients.Match([new(step)], [new(null, "Paprika", "1 tsp paprika", "1 tsp"), new(null, "Baking powder", "2 tsp baking powder", "2 tsp"), new(null, "Cheese blend", "98 g cheese blend", "98 g")])
            .Single().Should().BeEmpty();

    [Fact]
    public void ANameMadeOfEverydayWords_IsFoundWhole() =>
        StepIngredients.Match([new("Sift in the baking powder.")], [new(null, "Baking powder", "2 tsp baking powder", "2 tsp")])
            .Single().Should().Equal(new StepIngredient("Baking powder", "2 tsp"));

    [Theory]
    [InlineData("Sauce: 3 tbsp olive oil", "3 tbsp")]
    [InlineData("nutmeg, about 1 tsp in total", "1 tsp")]
    [InlineData("zest and juice, 1 lemon", "1")]
    [InlineData("2 large eggs", "2")]
    [InlineData("garlic, about 3 cloves (est.)", "3 cloves")]
    [InlineData("1 1/2 cups milk", "1 1/2 cups")]
    [InlineData("500 g chickpeas", null)]
    [InlineData("2 x 400 g tins tomatoes", null)]
    [InlineData("salt to taste", null)]
    public void AnAmountKeepsItsKitchenMeasure(string text, string? measure) => IngredientLine.KitchenMeasure(text).Should().Be(measure);
}
