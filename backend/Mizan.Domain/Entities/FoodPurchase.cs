namespace Mizan.Domain.Entities;

/// <summary>
/// What one person paid for one food. It prices that person's own plans and lists before any shop's
/// price does. Nobody else sees it: administrators see only how many people paid for a food and the
/// middle price (docs/PLANNING.md#prices).
/// </summary>
public class FoodPurchase
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public Guid FoodId { get; set; }
    public string RegionCode { get; set; } = string.Empty;

    /// <summary>What <see cref="Quantity"/> <see cref="Unit"/> cost, in the region's currency.</summary>
    public decimal Price { get; set; }
    public decimal Quantity { get; set; }

    /// <summary>A <see cref="Pricing.PriceUnits"/> value.</summary>
    public string Unit { get; set; } = Pricing.PriceUnits.Gram;

    /// <summary>The same purchase per kilogram, worked out from the food when it was entered.</summary>
    public decimal PricePerKg { get; set; }

    /// <summary>The list line it was entered on, while that line exists.</summary>
    public Guid? ShoppingListItemId { get; set; }

    public DateTime PaidAt { get; set; }
    public DateTime CreatedAt { get; set; }

    public virtual User User { get; set; } = null!;
    public virtual Food Food { get; set; } = null!;
    public virtual PriceRegion Region { get; set; } = null!;
    public virtual ShoppingListItem? ShoppingListItem { get; set; }
}
