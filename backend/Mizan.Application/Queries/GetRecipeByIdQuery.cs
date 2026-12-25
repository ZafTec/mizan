using System.Globalization;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Hybrid;
using Mizan.Application.Common;
using Mizan.Application.Interfaces;
using Mizan.Contracts.Recipes;
using Mizan.Domain.Recipes;

namespace Mizan.Application.Queries;

public record GetRecipeByIdQuery(Guid Id) : IRequest<RecipeDetailDto?>;

[Mizan.Contracts.WebPage(Mizan.Contracts.WebPageAttribute.Recipe)]
public record RecipeDetailDto
{
    public Guid Id { get; init; }
    public string Slug { get; init; } = string.Empty;
    public string Title { get; init; } = string.Empty;
    public string? Description { get; init; }
    public int Servings { get; init; }
    public int? PrepTimeMinutes { get; init; }
    public int? CookTimeMinutes { get; init; }
    public string? ImageUrl { get; init; }
    public bool IsPublic { get; init; }
    public bool IsOwner { get; init; }
    public bool IsFavorited { get; init; }
    public RecipeNutritionDto? Nutrition { get; init; }

    /// <summary>Unmeasured notes, such as "salt to taste", left out of <see cref="Nutrition"/>.</summary>
    public List<string> UnmeasuredIngredients { get; init; } = new();

    /// <summary>
    /// "calculated" when <see cref="Nutrition"/> was summed from the ingredients,
    /// "retained" when it is the value kept from the recipe's import because the
    /// ingredients cannot be summed yet. Null with no nutrition.
    /// </summary>
    public string? NutritionSource { get; init; }

    /// <summary>
    /// Measured lines without a linked food or a weight in grams. Any entry
    /// leaves <see cref="Nutrition"/> null unless a retained value still
    /// describes the recipe.
    /// </summary>
    public List<string> UnresolvedIngredients { get; init; } = new();
    public List<RecipeIngredientDto> Ingredients { get; init; } = new();
    /// <summary>The method as text, one step per line. <see cref="Steps"/> and <see cref="Notes"/> are the same method, read.</summary>
    public string? Instructions { get; init; }

    /// <summary>The method in order; empty when nobody wrote one.</summary>
    public List<RecipeStepDto> Steps { get; init; } = new();

    /// <summary>What the method says that is not a step, such as how long it keeps.</summary>
    public List<string> Notes { get; init; } = new();

    /// <summary>Where the recipe comes from, in order; empty when nobody said.</summary>
    public List<RecipeSourceDto> Sources { get; init; } = new();

    /// <summary>When the recipe was added.</summary>
    public DateTime CreatedAt { get; init; }

    /// <summary>When the recipe was last changed; the same as <see cref="CreatedAt"/> until it is.</summary>
    public DateTime UpdatedAt { get; init; }
}

public record RecipeStepDto
{
    public string Text { get; init; } = string.Empty;

    /// <summary>The part of the recipe the step belongs to, such as "Garlic sauce"; null before the first part.</summary>
    public string? Section { get; init; }

    /// <summary>True when the step is a guess, because the recipe's source gives none.</summary>
    public bool Estimated { get; init; }

    /// <summary>The ingredients the step names without an amount, at the first step that uses them.</summary>
    public List<RecipeStepIngredientDto> Ingredients { get; init; } = new();

    /// <summary>The times the step gives.</summary>
    public List<RecipeStepTimerDto> Timers { get; init; } = new();
}

/// <param name="Name">The ingredient, such as "Olive oil".</param>
/// <param name="Amount">Its amount in the recipe's own measure, such as "3 tbsp", or in grams.</param>
public record RecipeStepIngredientDto(string Name, string Amount);

/// <param name="Seconds">How long to time; the lower end of a range.</param>
/// <param name="Label">The step's own words, such as "40 to 50 minutes".</param>
public record RecipeStepTimerDto(int Seconds, string Label);

