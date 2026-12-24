using CsCheck;
using FluentAssertions;
using Mizan.Domain.Entities;
using Mizan.Domain.Recipes;
using Xunit;

namespace Mizan.Tests.PlanningRules;

/// <summary>#355, #357: an ingredient line is read into its part, its name, its amount and its note.</summary>
public class IngredientLineTests
{
    public static TheoryData<string, string?, string, decimal?, string?, string?> Lines => new()
    {
        // text -> section, name, amount, unit, note
        { "500 g chickpeas", null, "Chickpeas", 500m, "g", null },
        { "1700g lean top round steak", null, "Lean top round steak", 1700m, "g", null },
        { "1,700 g top round", null, "Top round", 1700m, "g", null },
        { "1,5 kg potatoes", null, "Potatoes", 1.5m, "kg", null },
        { "2 lb 96/4 lean ground beef", null, "96/4 lean ground beef", 2m, "lb", null },
        { "1 lb (450 g) ground beef 85/15", null, "Ground beef 85/15", 450m, "g", null },
        { "2 cups (240 g) flour", null, "Flour", 240m, "g", null },
        { "1 lemon (50g)", null, "Lemon", 50m, "g", null },
        // Each can, or both? The weight is not guessed.
        { "2 cans (400 g) black beans", null, "(400 g) black beans", 2m, "can", null },
        { "2 x 400 g tins tomatoes", null, "Tins tomatoes", 800m, "g", null },
        { "1/2 cup white wine vinegar", null, "White wine vinegar", 0.5m, "cup", null },
        { "1 1/2 tbsp olive oil", null, "Olive oil", 1.5m, "tbsp", null },
        { "½ onion, diced", null, "Onion, diced", 0.5m, "piece", null },
        { "2 to 3 tablespoons of honey", null, "Honey", 2m, "tbsp", null },
        { "2 eggs", null, "Eggs", 2m, "piece", null },
        { "about 2 tbsp tomato paste", null, "Tomato paste", 2m, "tbsp", null },
        { "Garlic sauce: 1/2 cup mayonnaise", "Garlic sauce", "Mayonnaise", 0.5m, "cup", null },
        { "Tuna salad: red onion, 45 g (est.)", "Tuna salad", "Red onion", 45m, "g", null },
        { "Greek yogurt, about 170 g (est.)", null, "Greek yogurt", 170m, "g", null },
        { "Pita bread, 4 pitas (est.)", null, "Pita bread", 4m, "piece", null },
        { "Honey: 1 tbsp", null, "Honey", 1m, "tbsp", null },
        { "Tomato sauce: salt and black pepper, to taste", "Tomato sauce", "Salt and black pepper", null, null, "To taste" },
        { "sauce: water as needed to thin", "sauce", "Water to thin", null, null, "As needed" },
        { "2 tbsp peanuts (optional)", null, "Peanuts", 2m, "tbsp", "Optional" },
        { "salt and pepper", null, "Salt and pepper", null, null, null },
        { "Optional toppings: cilantro, lime wedges", "Optional toppings", "Cilantro, lime wedges", null, null, "Optional" },
        { "parsley, chopped (garnish, optional)", null, "Parsley, chopped (garnish)", null, null, "Optional" },
        { "cheese slices (optional, not in macros)", null, "Cheese slices (not in macros)", null, null, "Optional" },
        { "80/20 ground beef", null, "80/20 ground beef", null, null, null },
        { "2% milk", null, "2% milk", null, null, null },
        { "a bit of everything", null, "A bit of everything", null, null, null },
        { "chives to finish", null, "Chives to finish", null, null, null },
    };

    [Theory]
    [MemberData(nameof(Lines))]
    public void ALineIsReadIntoItsParts(string text, string? section, string name, decimal? amount, string? unit, string? note)
    {
        IngredientLine.Read(text).Should().Be(new IngredientLine(section, name, amount, unit, note));
    }

    [Theory]
    [InlineData("500 g chickpeas", null, null, 500, "g")]
    [InlineData("500 g chickpeas", 250, "g", 250, "g")] // the amount given apart from the words wins
    [InlineData("salt to taste, about 1 tsp", null, null, null, null)]
    [InlineData("2 tbsp peanuts, optional", null, null, 2, "tbsp")]
    public void TheAmountInTheWordsIsStored_WhenNoneIsGivenApart(string text, int? amount, string? unit, int? stored, string? storedUnit)
    {
        IngredientLine.Measure(text, amount, unit).Should().Be(((decimal?)stored, storedUnit));
    }

