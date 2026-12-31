namespace Mizan.Contracts.Nutrition;

/// <summary>
/// The body of GET /api/Nutrition/daily, as far as a service client needs it:
/// what was eaten against what was aimed for. The API's own result adds the
/// date and a per-meal breakdown on top.
/// </summary>
public record DailyNutritionTotals
{
    public decimal TotalCalories { get; init; }
    public decimal TotalProtein { get; init; }
    public decimal TotalCarbs { get; init; }
    public decimal TotalFat { get; init; }
    public decimal? TargetCalories { get; init; }
    public decimal? TargetProtein { get; init; }
    public decimal? TargetCarbs { get; init; }
    public decimal? TargetFat { get; init; }
}

/// <summary>
/// Body of the POST /api/Nutrition/ai/analyze-image and analyze-text
/// responses: a proposal the person confirms before anything is logged.
/// </summary>
public record FoodAnalysisResult
{
    public List<RecognizedFood> Foods { get; init; } = new();
    public decimal TotalCalories { get; init; }
    public decimal Confidence { get; init; }

    /// <summary>Caveats from the model. Never the payload - the numbers are.</summary>
    public string? Note { get; init; }

    /// <summary>
    /// Where the photo was stored, if storage is configured. The model's
    /// numbers are a guess at a portion size; keeping the picture is what lets
    /// someone check the guess later instead of taking it on trust.
    /// </summary>
    public string? ImageUrl { get; init; }
}

public record RecognizedFood
{
    public const string EstimateSource = "estimate";
    public const string FromCatalogueSource = "catalogue";
    public const string FromRecipeSource = "recipe";

    public string Name { get; init; } = string.Empty;

    /// <summary>The catalogue food this is, when one matches by name; its nutrition is then the catalogue's.</summary>
    public Guid? FoodId { get; init; }

    /// <summary>
    /// The person's own recipe this is, when its title matches; matched before any food. Log it
    /// with the recipe and <see cref="Servings"/>.
    /// </summary>
    public Guid? RecipeId { get; init; }

    /// <summary>
    /// The person's own recipe of the same name, when it was not used for the numbers because its
    /// batch weight is unknown, so a portion in grams cannot be turned into servings. Offer it.
    /// </summary>
    public Guid? SuggestedRecipeId { get; init; }

    /// <summary>Why the numbers come from a recipe or a catalogue food, in words a client can show.</summary>
    public string? MatchReason { get; init; }

    /// <summary>Servings of <see cref="RecipeId"/>: from the portion when the recipe's yield is known, else one.</summary>
    public decimal? Servings { get; init; }

    /// <summary>
    /// What the numbers are: "recipe" for the matched recipe's own nutrition at <see cref="Servings"/>,
    /// "catalogue" for the matched food's per 100 g at this portion, else "estimate".
    /// </summary>
    public string Source { get; init; } = EstimateSource;
    public decimal PortionGrams { get; init; }
    public decimal Calories { get; init; }
    public decimal Protein { get; init; }
    public decimal Carbs { get; init; }
    public decimal Fat { get; init; }

    /// <summary>Fiber in the portion, g; null when neither the catalogue nor the model knows it.</summary>
    public decimal? Fiber { get; init; }

    /// <summary>A drink rather than a food. The person can correct it before anything is saved.</summary>
    public bool IsDrink { get; init; }

    /// <summary>
    /// How much of a drink there is, in ml, when the photo or the words make it plain (a stated amount, a
    /// printed label, a standard can). Null when they do not: ask the person, never fill one in.
    /// </summary>
    public decimal? VolumeMl { get; init; }

    /// <summary>
    /// A drink with no nutrition to speak of, such as water: it is logged with POST /api/Hydration/drinks
    /// alone. Any other drink is logged as a meal row with its <c>volumeMl</c>.
    /// </summary>
    public bool HydrationOnly { get; init; }