public record RecipeIngredientDto
{
    public Guid? FoodId { get; init; }
    public string FoodName { get; init; } = string.Empty;
    public decimal? Amount { get; init; }
    public string Unit { get; init; } = string.Empty;
    public string IngredientText { get; init; } = string.Empty;

    /// <summary>What to call the line: the linked food, or the line's words without its amount and note.</summary>
    public string Name { get; init; } = string.Empty;

    /// <summary>What the recipe's words add to the food's name, such as "1 tbsp" or "White onion, chopped"; null when nothing.</summary>
    public string? Detail { get; init; }

    /// <summary>The part of the recipe the line belongs to, such as "Garlic sauce"; null for the main list.</summary>
    public string? Section { get; init; }

    /// <summary>"To taste", "As needed" or "Optional"; null for a line that is simply measured.</summary>
    public string? Note { get; init; }

    /// <summary>The line's weight in grams; null when it has no linked food or no weight Mizan can convert.</summary>
    public decimal? Grams { get; init; }

    /// <summary>The energy of the whole line (not per serving), rounded to whole kcal; null with no weight.</summary>
    public decimal? Calories { get; init; }

    /// <summary>The protein of the whole line in grams, to one decimal; null with no weight.</summary>
    public decimal? ProteinGrams { get; init; }
}

public class GetRecipeByIdQueryHandler : IRequestHandler<GetRecipeByIdQuery, RecipeDetailDto?>
{
    private static readonly HybridCacheEntryOptions CacheOptions = new()
    {
        Expiration = TimeSpan.FromHours(1),
        LocalCacheExpiration = TimeSpan.FromMinutes(5)
    };

    private readonly IMizanDbContext _context;
    private readonly ICurrentUserService _currentUser;
    private readonly HybridCache _cache;

    private readonly IHouseholdAccess _households;

    public GetRecipeByIdQueryHandler(IMizanDbContext context, ICurrentUserService currentUser, HybridCache cache, IHouseholdAccess households)
    {
        _households = households;
        _context = context;
        _currentUser = currentUser;
        _cache = cache;
    }

    public async Task<RecipeDetailDto?> Handle(GetRecipeByIdQuery request, CancellationToken cancellationToken)
    {
        // IsOwner/IsFavorited are per-viewer, and a private recipe returns null
        // for anyone but its owner - so the viewer's id has to be part of the
        // key, the same reason SearchFoodsQuery keys on it.
        var viewerId = _currentUser.UserId?.ToString() ?? "anon";

        return await _cache.GetOrCreateAsync(
            $"recipe-detail:{request.Id}:{viewerId}:{GrantContext.KeyFor(_currentUser.Grant)}",
            request,
            LoadAsync,
            CacheOptions,
            tags: [CacheTags.Recipes],
            cancellationToken: cancellationToken);
    }

