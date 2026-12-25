using Mizan.Domain.Entities;
using Mizan.Domain.Planning;
using Mizan.Domain.Pricing;

namespace Mizan.Domain.Recipes;

/// <summary>
/// Recipe nutrition, computed from ingredients rather than stored.
///
/// The recipe_nutrition table held values that drifted the moment an ingredient
/// changed and nobody recalculated - see docs/ARCHITECTURE.md#navigation-and-logging. This is a pure
/// function over the ingredients, so it cannot go stale.
///
/// Ingredient amounts are grams; food macros are per 100 g.
/// </summary>
public readonly record struct RecipeNutritionTotals(
    decimal Calories,
    decimal ProteinGrams,
    decimal CarbsGrams,
    decimal FatGrams,
    decimal FiberGrams)
{
    public decimal ProteinCalorieRatio => Food.ComputeProteinCalorieRatio(Calories, ProteinGrams);

    /// <summary>Per serving, for a recipe divided into <paramref name="servings"/>.</summary>
    public RecipeNutritionTotals PerServing(int servings)
    {
        if (servings <= 1) return this;
        var n = (decimal)servings;
        return new RecipeNutritionTotals(
            Math.Round(Calories / n, 2),
            Math.Round(ProteinGrams / n, 2),
            Math.Round(CarbsGrams / n, 2),
            Math.Round(FatGrams / n, 2),
            Math.Round(FiberGrams / n, 2));
    }

    /// <summary>Per 100 g of finished weight. Used to derive a preparation's food.</summary>
    public RecipeNutritionTotals Per100g(decimal yieldGrams)
    {
        var factor = 100m / yieldGrams;
        return new RecipeNutritionTotals(
            Math.Round(Calories * factor, 2),
            Math.Round(ProteinGrams * factor, 2),
            Math.Round(CarbsGrams * factor, 2),
            Math.Round(FatGrams * factor, 2),
            Math.Round(FiberGrams * factor, 2));
    }
}

public static class RecipeNutritionCalculator
{
    /// <summary>
    /// A line with no food that nobody needs to weigh: no amount ("salt and pepper to
    /// taste"), optional, a teaspoon or a pinch, or only salt or water. It must not block
    /// the measured ingredients. Any other line with an amount but no food is not a note:
    /// its nutrition is real and unknown (<see cref="IngredientLine.IsSeasoning"/>).
    /// </summary>
    public static bool IsUnmeasuredNote(RecipeIngredient ingredient) =>
        !ingredient.FoodId.HasValue && IngredientLine.IsSeasoning(ingredient.IngredientText, ingredient.Amount, ingredient.Unit);

    /// <summary>
    /// Sums the ingredients. An ingredient with no resolvable food contributes
    /// nothing and is reported in <paramref name="unresolved"/> - callers that
    /// need exact figures, such as deriving a preparation, must refuse rather
    /// than publish a total that silently understates. Unmeasured notes are
    /// skipped and reported in <paramref name="unmeasured"/> so callers can
    /// disclose them.
    /// </summary>
    public static RecipeNutritionTotals Sum(
        IEnumerable<RecipeIngredient> ingredients,
        IReadOnlyDictionary<Guid, Food> foodsById,
        out IReadOnlyList<string> unresolved,
        out IReadOnlyList<string> unmeasured)
    {
        decimal calories = 0, protein = 0, carbs = 0, fat = 0, fiber = 0;
        var missing = new List<string>();
        var notes = new List<string>();

        foreach (var ingredient in ingredients)
        {
            if (IsUnmeasuredNote(ingredient))
            {
                notes.Add(ingredient.IngredientText);
                continue;
            }

            if (!ingredient.FoodId.HasValue || !foodsById.TryGetValue(ingredient.FoodId.Value, out var food))
            {
                missing.Add(ingredient.IngredientText);
                continue;
            }

            var line = Line(ingredient, food);
            if (line is not { } counted)
            {
                missing.Add(ingredient.IngredientText);
                continue;
            }
            calories += counted.Calories;
            protein += counted.ProteinGrams;
            carbs += counted.CarbsGrams;
            fat += counted.FatGrams;
            fiber += counted.FiberGrams;
        }

        unresolved = missing;
        unmeasured = notes;
        return new RecipeNutritionTotals(
            Math.Round(calories, 2),
            Math.Round(protein, 2),
            Math.Round(carbs, 2),
            Math.Round(fat, 2),
            Math.Round(fiber, 2));
    }

    /// <summary>
    /// What one measured line adds to the recipe, unrounded, or null when its weight is unknown. The recipe
    /// page shows it beside the line, so a person sees which ingredient carries the energy and the protein.
    /// </summary>
    public static RecipeNutritionTotals? Line(RecipeIngredient ingredient, Food food)
    {
        var grams = Grams(ingredient, food);
        if (!grams.HasValue) return null;
        var scale = grams.Value / 100m;
        return new RecipeNutritionTotals(
            food.CaloriesPer100g * scale,
            food.ProteinPer100g * scale,
            food.CarbsPer100g * scale,
            food.FatPer100g * scale,
            (food.FiberPer100g ?? 0m) * scale);
    }

    /// <summary>Volume and informal measures need a known weight; never guess it.</summary>
    public static decimal? Grams(RecipeIngredient ingredient, Food food)
    {
        if (ingredient.Amount is null or <= 0) return null;
        // A weight is read by the price book's rule, so a recipe, a list and a price agree on "lbs" (#339).
        if (ingredient.Unit is { } unit && ShoppingAmounts.IsWeight(unit)) return PriceUnits.Grams(ingredient.Amount.Value, unit, null);
        var factor = ingredient.Unit?.Trim().ToLowerInvariant() switch
        {
            null or "" => 1m,
            "serving" or "servings" => food.ServingSize,
            _ => 0m
        };
        return factor > 0 ? ingredient.Amount.Value * factor : null;
    }
}
