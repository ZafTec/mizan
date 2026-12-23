namespace Mizan.Contracts.Planning;

/// <summary>Nutrition of one entry or one day. Code computes it; nothing on the wire is trusted back.</summary>
public record EntryNutritionDto(
    decimal Calories,
    decimal ProteinGrams,
    decimal CarbsGrams,
    decimal FatGrams,
    decimal FiberGrams);

/// <summary>One way a plan breaks its rules. The same list on every surface.</summary>
public record PlanViolationDto(int? DayIndex, string? Slot, string Rule, string Message);

public record PrepSessionDto(Guid Id, int DayIndex, DateOnly? Date, string Title, string? Notes, int EntryCount);

/// <summary>
/// One entry as every surface shows it. <c>Nutrition</c> is null when it cannot
/// be resolved (a text line, a recipe without summable ingredients).
/// <c>Logged</c> says whether the viewer's diary already has a row from this
/// entry for its date. <c>Cost</c> is what the entry's food, or its recipe's
/// ingredients, cost in the viewer's region; null when nothing in it is priced.
/// </summary>
public record PlanEntryDto
{
    public Guid Id { get; init; }
    public int DayIndex { get; init; }
    public DateOnly? Date { get; init; }
    public string Slot { get; init; } = string.Empty;
    public string Kind { get; init; } = string.Empty;
    public Guid? RecipeId { get; init; }
    public string? RecipeTitle { get; init; }
    public string? RecipeImageUrl { get; init; }
    public decimal? Servings { get; init; }
    public Guid? FoodId { get; init; }
    public string? FoodName { get; init; }
    public decimal? Grams { get; init; }
    public string? Text { get; init; }
    public string? Notes { get; init; }
    public int SortOrder { get; init; }
    public Guid? PrepSessionId { get; init; }
    public EntryNutritionDto? Nutrition { get; init; }
    public bool Logged { get; init; }
    public decimal? Cost { get; init; }
}

/// <summary>One slot of a day: its entries in order and their total, which code computes like the day's.</summary>
public record PlanSlotDto(string Slot, List<PlanEntryDto> Entries, EntryNutritionDto Totals);

/// <summary>One day of a plan: its slots, its totals, and the violations that belong to it.</summary>
public record PlanDayDto
{
    public int DayIndex { get; init; }
    public DateOnly? Date { get; init; }
    public List<PlanSlotDto> Slots { get; init; } = [];
    public EntryNutritionDto Totals { get; init; } = new(0, 0, 0, 0, 0);
    public int UnresolvedCount { get; init; }
    public int EntryCount { get; init; }
    public int LoggedCount { get; init; }
    public List<PlanViolationDto> Violations { get; init; } = [];

    /// <summary>The day's priced items added up, in the viewer's region currency; null when nothing is priced.</summary>
    public decimal? Cost { get; init; }

    /// <summary>True when <c>Cost</c> is over <c>Rules.DailyBudget</c>; null without a daily budget, a cost, or when the budget is in another currency.</summary>
    public bool? OverBudget { get; init; }
}

/// <summary>A shopping line that has no cost, and why: no food linked, no weight, or no price in the region.</summary>
public record UnpricedItemDto(string Name, Guid? FoodId, string Reason, string? FoodSlug = null);

/// <summary>A row of GET /api/MealPlans. <c>Kind</c> and <c>Status</c> travel as names.</summary>
[Mizan.Contracts.WebPage(Mizan.Contracts.WebPageAttribute.MealPlan)]
public record MealPlanSummaryDto
{
    public Guid Id { get; init; }
    public string Slug { get; init; } = string.Empty;
    public string? Name { get; init; }
    public string? Description { get; init; }
    public string Kind { get; init; } = "Personal";
    public string Status { get; init; } = "Active";
    public DateOnly? StartDate { get; init; }
    public DateOnly? EndDate { get; init; }
    public int DurationDays { get; init; }
    public Guid? UserId { get; init; }
    public Guid? HouseholdId { get; init; }
    public Guid? AuthoredByUserId { get; init; }
    public string? AuthoredByName { get; init; }
    public int EntryCount { get; init; }
    public bool HasRules { get; init; }

    /// <summary>Set on a draft the assistant generated.</summary>
    public PlanGenerationDto? GeneratedFrom { get; init; }
    public DateTime CreatedAt { get; init; }
    public DateTime UpdatedAt { get; init; }
}

/// <summary>GET /api/MealPlans/{id}: the plan with its days, sessions, totals and violations.</summary>
[Mizan.Contracts.WebPage(Mizan.Contracts.WebPageAttribute.MealPlan)]
public record MealPlanDetailDto
{
    public Guid Id { get; init; }
    public string Slug { get; init; } = string.Empty;
    public string? Name { get; init; }
    public string? Description { get; init; }
    public string Kind { get; init; } = "Personal";
    public string Status { get; init; } = "Active";
    public DateOnly? StartDate { get; init; }
    public DateOnly? EndDate { get; init; }
    public int DurationDays { get; init; }
    public Guid? UserId { get; init; }
    public Guid? HouseholdId { get; init; }
    public Guid? AuthoredByUserId { get; init; }
    public string? AuthoredByName { get; init; }
    public PlanRulesDto Rules { get; init; } = new();