    private async ValueTask<RecipeDetailDto?> LoadAsync(GetRecipeByIdQuery request, CancellationToken cancellationToken)
    {
        var recipe = await _context.Recipes.AsNoTracking()
            .Include(r => r.Ingredients)
                .ThenInclude(i => i.Food)
            .Include(r => r.Sources)
            .FirstOrDefaultAsync(r => r.Id == request.Id, cancellationToken);

        if (recipe == null)
            return null;

        // Check access: must be owner or recipe must be public
        if (!recipe.IsPublic && (!_currentUser.UserId.HasValue
                || !await _households.CanAccessRecordAsync(recipe.UserId ?? Guid.Empty, recipe.HouseholdId, cancellationToken)))
            return null;

        // Summed from the ingredients, or a retained import value while the
        // ingredients cannot be summed and have not changed since.
        // The recipe and its ingredients' foods are already here; only the retained snapshot is read.
        var foods = recipe.Ingredients.Where(i => i.Food is not null).Select(i => i.Food!).DistinctBy(f => f.Id).ToDictionary(f => f.Id);
        var statuses = await RecipeNutritionLookup.StatusesAsync(_context, [recipe], foods, cancellationToken);
        var status = statuses[recipe.Id];
        var totals = status.PerServing.GetValueOrDefault();

        var ingredients = recipe.Ingredients.OrderBy(i => i.SortOrder).ToList();
        var sections = IngredientLine.Sections(ingredients.Select(i => i.IngredientText));

        var method = RecipeMethod.Read(recipe.Instructions, sections);
        var uses = StepIngredients.Match(method.Steps, ingredients.Select((i, index) =>
        {
            var name = i.Food?.Name ?? IngredientLine.Read(i.IngredientText).Name;
            return new StepIngredients.Line(sections[index], StepIngredients.ShortName(name), i.IngredientText, IngredientLine.KitchenMeasure(i.IngredientText)
                ?? (i.Amount is { } amount ? $"{amount.ToString("0.##", CultureInfo.InvariantCulture)} {(i.Unit is IngredientLine.Piece ? null : i.Unit)}".Trim() : null));
        }).ToList());

        return new RecipeDetailDto
        {
            Id = recipe.Id,
            Slug = recipe.Slug,
            Title = recipe.Title,
            Description = recipe.Description,
            Servings = recipe.Servings,
            PrepTimeMinutes = recipe.PrepTimeMinutes,
            CookTimeMinutes = recipe.CookTimeMinutes,
            ImageUrl = recipe.ImageUrl,
            IsPublic = recipe.IsPublic,
            IsOwner = _currentUser.UserId.HasValue && recipe.UserId == _currentUser.UserId,
            IsFavorited = _currentUser.UserId.HasValue && await _context.FavoriteRecipes.AnyAsync(f => f.UserId == _currentUser.UserId.Value && f.RecipeId == recipe.Id, cancellationToken),
            Nutrition = status.PerServing.HasValue ? new RecipeNutritionDto
            {
                CaloriesPerServing = totals.Calories,
                ProteinGrams = totals.ProteinGrams,
                CarbsGrams = totals.CarbsGrams,
                FatGrams = totals.FatGrams,
                FiberGrams = totals.FiberGrams,
                ProteinCalorieRatio = totals.ProteinCalorieRatio
            } : null,
            NutritionSource = status.Source,
            UnmeasuredIngredients = status.Unmeasured.ToList(),
            UnresolvedIngredients = status.Unresolved.ToList(),
            Ingredients = ingredients.Select((i, index) =>
            {
                var written = IngredientLine.Read(i.IngredientText);
                var line = i.Food is null ? null : RecipeNutritionCalculator.Line(i, i.Food);
                return new RecipeIngredientDto
                {
                    FoodId = i.FoodId,
                    FoodName = i.Food?.Name ?? "",
                    Amount = i.Amount,
                    Unit = i.Unit ?? "",
                    IngredientText = i.IngredientText,
                    Name = i.Food?.Name ?? written.Name,
                    Detail = i.Food is null ? null : IngredientLine.Detail(i.IngredientText, i.Food.Name),
                    Section = sections[index],
                    Note = written.NoteFor(i.Amount),
                    Grams = i.Food is null ? null : RecipeNutritionCalculator.Grams(i, i.Food) is { } g ? Math.Round(g, 1) : null,
                    Calories = line is { } c ? Math.Round(c.Calories, 0) : null,
                    ProteinGrams = line is { } p ? Math.Round(p.ProteinGrams, 1) : null,
                };
            }).ToList(),
            Instructions = recipe.Instructions,
            Steps = method.Steps.Select((step, index) => new RecipeStepDto
            {
                Text = step.Text,
                Section = step.Section,
                Estimated = step.Estimated,
                Ingredients = uses[index].Select(i => new RecipeStepIngredientDto(i.Name, i.Amount)).ToList(),
                Timers = StepTimers.Read(step.Text).Select(t => new RecipeStepTimerDto(t.Seconds, t.Label)).ToList(),
            }).ToList(),
            Notes = method.Notes.ToList(),
            Sources = recipe.Sources.OrderBy(s => s.SortOrder).Select(RecipeWriting.Shown).ToList(),
            CreatedAt = recipe.CreatedAt,
            UpdatedAt = recipe.UpdatedAt
        };
    }
}
