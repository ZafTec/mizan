namespace Mizan.Contracts.Planning;

/// <summary>Body of POST /api/ShoppingLists.</summary>
public record CreateShoppingListRequest(string Name, Guid? HouseholdId = null);

/// <summary>Body of PUT /api/ShoppingLists/{id}. Only what is sent changes.</summary>
public record UpdateShoppingListRequest(string? Name = null, ShoppingBudgetRequest? Budget = null);

/// <summary>
/// The list's budget. An amount sets the list's own, in <c>Currency</c> or the price region's; no amount takes it off;
/// <c>FromPlan</c> keeps the budget of the plan the list was made from.
/// </summary>
public record ShoppingBudgetRequest(decimal? Amount = null, string? Currency = null, bool FromPlan = false);

/// <summary>
/// Body of PUT /api/ShoppingLists/items/{itemId}/paid. <c>Price</c> is what the person paid in all, in the price region's currency.
/// <c>Quantity</c> and <c>Unit</c> (g, kg, ml, l, piece and the like) say what they got for it; left out, it is the line's amount, or its whole packs.
/// </summary>
public record PayShoppingListItemRequest(decimal Price, decimal? Quantity = null, string? Unit = null);

/// <summary><c>PricePerKg</c> is null when the amount is not known in grams, so the person's prices did not learn from it; <c>Message</c> then says why.</summary>
public record ShoppingItemPaidResult(decimal Price, string Currency, decimal? PricePerKg, string? Message = null);

/// <summary>Body of POST /api/ShoppingLists/{id}/items. <c>Grams</c> is the weight when it is known; <c>Amount</c> and <c>Unit</c> otherwise.</summary>
public record AddShoppingListItemRequest(
    string ItemName,
    decimal? Amount = null,
    string? Unit = null,
    string? Category = null,
    decimal? Grams = null,
    Guid? FoodId = null,
    Guid? PrepSessionId = null);

/// <summary>Body of PUT /api/ShoppingLists/items/{itemId}. Only the fields that are sent change.</summary>
public record UpdateShoppingListItemRequest
{
    public string? ItemName { get; init; }
    public decimal? Amount { get; init; }
    public string? Unit { get; init; }
    public decimal? Grams { get; init; }
    public string? Category { get; init; }
    public bool? IsChecked { get; init; }

    /// <summary>True when the person has it already, so it is not bought and costs nothing.</summary>
    public bool? HaveAtHome { get; init; }
    public bool? NeedsReview { get; init; }
    public int? SortOrder { get; init; }
}

/// <summary>Body of PATCH /api/ShoppingLists/items/{itemId}/toggle.</summary>
public record ToggleShoppingListItemRequest(bool IsChecked);

/// <summary>A row of GET /api/ShoppingLists.</summary>
[Mizan.Contracts.WebPage(Mizan.Contracts.WebPageAttribute.ShoppingList)]
public record ShoppingListSummaryDto
{
    public Guid Id { get; init; }
    public string Slug { get; init; } = string.Empty;
    public string? Name { get; init; }
    public Guid UserId { get; init; }
    public Guid? HouseholdId { get; init; }
    public Guid? MealPlanId { get; init; }

    /// <summary>The slug of <c>MealPlanId</c>, for its page address (#282).</summary>
    public string? MealPlanSlug { get; init; }
    public DateTime? GeneratedAt { get; init; }
    public int TotalItems { get; init; }
    public int CheckedItems { get; init; }
    public int NeedsReviewCount { get; init; }
    public DateTime CreatedAt { get; init; }
    public DateTime UpdatedAt { get; init; }
}

/// <summary>
/// One line of a list. <c>Cost</c> is its grams at the region's price; null when the line is unpriced, and <c>UnpricedReason</c>
/// says why. When the food is sold in packs, <c>CostToBuy</c> is what whole packs cost (#231).
/// </summary>
public record ShoppingListItemDto
{
    public Guid Id { get; init; }
    public Guid? FoodId { get; init; }
    public string? FoodName { get; init; }
    public string ItemName { get; init; } = string.Empty;
    public decimal? Amount { get; init; }
    public string? Unit { get; init; }
    public decimal? Grams { get; init; }
    public string? Category { get; init; }
    public bool NeedsReview { get; init; }
    public Guid? PrepSessionId { get; init; }
    public string? PrepSessionTitle { get; init; }
    public int SortOrder { get; init; }
    public bool IsChecked { get; init; }

    /// <summary>The person has it at home: it stays on the list and counts for nothing in the costs.</summary>
    public bool HaveAtHome { get; init; }

    /// <summary>What was paid for the line, in <c>PaidCurrency</c>; null until it is entered.</summary>
    public decimal? PaidPrice { get; init; }
    public string? PaidCurrency { get; init; }
    public DateTime? PaidAt { get; init; }
    public decimal? Cost { get; init; }