    /// <summary>
    /// The same numbers for 100 g, derived from the portion. A client sends
    /// these with the grams the person confirmed and the server does the
    /// scaling, so no client carries its own copy of the arithmetic. Null when
    /// the model gave no portion weight to scale from.
    /// </summary>
    public Meals.NutritionPer100g? Per100g => PortionGrams > 0
        ? new Meals.NutritionPer100g
        {
            Calories = Math.Round(Calories / PortionGrams * 100, 2),
            ProteinGrams = Math.Round(Protein / PortionGrams * 100, 2),
            CarbsGrams = Math.Round(Carbs / PortionGrams * 100, 2),
            FatGrams = Math.Round(Fat / PortionGrams * 100, 2),
            FiberGrams = Fiber is { } fiber ? Math.Round(fiber / PortionGrams * 100, 2) : null,
        }
        : null;
}

/// <summary>A meal described in words for the assistant to estimate (POST api/Nutrition/ai/analyze-text).</summary>
public record AnalyzeFoodTextRequest(string? Description);

/// <summary>
/// Body of GET /api/Recipes/fit: the person's saved recipes in the order of how well one serving
/// fits what is left of the day's targets (RecipeFit in Domain). A "left" figure is null where
/// there is no target; it is negative when the day is already over.
/// </summary>
public record RecipeFitResult
{
    public DateOnly Date { get; init; }
    public decimal? CaloriesLeft { get; init; }
    public decimal? ProteinLeft { get; init; }
    public decimal? CarbsLeft { get; init; }
    public decimal? FatLeft { get; init; }

    /// <summary>Why nothing is ranked, when nothing is: no target or no recipe with nutrition.</summary>
    public string? Note { get; init; }
    public List<RecipeFitItem> Recipes { get; init; } = new();
}

/// <summary>One recipe, best first: one serving's nutrition and what would be left after it.</summary>
public record RecipeFitItem
{
    public int Rank { get; init; }
    public Guid RecipeId { get; init; }
    public string Title { get; init; } = string.Empty;
    public decimal Score { get; init; }
    public decimal Calories { get; init; }
    public decimal Protein { get; init; }
    public decimal Carbs { get; init; }
    public decimal Fat { get; init; }
    public decimal? CaloriesLeftAfter { get; init; }
    public decimal? ProteinLeftAfter { get; init; }
    public decimal? CarbsLeftAfter { get; init; }
    public decimal? FatLeftAfter { get; init; }

    /// <summary>One serving goes over a ceiling target, such as a low-carb limit; such a recipe ranks after every one that does not.</summary>
    public bool OverTarget { get; init; }
}

/// <summary>
/// Seven days at a glance: what was logged against the targets, the training and the weight.
/// <see cref="Summary"/> says it in words, so every surface tells it the same way.
/// </summary>
public record WeekReportDto
{
    public DateOnly From { get; init; }
    public DateOnly To { get; init; }

    /// <summary>All seven days, oldest first; a day with nothing logged has no totals.</summary>
    public IReadOnlyList<WeekReportDay> Days { get; init; } = [];
    public decimal? TargetCalories { get; init; }
    public decimal? TargetProteinGrams { get; init; }
    public int LoggedDays { get; init; }

    /// <summary>Per logged day. Today is left out while other days were logged, because it is not over.</summary>
    public decimal? AverageCalories { get; init; }
    public decimal? AverageProteinGrams { get; init; }
    public bool AverageLeavesOutToday { get; init; }

    /// <summary>Null when the caller may not see it.</summary>
    public WeekReportTraining? Training { get; init; }

    /// <summary>Null when the caller may not see it, or no weight was measured in the week.</summary>
    public WeekReportWeight? Weight { get; init; }
    public IReadOnlyList<string> Summary { get; init; } = [];
}

public record WeekReportDay(DateOnly Date, decimal? Calories, decimal? ProteinGrams, bool IsToday);

public record WeekReportTraining(int Workouts, int Sets);

/// <summary>The week's last weight, and how it differs from the last one measured before the week (or its first).</summary>
public record WeekReportWeight(decimal Kg, DateOnly MeasuredOn, decimal? ChangeKg, DateOnly? Since);

/// <summary>A day's check-in: which habits are done, and how many.</summary>
public record DailyHabitsDto(DateOnly Date, int Done, IReadOnlyList<DailyHabitDto> Habits);

/// <param name="Key">breakfast, lunch, dinner, calories or protein. The last two are there only when the goal has that target.</param>
/// <param name="Amount">What was logged so far, in kcal or grams. Null for a meal.</param>
public record DailyHabitDto(string Key, bool Done, decimal? Amount, decimal? Target);