    [Theory]
    [InlineData("salt and pepper", null, null, true)]
    [InlineData("1 tsp paprika", 1, "tsp", true)]
    [InlineData("2 cups cold water", 2, "cup", true)]
    [InlineData("10 g salt", 10, "g", true)]
    [InlineData("2 tbsp peanuts, optional", 2, "tbsp", true)]
    [InlineData("2 tbsp olive oil", 2, "tbsp", false)]
    [InlineData("500 g chickpeas", 500, "g", false)]
    [InlineData("2 eggs", 2, "piece", false)]
    public void OnlyASeasoningMayGoWithoutAFood(string text, int? amount, string? unit, bool seasoning)
    {
        IngredientLine.IsSeasoning(text, amount, unit).Should().Be(seasoning);
        RecipeNutritionCalculator.IsUnmeasuredNote(new RecipeIngredient { IngredientText = text, Amount = amount, Unit = unit }).Should().Be(seasoning);
        RecipeNutritionCalculator.IsUnmeasuredNote(new RecipeIngredient { FoodId = Guid.NewGuid(), IngredientText = text, Amount = amount, Unit = unit })
            .Should().BeFalse("a line with a food counts");
    }

    [Theory]
    [InlineData("salt and pepper", null, "To taste")]
    [InlineData("cooking spray", null, "As needed")]
    [InlineData("lemon wedges, to garnish", null, "As needed")]
    [InlineData("500 g chickpeas", null, null)] // saved before amounts were read: still not "to taste"
    [InlineData("chickpeas", 500, null)]
    [InlineData("2 tbsp peanuts (optional)", 2, "Optional")]
    public void ToTasteIsLeftForWhatNobodyMeasures(string text, int? amount, string? note)
    {
        IngredientLine.Read(text).NoteFor(amount).Should().Be(note);
    }

    [Theory]
    [InlineData("500 g cooked chicken breast", "Chicken breast (cooked)", null)]
    [InlineData("3 tomatoes", "Tomato", "3 tomatoes")]
    [InlineData("Tomato sauce: 1 tbsp olive oil", "Olive oil", "1 tbsp")]
    [InlineData("cilantro, 1/2 cup (est.)", "Cilantro, fresh", "1/2 cup (est.)")]
    [InlineData("80 g white onion, chopped", "Onion", "White onion, chopped")]
    [InlineData("350 g whipping cream (ganache)", "Heavy cream", "Whipping cream (ganache)")]
    [InlineData("sauce: Greek yogurt, about 170 g (est.)", "Greek yogurt, nonfat", null)]
    [InlineData("1 lb (450 g) ground beef 85/15", "Beef mince", "Ground beef 85/15")]
    [InlineData("Salt, 2 tbsp / 36 g", "Salt", "2 tbsp / 36 g")]
    [InlineData("25 g cotija cheese", "Cotija cheese", null)]
    public void TheDetailSaysWhatTheFoodsNameDoesNot(string text, string food, string? detail)
    {
        IngredientLine.Detail(text, food).Should().Be(detail);
    }

    [Fact]
    public void ARemarkInBracketsDoesNotSplitAPart()
    {
        IngredientLine.Sections(["1 egg", "baharat (2 tbsp in all): 1/2 tsp curry powder", "Baharat: 1/2 tsp allspice", "Sauce: 1 lemon"])
            .Should().Equal(null, "Baharat (2 tbsp in all)", "Baharat (2 tbsp in all)", "Sauce");
    }

    /// <summary>Whatever amount, unit and part a line is written with, they are read back, and storing it twice changes nothing.</summary>
    [Fact]
    public void AWrittenAmountIsAlwaysReadBack()
    {
        Gen.Select(
                Gen.Int[1, 500_000],
                Pick<string>("g", "kg", "oz", "lb", "ml", "cup", "tbsp", "tsp", "clove", "slice"),
                Pick<string>("chickpeas", "olive oil", "red onion, finely diced", "goat cheese", "ghee"),
                Pick<string?>(null, "Sauce", "For the dough"))
            .Sample((hundredths, unit, name, section) =>
            {
                var amount = hundredths / 100m;
                var text = FormattableString.Invariant($"{(section is null ? "" : section + ": ")}{amount:0.##} {unit} {name}");
                var line = IngredientLine.Read(text);
                return line.Amount == amount && line.Unit == unit && line.Section == section
                    && string.Equals(line.Name, name, StringComparison.OrdinalIgnoreCase)
                    && IngredientLine.Measure(text, line.Amount, line.Unit) == (line.Amount, line.Unit);
            });
    }

    private static Gen<T> Pick<T>(params T[] values) => Gen.Int[0, values.Length - 1].Select(i => values[i]);

    /// <summary>No line, however odd, makes the reader fail, lose its name or invent an amount without a digit.</summary>
    [Fact]
    public void AnyTextIsRead()
    {
        Gen.String[Gen.Char["0123456789 ./,()½-:gkcupsaltx×~é\n"], 0, 60].Sample(text =>
        {
            var line = IngredientLine.Read(text);
            IngredientLine.Detail(text, "Salt");
            return line.Amount is null or > 0 && (text.Any(c => char.IsDigit(c) || c == '½') || line.Amount is null);
        });
    }
}
