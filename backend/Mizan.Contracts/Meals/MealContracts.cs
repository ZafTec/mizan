namespace Mizan.Contracts.Meals;

/// <summary>
/// Body of POST /api/Meals. Either FoodId or RecipeId identifies what was
/// eaten; the macro fields let a caller log something the database has never
/// heard of.
/// </summary>
public record LogMealRequest
{
    public Guid? FoodId { get; init; }
    public Guid? RecipeId { get; init; }
    public DateOnly? EntryDate { get; init; }

    /// <summary>
    /// When the meal was eaten. Lets a caller backfill at a specific time;
    /// stored as UTC, defaults to now.
    /// </summary>
    public DateTime? LoggedAt { get; init; }

    public string MealType { get; init; } = "SNACK";
    public decimal Servings { get; init; } = 1;
    /// <summary>
    /// Total consumed weight for a custom meal. Foods use their serving size;
    /// recipes use their ingredient weights.
    /// </summary>
    public decimal? AmountGrams { get; init; }
    public decimal? Calories { get; init; }
    public decimal? ProteinGrams { get; init; }
    public decimal? CarbsGrams { get; init; }
    public decimal? FatGrams { get; init; }
    public decimal? FiberGrams { get; init; }
    public string Name { get; init; } = string.Empty;

    /// <summary>
    /// How many people shared this meal, 2 to 10. The totals and amount sent are
    /// the whole meal's; the API logs one share and labels the entry, so no
    /// client divides anything itself.
    /// </summary>
    public int? SharedBetween { get; init; }

    /// <summary>
    /// Nutrition per 100 g of a custom meal. With <see cref="AmountGrams"/>, the
    /// server computes the totals from these and ignores any totals sent
    /// alongside, so every client logs the same numbers for the same food.
    /// </summary>
    public NutritionPer100g? Per100g { get; init; }

    /// <summary>
    /// A drink's volume in ml, 1 to 5000. The row holds the nutrition and the volume counts in
    /// hydration, saved together. Without a weight, 1 ml is taken as 1 g. Not for a recipe.
    /// </summary>
    public int? VolumeMl { get; init; }
}

/// <summary>
/// Body of POST /api/Nutrition/log: a catalogue food or a recipe, by what the person typed. A food
/// takes <c>AmountGrams</c>, the weight eaten, or <c>Servings</c> of its serving size; a recipe
/// takes <c>Servings</c>. The server turns grams into servings, so no client converts anything.
/// </summary>
public record LogFoodRequest
{
    public Guid? FoodId { get; init; }
    public Guid? RecipeId { get; init; }

    /// <summary>The diary day. Left out, it is today in the user's time zone, the day the streak counts.</summary>
    public DateOnly? EntryDate { get; init; }
    public string MealType { get; init; } = "SNACK";
    public decimal Servings { get; init; } = 1;

    /// <summary>The weight of a food eaten, in grams. When set, it wins over <c>Servings</c>.</summary>
    public decimal? AmountGrams { get; init; }

    /// <summary>A drink's volume in ml, 1 to 5000, counted in hydration with the row. Without <c>AmountGrams</c>, 1 ml is taken as 1 g. Not for a recipe.</summary>
    public int? VolumeMl { get; init; }
}

/// <summary>Nutrition for 100 g of a food, as the AI proposal reports it and as a client logs it.</summary>
public record NutritionPer100g
{
    public decimal Calories { get; init; }
    public decimal ProteinGrams { get; init; }
    public decimal CarbsGrams { get; init; }
    public decimal FatGrams { get; init; }
    public decimal? FiberGrams { get; init; }
}

/// <summary>
/// Body of POST /api/Meals/preview: the meal form's lines as the person has typed them so far.
/// Nothing is saved; the server answers what each line and the meal come to, by the same rules
/// logging uses, so the form shows numbers and computes none.
/// </summary>
public record MealPreviewRequest
{
    public List<MealPreviewLine> Lines { get; init; } = [];

    /// <summary>
    /// The meal's diary day. Given, the answer also says what the day holds so far, its targets and
    /// what is left of each before and after this meal (<see cref="MealPreviewResult.Day"/>).
    /// </summary>
    public DateOnly? Date { get; init; }
}