    /// <summary>The daily targets the plan is held to: the typed rules after the macro mode and the owner's goal.</summary>
    public PlanTargetsDto EffectiveTargets { get; init; } = new();
    public List<PlanDayDto> Days { get; init; } = [];
    public List<PrepSessionDto> PrepSessions { get; init; } = [];
    public List<PlanViolationDto> Violations { get; init; } = [];
    public int EntryCount { get; init; }
    public int LoggedCount { get; init; }

    /// <summary>Whether the viewer may change entries, sessions and rules.</summary>
    public bool CanEdit { get; init; }

    /// <summary>The region's currency the costs are in.</summary>
    public string Currency { get; init; } = string.Empty;

    /// <summary>The plan's priced items added up over its whole length; null when nothing is priced.</summary>
    public decimal? TotalCost { get; init; }

    /// <summary>
    /// What the plan's shopping costs, in whole packs where a pack size is known (#231); null when nothing is priced.
    /// <c>TotalCost</c> is what the amounts used cost, and budgets compare with that.
    /// </summary>
    public decimal? TotalCostToBuy { get; init; }

    /// <summary>The total scaled to seven days, so it compares with <c>Rules.WeeklyBudget</c>; null when nothing is priced.</summary>
    public decimal? WeeklyCost { get; init; }

    /// <summary>True when the weekly cost is over the budget; null without a budget, a cost, or when the budget is in another currency.</summary>
    public bool? OverBudget { get; init; }

    /// <summary>Share of shopping lines that carry a price, 0 to 1.</summary>
    public decimal CostCoverage { get; init; }

    /// <summary>The lowest confidence among the prices used: Observed, Reported or Estimated. Null when nothing is priced.</summary>
    public string? CostConfidence { get; init; }

    /// <summary>The lines left out of the cost.</summary>
    public List<UnpricedItemDto> UnpricedItems { get; init; } = [];

    /// <summary>Set on a draft the assistant generated: prompt version, model and budget ceiling.</summary>
    public PlanGenerationDto? GeneratedFrom { get; init; }

    /// <summary>The newest shopping list made from this plan that the viewer can see; null when there is none.</summary>
    public Guid? ShoppingListId { get; init; }

    /// <summary>The slug of <c>ShoppingListId</c>, for its page address (#283).</summary>
    public string? ShoppingListSlug { get; init; }

    public DateTime CreatedAt { get; init; }
    public DateTime UpdatedAt { get; init; }
}

/// <summary>GET /api/MealPlans/day: the active plan's day for a date, in the same entry shape as the plan.</summary>
public record PlanDayViewDto
{
    public Guid PlanId { get; init; }

    /// <summary>The plan's slug, for its page address (#282).</summary>
    public string PlanSlug { get; init; } = string.Empty;
    public string? PlanName { get; init; }
    public DateOnly Date { get; init; }
    public PlanDayDto Day { get; init; } = new();
    public PlanRulesDto Rules { get; init; } = new();

    /// <summary>The daily targets the day is held to, as on the plan.</summary>
    public PlanTargetsDto EffectiveTargets { get; init; } = new();

    /// <summary>The currency of <c>Day.Cost</c> and the entry costs.</summary>
    public string Currency { get; init; } = string.Empty;
}

/// <summary>A row of GET /api/MealPlans/templates. <c>Global</c> templates belong to no one and are visible to everyone.</summary>
public record TemplateDto
{
    public Guid Id { get; init; }
    public string Slug { get; init; } = string.Empty;
    public string? Name { get; init; }
    public string? Description { get; init; }
    public int DurationDays { get; init; }
    public bool Global { get; init; }
    public Guid? OwnerId { get; init; }
    public int EntryCount { get; init; }
    public PlanRulesDto Rules { get; init; } = new();
    public DateTime CreatedAt { get; init; }
    public DateTime UpdatedAt { get; init; }
}

[Mizan.Contracts.WebPage(Mizan.Contracts.WebPageAttribute.MealPlan)]
public record MealPlanCreatedResult(Guid Id, string? Name, string Status, int EntryCount, string Slug = "");

public record PlanEntryCreatedResult(Guid Id);

public record PrepSessionCreatedResult(Guid Id);

public record GenerateShoppingListResult(Guid ListId, int ItemCount, int NeedsReviewCount, string ListSlug = "");

/// <summary>
/// One effective daily target. <c>Source</c> is <c>typed</c> (the person's value), <c>mode</c>
/// (the macro mode's default, such as Keto's 30 g carbs), <c>goal</c> (the current goal) or
/// <c>derived</c> (HighProtein's share of calories); both are null without a target.
/// </summary>
public record PlanTargetDto(decimal? Value, string? Source);

/// <summary>
/// The daily targets a plan is held to (docs/PLANNING.md#rules), returned on the plan, on its
/// day, and by <c>GET /api/MealPlans/rules/defaults</c> for the rules form. Surfaces show these;
/// they do not compute them. <c>GoalMissing</c> is true when the mode takes targets from a goal
/// and there is none.
/// </summary>
public record PlanTargetsDto
{
    public string MacroMode { get; init; } = "None";
    public PlanTargetDto Calories { get; init; } = new(null, null);
    public PlanTargetDto Protein { get; init; } = new(null, null);
    public PlanTargetDto MaxCarbs { get; init; } = new(null, null);
    public PlanTargetDto Fat { get; init; } = new(null, null);
    public bool GoalMissing { get; init; }
}
