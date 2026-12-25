namespace Mizan.Domain.Entities;

public class Recipe : ISlugged
{
    public Guid Id { get; set; }

    /// <summary>Names the record in page addresses and links (#279). Set when first saved; kept on rename.</summary>
    public string Slug { get; set; } = string.Empty;

    string? ISlugged.SlugSource => Title;
    string ISlugged.SlugKind => "recipe";

    public Guid? UserId { get; set; }
    public Guid? HouseholdId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }

    /// <summary>
    /// The method, one step per line, read and written by <see cref="Recipes.RecipeMethod"/> - see
    /// docs/ARCHITECTURE.md#recipe-steps. It replaced the recipe_instructions table: ordered rows
    /// bought nothing that lines in one column do not.
    /// </summary>
    public string? Instructions { get; set; }
    public int Servings { get; set; } = 1;

    /// <summary>
    /// A preparation is a recipe you make in batch and use as an ingredient -
    /// homemade mayonnaise, a spice blend. Promoting one derives a Food whose
    /// macros are snapshotted at that moment, which is why recipes never need
    /// to reference each other and cycles are impossible. See §4.
    /// </summary>
    public bool IsPreparation { get; set; }

    /// <summary>
    /// Total finished weight in grams. Required to derive per-100g macros -
    /// "serves 4" cannot be converted without it.
    /// </summary>
    public decimal? YieldGrams { get; set; }
    public int? PrepTimeMinutes { get; set; }
    public int? CookTimeMinutes { get; set; }
    public string? ImageUrl { get; set; }
    public bool IsPublic { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }

    // Navigation properties
    public virtual User? User { get; set; }
    public virtual Household? Household { get; set; }
    public virtual ICollection<RecipeIngredient> Ingredients { get; set; } = new List<RecipeIngredient>();
    public virtual ICollection<RecipeSource> Sources { get; set; } = new List<RecipeSource>();
    public virtual ICollection<PlanEntry> PlanEntries { get; set; } = new List<PlanEntry>();
    public virtual ICollection<FoodDiaryEntry> DiaryEntries { get; set; } = new List<FoodDiaryEntry>();
}
