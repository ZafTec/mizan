using System.Globalization;
using System.Text.Json;
using Mizan.Application.Exceptions;

namespace Mizan.Application.Ai.Tools;

/// <summary>
/// Reading arguments a language model produced. Every failure names the
/// argument, because the model reads the error and retries - a message it
/// cannot act on costs another round trip for nothing.
/// </summary>
public static class AiToolArgs
{
    public static string RequiredString(JsonElement args, string field)
    {
        var value = OptionalString(args, field);
        return string.IsNullOrWhiteSpace(value)
            ? throw new DomainValidationException($"'{field}' is required.")
            : value;
    }

    public static string? OptionalString(JsonElement args, string field) =>
        args.ValueKind == JsonValueKind.Object
        && args.TryGetProperty(field, out var element)
        && element.ValueKind == JsonValueKind.String
            ? element.GetString()
            : null;

    public static decimal? OptionalDecimal(JsonElement args, string field)
    {
        if (args.ValueKind != JsonValueKind.Object || !args.TryGetProperty(field, out var element))
        {
            return null;
        }

        return element.ValueKind switch
        {
            JsonValueKind.Number => element.GetDecimal(),
            JsonValueKind.Null => null,
            // Models routinely quote numbers. Rejecting that is pedantry that
            // costs a retry; refusing to guess at nonsense is not.
            JsonValueKind.String when decimal.TryParse(
                element.GetString(), NumberStyles.Any, CultureInfo.InvariantCulture, out var parsed) => parsed,
            _ => throw new DomainValidationException($"'{field}' must be a number."),
        };
    }

    public static int? OptionalInt(JsonElement args, string field) =>
        OptionalDecimal(args, field) is { } value ? (int)Math.Round(value) : null;

    public static DateOnly? OptionalDate(JsonElement args, string field)
    {
        var raw = OptionalString(args, field);
        if (string.IsNullOrWhiteSpace(raw)) return null;

        return DateOnly.TryParse(raw, CultureInfo.InvariantCulture, out var date)
            ? date
            : throw new DomainValidationException($"'{field}' must be a date in YYYY-MM-DD form.");
    }

    public static decimal RequiredDecimal(JsonElement args, string field) =>
        OptionalDecimal(args, field)
        ?? throw new DomainValidationException($"'{field}' is required.");

    public static Guid RequiredGuid(JsonElement args, string field)
    {
        var raw = RequiredString(args, field);
        return Guid.TryParse(raw, out var id)
            ? id
            // A model that invents an id is told so plainly; the alternative is
            // a lookup failure it cannot interpret.
            : throw new DomainValidationException($"'{field}' must be an id returned by a search tool.");
    }

    public static Guid? OptionalGuid(JsonElement args, string field)
    {
        var raw = OptionalString(args, field);
        if (string.IsNullOrWhiteSpace(raw)) return null;
        return Guid.TryParse(raw, out var id)
            ? id
            : throw new DomainValidationException($"'{field}' must be an id returned by a tool.");
    }

    /// <summary>A list of numbers; a missing or null field is an empty list.</summary>
    public static List<decimal> DecimalList(JsonElement args, string field)
    {
        if (args.ValueKind != JsonValueKind.Object
            || !args.TryGetProperty(field, out var element)
            || element.ValueKind == JsonValueKind.Null)
        {
            return [];
        }
        if (element.ValueKind != JsonValueKind.Array)
            throw new DomainValidationException($"'{field}' must be a list of numbers.");

        return element.EnumerateArray()
            .Select(item => item.ValueKind == JsonValueKind.Number
                ? item.GetDecimal()
                : throw new DomainValidationException($"'{field}' must be a list of numbers."))
            .ToList();
    }

    public static List<int> IntList(JsonElement args, string field) =>
        DecimalList(args, field).Select(n => n == decimal.Truncate(n)
            ? (int)n
            : throw new DomainValidationException($"'{field}' must be a list of whole numbers.")).ToList();

