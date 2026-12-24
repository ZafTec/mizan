namespace Mizan.Domain.Entities;

/// <summary>Where a recipe comes from: the video, the page or the document (#356). A recipe has none, one or several.</summary>
public class RecipeSource
{
    public Guid Id { get; set; }
    public Guid RecipeId { get; set; }

    /// <summary>An http or https address, cleaned by <see cref="Recipes.RecipeSourceRules.Clean"/>.</summary>
    public string Url { get; set; } = string.Empty;

    /// <summary>Who made it, as the person wrote it; null shows the site's name alone.</summary>
    public string? Label { get; set; }
    public int SortOrder { get; set; }

    public virtual Recipe Recipe { get; set; } = null!;
}
