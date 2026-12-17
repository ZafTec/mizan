namespace Mizan.Domain.Entities;

public class Household : ISlugged
{
    public Guid Id { get; set; }

    /// <summary>Names the record in page addresses and links (#279). Set when first saved; kept on rename.</summary>
    public string Slug { get; set; } = string.Empty;

    string? ISlugged.SlugSource => Name;
    string ISlugged.SlugKind => "household";

    public string Name { get; set; } = string.Empty;
    public Guid CreatedBy { get; set; }
    public DateTime CreatedAt { get; set; }

    // Navigation properties
    public virtual ICollection<HouseholdMember> Members { get; set; } = new List<HouseholdMember>();
    public virtual ICollection<Recipe> Recipes { get; set; } = new List<Recipe>();
    public virtual ICollection<ShoppingList> ShoppingLists { get; set; } = new List<ShoppingList>();
}