    /// <summary>The planning tools' shapes: an entry and a plan's rules, read from flat arguments.</summary>
    public static class Planning
    {
        /// <summary>
        /// One entry. The kind follows from what is given: a recipe id makes a recipe entry, a
        /// food id a food entry, and text alone a text entry, or a note when <c>isNote</c> says it is
        /// not food, so the model cannot ask for a food entry with no food.
        /// </summary>
        public static Contracts.Planning.PlanEntryRequest Entry(JsonElement args)
        {
            var recipeId = OptionalGuid(args, "recipeId");
            var foodId = OptionalGuid(args, "foodId");
            var kind = recipeId is not null ? "Recipe" : foodId is not null ? "Food" : args.TryGetProperty("isNote", out var note) && note.ValueKind == JsonValueKind.True ? "Note" : "Text";
            return new Contracts.Planning.PlanEntryRequest
            {
                DayIndex = OptionalInt(args, "dayIndex") ?? 0,
                Slot = Domain.Planning.PlanSlots.Normalize(OptionalString(args, "slot")),
                Kind = kind,
                RecipeId = recipeId,
                Servings = kind == "Recipe" ? OptionalDecimal(args, "servings") ?? 1 : null,
                FoodId = foodId,
                Grams = kind == "Food" ? OptionalDecimal(args, "grams") : null,
                Text = kind is "Text" or "Note" ? OptionalString(args, "text") : null,
                Notes = OptionalString(args, "notes"),
            };
        }

        /// <summary>How many people eat. A model that fills every argument sends 0 for one it means to leave out.</summary>
        public static int? People(JsonElement args) => OptionalInt(args, "people") is { } people and not 0 ? people : null;

        /// <summary>A budget or an amount, or none: 0 is how a caller says so.</summary>
        public static decimal? Budget(JsonElement args, string field) => OptionalDecimal(args, field) is { } amount and not 0 ? amount : null;

        /// <summary>The budget a template is applied with: null keeps the template's, and 0 for an amount means none.</summary>
        public static Contracts.Planning.PlanBudgetRequest? BudgetRequest(JsonElement args) =>
            OptionalDecimal(args, "weeklyBudget") is null && OptionalDecimal(args, "dailyBudget") is null
                ? null
                : new Contracts.Planning.PlanBudgetRequest(Budget(args, "weeklyBudget"), Budget(args, "dailyBudget"), OptionalString(args, "currency"));

        /// <summary>The rules a plan is made with: the rules object, with the flat budget fields over it.</summary>
        public static Contracts.Planning.PlanRulesDto? WithBudget(Contracts.Planning.PlanRulesDto? rules, JsonElement args) =>
            BudgetRequest(args) is not { } budget
                ? rules
                : (rules ?? new()) with { WeeklyBudget = budget.Weekly, DailyBudget = budget.Daily, Currency = budget.Currency ?? rules?.Currency };

        public static Contracts.Planning.PlanRulesDto Rules(JsonElement args) => new()
        {
            MacroMode = OptionalString(args, "macroMode") ?? "None",
            TargetCalories = OptionalDecimal(args, "targetCalories"),
            TargetProtein = OptionalDecimal(args, "targetProtein"),
            MaxCarbs = OptionalDecimal(args, "maxCarbs"),
            TargetFat = OptionalDecimal(args, "targetFat"),
            WeeklyBudget = Budget(args, "weeklyBudget"),
            DailyBudget = Budget(args, "dailyBudget"),
            Currency = OptionalString(args, "currency"),
            PrepStyle = OptionalString(args, "prepStyle") ?? "Daily",
            BatchDays = IntList(args, "batchDays"),
        };
    }

    /// <summary>
    /// The one nested shape in the catalogue. Workouts are exercises of sets,
    /// and flattening that into scalars would make the model's job harder than
    /// reading it back out here.
    /// </summary>
    public static class Workouts
    {
        public static List<Contracts.Workouts.WorkoutExerciseDto> Exercises(JsonElement args)
        {
            if (args.ValueKind != JsonValueKind.Object
                || !args.TryGetProperty("exercises", out var list)
                || list.ValueKind != JsonValueKind.Array)
            {
                throw new DomainValidationException("'exercises' is required and must be a list.");
            }

            var exercises = list.EnumerateArray().Select(element => new Contracts.Workouts.WorkoutExerciseDto
            {
                ExerciseId = RequiredGuid(element, "exerciseId"),
                Notes = OptionalString(element, "notes"),
                Sets = Sets(element),
            }).ToList();

            return exercises.Count > 0
                ? exercises
                : throw new DomainValidationException("'exercises' must contain at least one exercise.");
        }

        private static List<Contracts.Workouts.ExerciseSetDto> Sets(JsonElement exercise)
        {
            if (!exercise.TryGetProperty("sets", out var sets) || sets.ValueKind != JsonValueKind.Array)
            {
                throw new DomainValidationException("Each exercise needs a 'sets' list.");
            }

            return sets.EnumerateArray().Select(set => new Contracts.Workouts.ExerciseSetDto
            {
                Reps = OptionalInt(set, "reps"),
                WeightKg = OptionalDecimal(set, "weightKg"),
                DurationSeconds = OptionalInt(set, "durationSeconds"),
                DistanceMeters = OptionalDecimal(set, "distanceMeters"),
            }).ToList();
        }
    }
}
