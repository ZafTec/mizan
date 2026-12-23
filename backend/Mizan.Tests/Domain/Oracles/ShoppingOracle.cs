using CsCheck;
using FluentAssertions;
using Mizan.Domain.Entities;
using Mizan.Domain.Planning;
using Mizan.Domain.Pricing;
using Mizan.Domain.Recipes;
using Xunit;
using static Mizan.Tests.PlanningRules.PlanFixtures;

namespace Mizan.Tests.Oracles;

/// <summary>Laws of the shopping list and its cost, checked over generated plans (README, "Laws").</summary>
public class ShoppingOracle
{
    /// <summary>A decimal with <paramref name="places"/> places between two whole numbers.</summary>
    private static Gen<decimal> Amount(int min, int max, int places)
    {
        var scale = (int)Math.Pow(10, places);
        return Gen.Int[min * scale, max * scale].Select(i => (decimal)i / scale);
    }

    /// <summary>
    /// The packs bought hold what the plan uses, and one pack fewer would not. The rule forgives a thousandth of a
    /// pack, so a sum of fractions does not buy a second bag; it never forgives the whole purchase.
    /// </summary>
    [Fact]
    public void WholePacks_AreEnough_AndNeverOneTooMany()
    {
        Gen.Select(Amount(0, 20_000, 1).Where(g => g > 0), Amount(1, 25_000, 0), Amount(0, 500, 2)).Sample((grams, pack, price) =>
        {
            var line = PackCost.For(grams, price / pack, pack, price);

            line.Basis.Should().Be(CostBasis.Pack);
            line.Packs.Should().BeGreaterThanOrEqualTo(1, "something is needed, so something is bought");
            (line.Packs!.Value * pack).Should().BeGreaterThanOrEqualTo(grams - pack / 1000m);
            ((line.Packs.Value - 1) * pack).Should().BeLessThan(grams);
            line.ToBuy.Should().Be(Math.Round(line.Packs.Value * price, 2));
        }, iter: 20_000);
    }

    private sealed record Use(int Food, decimal Grams, int Servings, decimal Eaten, int Session, bool ViaRecipe);

    /// <summary>
    /// Whatever the plan's order, recipes and prep sessions, each food's lines add up to the grams the plan eats, and
    /// a food the plan uses never reads as nothing. The model is a plain sum per food, without buckets.
    /// </summary>
    [Fact]
    public void TheList_HoldsWhatThePlanEats_InAnyOrder()
    {
        Food[] foods = [Food("Teff"), Food("Lentils"), Food("Berbere"), Food("Saffron")];
        Guid?[] sessions = [null, Guid.NewGuid(), Guid.NewGuid()];
        var use = Gen.Select(Gen.Int[0, foods.Length - 1], Amount(0, 900, 1).Where(g => g > 0), Gen.Int[1, 8], Gen.Int[1, 16], Gen.Int[0, 2], Gen.Bool,
            (food, grams, servings, quarters, session, recipe) => new Use(food, grams, servings, quarters / 4m, session, recipe));

        Gen.Select(use.Array[1, 12], Gen.Int).Sample((uses, seed) =>
        {
            var recipes = new List<Recipe>();
            var eaten = new Dictionary<Guid, decimal>();
            var entries = new List<PlanEntry>();
            foreach (var u in uses)
            {
                var food = foods[u.Food];
                if (u.ViaRecipe)
                {
                    var recipe = Recipe($"R{recipes.Count}", u.Servings, Line(food, u.Grams, "g"));
                    recipes.Add(recipe);
                    entries.Add(RecipeEntry(recipe, u.Eaten, session: sessions[u.Session]));
                    eaten[food.Id] = eaten.GetValueOrDefault(food.Id) + u.Grams * u.Eaten / u.Servings;
                }
                else
                {
                    entries.Add(FoodEntry(food, u.Grams, session: sessions[u.Session]));
                    eaten[food.Id] = eaten.GetValueOrDefault(food.Id) + u.Grams;
                }
            }

            var list = ShoppingAggregator.Aggregate(entries, Recipes([.. recipes]), Foods(foods));

            list.Should().OnlyContain(i => i.Grams > 0 && !i.NeedsReview);
            list.Sum(i => i.Sources).Should().Be(uses.Length);
            foreach (var (id, grams) in eaten)
            {
                var lines = list.Where(i => i.FoodId == id).ToList();
                // Each line is rounded to a whole gram, up to one when it is less.
                lines.Sum(i => i.Grams!.Value).Should().BeApproximately(grams, lines.Count);
            }

            var shuffled = entries.ToArray();
            new Random(seed).Shuffle(shuffled);
            ShoppingAggregator.Aggregate(shuffled, Recipes([.. recipes]), Foods(foods)).Should().BeEquivalentTo(list);
        }, iter: 3_000);
    }

    /// <summary>One weight is one weight: every spelling the price book reads as a weight means the same grams in a recipe.</summary>
    [Fact]
    public void ARecipe_ReadsEveryWeightThePriceBookReads()
    {
        string[] spellings = ["g", "gram", "grams", "kg", "kilogram", "kilograms", "oz", "ounce", "ounces", "lb", "lbs", "pound", "pounds"];
        var food = Food("Chicken");
        Gen.Select(Gen.OneOf(spellings), Amount(0, 50, 2).Where(a => a > 0), Gen.Bool).Sample((unit, amount, upper) =>
        {
            var written = upper ? $" {unit.ToUpperInvariant()} " : unit;
            RecipeNutritionCalculator.Grams(Line(food, amount, written), food).Should().Be(PriceUnits.Grams(amount, written, null));
        }, iter: 2_000);
    }
}
