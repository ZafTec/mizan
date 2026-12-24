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

/// <summary>Body of POST /api/Recipes.</summary>
public record CreateRecipeRequest
{
    public string Title { get; init; } = string.Empty;
    public string? Description { get; init; }

    /// <summary>Free text. Was an ordered table; see docs/ARCHITECTURE.md#navigation-and-logging.</summary>
    public string? Instructions { get; init; }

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
public record UpdateRecipeRequest
{
    public Guid Id { get; init; }
    public string Title { get; init; } = string.Empty;
    public string? Description { get; init; }

    /// <summary>Free text. Was an ordered table; see docs/ARCHITECTURE.md#navigation-and-logging.</summary>
    public string? Instructions { get; init; }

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
