namespace Mizan.Contracts.Recipes;

/// <summary>Promote a logged meal, retaining quantities and explicit missing weights.</summary>
public record PromoteMealToRecipeRequest(
    DateOnly EntryDate,
    string MealType,
    string Title,
    Guid? HouseholdId = null,
    Dictionary<Guid, decimal>? RecipeYields = null,
    Dictionary<Guid, decimal>? EntryWeightsGrams = null);

/// <summary>
/// One line of a recipe. FoodId links it to the database so the recipe's
/// nutrition can be computed. With no Amount, the one written in IngredientText
/// ("500 g chickpeas") is used; a line with neither means "a pinch of salt" and
/// contributes nothing to the totals. "Garlic sauce: 1 tbsp mayonnaise" puts the
/// line under a heading.
/// </summary>
public record CreateRecipeIngredientDto
{
    public Guid? FoodId { get; init; }
    public string IngredientText { get; init; } = string.Empty;
    public decimal? Amount { get; init; }
    public string? Unit { get; init; }
}

/// <summary>
/// Where a recipe comes from: a video, a page or a document. Send <see cref="Url"/> and, if known, who made it as
/// <see cref="Label"/>. The API fills in the site.
/// </summary>
public record RecipeSourceDto
{
    public string Url { get; init; } = string.Empty;

    /// <summary>Who made it, e.g. "Cooking from Spain (@cookingfromspain)".</summary>
    public string? Label { get; init; }

    /// <summary>Read only. The site's key, for its icon: youtube, instagram, tiktok, facebook, pinterest, x, google-docs or web.</summary>
    public string? Site { get; init; }

    /// <summary>Read only. The site's name: "YouTube", or the host of any other page.</summary>
    public string? SiteName { get; init; }
}

/// <summary>One step of a recipe's method.</summary>
public record RecipeStepInput
{
    /// <summary>One action, with the amounts it needs: "Fry 2 cloves of garlic in 1 tbsp olive oil for 1 minute."</summary>
    public string Text { get; init; } = string.Empty;

    /// <summary>The part it belongs to, such as "Sauce"; the ingredients use the same names. Left out, it joins the part of the step before it.</summary>
    public string? Section { get; init; }

    /// <summary>True when nobody gave this step and it is a guess. It is shown with the step.</summary>
    public bool Estimated { get; init; }
}

/// <summary>A request that carries a recipe's method as steps and notes.</summary>
public interface IRecipeMethodRequest
{
    List<RecipeStepInput>? Steps { get; }
    List<string>? Notes { get; }
}

/// <summary>Body of PUT /api/Recipes/{id}/steps: the method alone. Nothing else about the recipe changes.</summary>
public record SetRecipeStepsRequest : IRecipeMethodRequest
{
    /// <summary>The new list of steps. Left out, the steps stay; an empty list removes them.</summary>
    public List<RecipeStepInput>? Steps { get; init; }

    /// <summary>What is not a step, such as how long it keeps. Left out, the notes stay; an empty list removes them.</summary>
    public List<string>? Notes { get; init; }
}

/// <summary>Body of POST /api/Recipes.</summary>
public record CreateRecipeRequest : IRecipeMethodRequest
{
    public string Title { get; init; } = string.Empty;
    public string? Description { get; init; }

    /// <summary>The method as text, one step per line (docs/ARCHITECTURE.md#recipe-steps). <see cref="Steps"/> takes its place.</summary>
    public string? Instructions { get; init; }

    /// <summary>The method as steps. Optional.</summary>
    public List<RecipeStepInput>? Steps { get; init; }

    /// <summary>What is not a step, such as how long it keeps. Optional.</summary>
    public List<string>? Notes { get; init; }

    public int Servings { get; init; } = 1;
    public int? PrepTimeMinutes { get; init; }
    public int? CookTimeMinutes { get; init; }
    public string? ImageUrl { get; init; }
    public bool IsPublic { get; init; }
    public Guid? HouseholdId { get; init; }
    public List<CreateRecipeIngredientDto> Ingredients { get; init; } = new();

    /// <summary>Where the recipe comes from, in order. Optional.</summary>
    public List<RecipeSourceDto>? Sources { get; init; }

    /// <summary>
    /// Nutrition per serving as the person states it (from a label or the recipe's source). It is kept
    /// and shown only while the ingredients cannot be summed; once every measured line is linked to a
    /// food, the calculation replaces it. The recipe then says its nutrition is "retained".
    /// </summary>
    public StatedRecipeNutrition? StatedNutritionPerServing { get; init; }
}

/// <summary>Nutrition per serving that a person states for a recipe.</summary>
public record StatedRecipeNutrition
{
    public decimal Calories { get; init; }
    public decimal ProteinGrams { get; init; }
    public decimal CarbsGrams { get; init; }
    public decimal FatGrams { get; init; }
    public decimal? FiberGrams { get; init; }
}

/// <summary>Body of PUT /api/Recipes/{id}.</summary>
public record UpdateRecipeRequest : IRecipeMethodRequest
{
    public Guid Id { get; init; }
    public string Title { get; init; } = string.Empty;
    public string? Description { get; init; }

    /// <summary>
    /// The method as text, one step per line (docs/ARCHITECTURE.md#recipe-steps). Left out, the method stays as it
    /// is; an empty text removes it.
    /// </summary>
    public string? Instructions { get; init; }

    /// <summary>The new list of steps, in place of <see cref="Instructions"/>. Left out, the steps stay; an empty list removes them.</summary>
    public List<RecipeStepInput>? Steps { get; init; }

    /// <summary>The new list of notes. Left out, the notes stay; an empty list removes them.</summary>
    public List<string>? Notes { get; init; }

    public int Servings { get; init; } = 1;
    public int? PrepTimeMinutes { get; init; }
    public int? CookTimeMinutes { get; init; }
    public string? ImageUrl { get; init; }
    public bool IsPublic { get; init; }
    public List<CreateRecipeIngredientDto> Ingredients { get; init; } = new();

    /// <summary>The new list of sources. Left out, the sources stay as they are; an empty list removes them.</summary>
    public List<RecipeSourceDto>? Sources { get; init; }

    /// <summary>
    /// New stated nutrition per serving, replacing what the recipe carries. Left out, the stated
    /// nutrition stays as it is through the edit; it is the person's word, not the ingredients'.
    /// </summary>
    public StatedRecipeNutrition? StatedNutritionPerServing { get; init; }

    /// <summary>True removes the stated nutrition, so the recipe shows only what its ingredients sum to.</summary>
    public bool ClearStatedNutrition { get; init; }
}