/// <summary>
/// One line of the meal form, named by the caller's <c>Key</c>: a catalogue food with
/// <c>Grams</c>, a recipe with <c>Servings</c>, an estimate with <c>Per100g</c> and
/// <c>Grams</c>, or a custom line with the <c>Calories</c> and macros typed.
/// </summary>
public record MealPreviewLine
{
    public string Key { get; init; } = string.Empty;
    public Guid? FoodId { get; init; }
    public Guid? RecipeId { get; init; }
    public decimal? Grams { get; init; }
    public decimal? Servings { get; init; }
    public NutritionPer100g? Per100g { get; init; }
    public decimal? Calories { get; init; }
    public decimal? ProteinGrams { get; init; }
    public decimal? CarbsGrams { get; init; }
    public decimal? FatGrams { get; init; }
}

/// <summary>
/// What one line comes to. Null when it cannot be known (a recipe without complete nutrition, a food the person
/// cannot see). <c>ProteinShare</c> is the line's whole percent of the meal's protein, for the ledger's bar.
/// </summary>
public record MealPreviewLineResult(
    string Key,
    decimal? Calories,
    decimal? ProteinGrams,
    decimal? CarbsGrams = null,
    decimal? FatGrams = null,
    int ProteinShare = 0);

/// <summary>Each macro's whole percent of a meal's energy; the three add up to 100.</summary>
public record MacroEnergyShares(int Protein, int Carbs, int Fat);

/// <summary>Calories and macros where each may be unknown: a day's targets, or what is left of them.</summary>
public record MacroFigures(decimal? Calories, decimal? ProteinGrams, decimal? CarbsGrams, decimal? FatGrams);

/// <summary>
/// The meal's day: what is logged so far, the targets, and what is left of each target now and after this
/// meal (negative when over). A figure is null where there is no target.
/// </summary>
public record MealPreviewDay(DateOnly Date, MacroFigures Eaten, MacroFigures Targets, MacroFigures LeftNow, MacroFigures LeftAfterMeal);

/// <summary>
/// Response of POST /api/Meals/preview. <c>Complete</c> is false when a line's nutrition is unknown, so the total
/// is a floor. <c>Balance</c> is null while the meal carries no macro energy; <c>Day</c> is set when the request
/// named a date.
/// </summary>
public record MealPreviewResult(
    List<MealPreviewLineResult> Lines,
    decimal Calories,
    decimal ProteinGrams,
    bool Complete,
    decimal CarbsGrams = 0,
    decimal FatGrams = 0,
    MacroEnergyShares? Balance = null,
    MealPreviewDay? Day = null);

/// <summary>
/// Body of PUT /api/Meals/{id}: a new portion, meal or date for one logged row (#234). Only the
/// fields given change. A row logged in grams takes <c>AmountGrams</c>, a row logged in servings
/// takes <c>Servings</c>; its nutrition scales with the portion. A new meal or date moves every
/// row of a logged recipe together.
/// </summary>
public record UpdateMealEntryRequest
{
    public decimal? AmountGrams { get; init; }
    public decimal? Servings { get; init; }
    public string? MealType { get; init; }
    public DateOnly? EntryDate { get; init; }
}

/// <summary>What PUT /api/Meals/{id} changed: the row's new portion and nutrition, and how many rows moved.</summary>
public record UpdateMealEntryResult(Guid Id, decimal? AmountGrams, decimal Servings, string MealType, DateOnly EntryDate, decimal? Calories, decimal? ProteinGrams, int RowsMoved);

/// <summary>
/// A food or a recipe offered while a meal is built, at the amount the person last logged it: <c>Grams</c> of a
/// food or <c>Servings</c> of a recipe, with what that amount comes to now.
/// </summary>
public record MealLogSuggestion
{
    /// <summary><c>food</c> or <c>recipe</c>.</summary>
    public string Kind { get; init; } = "food";
    public Guid? FoodId { get; init; }
    public Guid? RecipeId { get; init; }
    public string Name { get; init; } = string.Empty;
    public decimal? Grams { get; init; }
    public decimal? Servings { get; init; }
    public decimal? Calories { get; init; }
    public decimal? ProteinGrams { get; init; }

    /// <summary>The ml it counted as in hydration the last time it was logged; none when it was not a drink.</summary>
    public int? VolumeMl { get; init; }

    /// <summary>How often it was logged where it counted: in this meal slot, or with what is in the meal.</summary>
    public int TimesLogged { get; init; }
}

/// <summary>
/// Response of GET /api/Meals/suggestions: what the person logs most in this meal slot (<c>Quick</c>), and what they
/// logged in the same meal as anything already in it (<c>Paired</c>), from the last 90 days of their own log.
/// </summary>
public record MealLogSuggestionsResult(string MealType, List<MealLogSuggestion> Quick, List<MealLogSuggestion> Paired);
