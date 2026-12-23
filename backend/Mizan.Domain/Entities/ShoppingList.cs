namespace Mizan.Domain.Entities;

public class ShoppingList : ISlugged
{
    public Guid Id { get; set; }

    /// <summary>Names the record in page addresses and links (#279). Set when first saved; kept on rename.</summary>
    public string Slug { get; set; } = string.Empty;

    string? ISlugged.SlugSource => Name;
    string ISlugged.SlugKind => "list";

    public Guid UserId { get; set; }
    public Guid? HouseholdId { get; set; }
    public string? Name { get; set; }

    /// <summary>The plan this list was generated from, when it was.</summary>
    public Guid? MealPlanId { get; set; }
    public DateTime? GeneratedAt { get; set; }

    /// <summary>What the person means to spend on the list, when they said. Never required.</summary>
    public decimal? Budget { get; set; }

    /// <summary>The ISO 4217 currency of <see cref="Budget"/>.</summary>
    public string? BudgetCurrency { get; set; }

    /// <summary>The budget came from the plan, so updating the list from its plan updates it too.</summary>
    public bool BudgetFromPlan { get; set; }

    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }

    // Navigation properties
    public virtual User User { get; set; } = null!;
    public virtual Household? Household { get; set; }
    public virtual MealPlan? MealPlan { get; set; }
    public virtual ICollection<ShoppingListItem> Items { get; set; } = new List<ShoppingListItem>();
}