    /// <summary>The confidence of the price behind <see cref="Cost"/>: Observed, Reported or Estimated.</summary>
    public string? CostConfidence { get; init; }
    public string? UnpricedReason { get; init; }

    /// <summary>What the line costs to buy: whole packs when <c>CostBasis</c> is <c>pack</c>, else the same as <c>Cost</c>. Null when unpriced.</summary>
    public decimal? CostToBuy { get; init; }

    /// <summary>Whole packs to buy; null when no pack size is known.</summary>
    public int? Packs { get; init; }

    /// <summary>Grams in one pack; null when no pack size is known.</summary>
    public decimal? PackGrams { get; init; }

    /// <summary>What one pack costs; null when no pack size is known.</summary>
    public decimal? PackPrice { get; init; }

    /// <summary><c>pack</c> when the cost rounds up to whole packs, <c>amount</c> when it is the exact grams because no pack size is known; null when unpriced.</summary>
    public string? CostBasis { get; init; }

    /// <summary>The amount as a person reads it: "850 g", "1.4 kg", or ounces and pounds in a US region. Null without an amount.</summary>
    public string? AmountText { get; init; }

    /// <summary>Why the line needs a check before shopping; null when it does not.</summary>
    public string? ReviewReason { get; init; }
}

/// <summary>GET /api/ShoppingLists/{id}. Items are ordered by prep session, then by their sort order.</summary>
[Mizan.Contracts.WebPage(Mizan.Contracts.WebPageAttribute.ShoppingList)]
public record ShoppingListDetailDto
{
    public Guid Id { get; init; }
    public string Slug { get; init; } = string.Empty;
    public string? Name { get; init; }
    public Guid UserId { get; init; }
    public Guid? HouseholdId { get; init; }
    public Guid? MealPlanId { get; init; }

    /// <summary>The slug of <c>MealPlanId</c>, for its page address (#282).</summary>
    public string? MealPlanSlug { get; init; }
    public string? MealPlanName { get; init; }
    public DateTime? GeneratedAt { get; init; }
    public List<ShoppingListItemDto> Items { get; init; } = [];
    public int TotalItems { get; init; }
    public int CheckedItems { get; init; }
    public int NeedsReviewCount { get; init; }

    /// <summary>Whether the viewer may change the list: its owner, or a household member allowed to edit lists.</summary>
    public bool CanEdit { get; init; }

    /// <summary>The region's currency the costs are in.</summary>
    public string Currency { get; init; } = string.Empty;

    /// <summary>The priced lines to buy added up, without those at home; null when nothing is priced.</summary>
    public decimal? TotalCost { get; init; }

    /// <summary>Share of lines that carry a price, 0 to 1.</summary>
    public decimal CostCoverage { get; init; }

    /// <summary>The lowest confidence among the prices used; null when nothing is priced.</summary>
    public string? CostConfidence { get; init; }
    public int UnpricedCount { get; init; }

    /// <summary>The priced lines not yet ticked, added up: what is left to spend. Null when nothing is priced.</summary>
    public decimal? RemainingCost { get; init; }

    /// <summary>What the priced lines cost to buy, in whole packs where a pack size is known (#231); null when nothing is priced.</summary>
    public decimal? TotalCostToBuy { get; init; }

    /// <summary>What the priced lines not yet ticked cost to buy; null when nothing is priced.</summary>
    public decimal? RemainingCostToBuy { get; init; }

    /// <summary>The list's budget; null when it has none.</summary>
    public decimal? Budget { get; init; }
    public string? BudgetCurrency { get; init; }

    /// <summary>True when the budget is the plan's and changes with it.</summary>
    public bool BudgetFromPlan { get; init; }

    /// <summary>What was entered as paid so far.</summary>
    public decimal PaidTotal { get; init; }

    /// <summary>What the whole list comes to: what was paid, and the expected cost of the rest. Null when nothing is priced or paid.</summary>
    public decimal? ExpectedTotal { get; init; }

    /// <summary>The budget less <c>ExpectedTotal</c>, below zero when over; null without a budget in the list's currency.</summary>
    public decimal? BudgetLeft { get; init; }

    /// <summary><c>ExpectedTotal</c> as a share of the budget, 1 when all of it is used.</summary>
    public decimal? BudgetShare { get; init; }
    public bool OverBudget { get; init; }

    /// <summary>How many lines are at home already.</summary>
    public int AtHomeItems { get; init; }

    /// <summary>True when the plan's entries changed after the list was made from it, so the list may be out of date.</summary>
    public bool PlanChangedSince { get; init; }
    public DateTime CreatedAt { get; init; }
    public DateTime UpdatedAt { get; init; }
}

public record ShoppingListCreatedResult(Guid Id);

public record ShoppingListItemCreatedResult(Guid Id);

public record ClearCheckedResult(int Removed);
