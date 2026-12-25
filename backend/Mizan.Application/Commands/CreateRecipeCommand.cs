using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.Logging;
using Mizan.Application.Common;
using Mizan.Application.Exceptions;
using Mizan.Application.Interfaces;
using Mizan.Domain.Entities;
using Mizan.Domain.Recipes;
using Mizan.Contracts.Recipes;

namespace Mizan.Application.Commands;

public record CreateRecipeCommand : CreateRecipeRequest, IRequest<CreateRecipeResult>;

[Mizan.Contracts.WebPage(Mizan.Contracts.WebPageAttribute.Recipe)]
public record CreateRecipeResult
{
    public Guid Id { get; init; }
    public string Slug { get; init; } = string.Empty;
    public string Title { get; init; } = string.Empty;

    /// <summary>
    /// Measured lines with no linked food, or no weight in grams. While there is one, the recipe's nutrition
    /// is not calculated.
    /// </summary>
    public List<string> UnresolvedIngredients { get; init; } = new();
}

public class CreateRecipeCommandValidator : AbstractValidator<CreateRecipeCommand>
{
    public CreateRecipeCommandValidator()
    {
        RuleFor(x => x.Title).NotEmpty().MaximumLength(255);
        RuleFor(x => x.Servings).GreaterThan(0);
        RuleFor(x => x.PrepTimeMinutes)
            .GreaterThanOrEqualTo(0)
            .When(x => x.PrepTimeMinutes.HasValue)
            .WithMessage("Prep time must be positive");
        RuleFor(x => x.CookTimeMinutes)
            .GreaterThanOrEqualTo(0)
            .When(x => x.CookTimeMinutes.HasValue)
            .WithMessage("Cook time must be positive");
        RuleFor(x => x.Ingredients).NotEmpty().WithMessage("At least one ingredient is required");
        RuleForEach(x => x.Ingredients).SetValidator(new RecipeIngredientValidator());
        Include(new RecipeMethodValidator());
        RuleFor(x => x.Sources!.Count).LessThanOrEqualTo(RecipeSourceRules.MaxSources).When(x => x.Sources is not null)
            .WithName("Sources").WithMessage($"A recipe holds at most {RecipeSourceRules.MaxSources} sources.");
        RuleForEach(x => x.Sources).SetValidator(new RecipeSourceValidator());
        RuleFor(x => x.StatedNutritionPerServing!).SetValidator(new StatedRecipeNutritionValidator()).When(x => x.StatedNutritionPerServing is not null);
    }
}

/// <summary>The limits on nutrition a person states for a recipe, when they create it and when they change it.</summary>
public class StatedRecipeNutritionValidator : AbstractValidator<StatedRecipeNutrition>
{
    public StatedRecipeNutritionValidator()
    {
        RuleFor(n => n.Calories).InclusiveBetween(0m, 5000m);
        RuleFor(n => n.ProteinGrams).InclusiveBetween(0m, 500m);
        RuleFor(n => n.CarbsGrams).InclusiveBetween(0m, 500m);
        RuleFor(n => n.FatGrams).InclusiveBetween(0m, 500m);
        RuleFor(n => n.FiberGrams).InclusiveBetween(0m, 200m).When(n => n.FiberGrams.HasValue);
        // Swapped or mistyped fields show as macros worth far more energy than the calories.
        RuleFor(n => n)
            .Must(n => n.ProteinGrams * 4m + n.CarbsGrams * 4m + n.FatGrams * 9m <= n.Calories * 1.3m + 20m)
            .WithName("StatedNutritionPerServing")
            .WithMessage("The protein, carbs and fat stated come to more energy than the calories stated. Check the numbers.");
    }
}

public class CreateRecipeCommandHandler : IRequestHandler<CreateRecipeCommand, CreateRecipeResult>
{
    private readonly IMizanDbContext _context;
    private readonly IResourceAccess _resources;
    private readonly ICurrentUserService _currentUser;
    private readonly ILogger<CreateRecipeCommandHandler> _logger;
    private readonly IAchievementEvaluator? _achievements;
    private readonly HybridCache _cache;

    public CreateRecipeCommandHandler(
        IMizanDbContext context, IResourceAccess resources,
        ICurrentUserService currentUser,
        ILogger<CreateRecipeCommandHandler> logger,
        HybridCache cache,
        IAchievementEvaluator? achievements = null)
    {
        _resources = resources;
        _context = context;
        _currentUser = currentUser;
        _logger = logger;
        _cache = cache;
        _achievements = achievements;
    }

    public async Task<CreateRecipeResult> Handle(CreateRecipeCommand request, CancellationToken cancellationToken)
    {
        if (!_currentUser.UserId.HasValue)
        {
            throw new UnauthorizedAccessException("User must be authenticated");
        }

        var userId = _currentUser.UserId.Value;
        var foods = await RecipeWriting.FoodsAsync(
            _context, request.Ingredients, userId, "One or more ingredients are unavailable to you", cancellationToken);
        await _resources.EnsureHouseholdAsync(request.HouseholdId, "You are not a member of this household", cancellationToken);

        var recipe = new Recipe
        {
            Id = Guid.NewGuid(),
            UserId = _currentUser.UserId.Value,
            HouseholdId = request.HouseholdId,
            Title = request.Title,
            Description = request.Description,
            Instructions = RecipeWriting.Method(null, request.Instructions, request.Steps, request.Notes),
            Servings = request.Servings,
            PrepTimeMinutes = request.PrepTimeMinutes,
            CookTimeMinutes = request.CookTimeMinutes,
            ImageUrl = request.ImageUrl,
            IsPublic = request.IsPublic,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        recipe.Ingredients = RecipeWriting.Ingredients(recipe.Id, request.Ingredients);
        recipe.Sources = RecipeWriting.Sources(recipe.Id, request.Sources);

        // No nutrition is stored. It is summed from the ingredients on read by
        // RecipeNutritionCalculator, so it cannot drift when a food changes -
        // see docs/ARCHITECTURE.md#navigation-and-logging. Nor is there a circular-dependency check to
        // run: reuse goes through preparations, which reference a derived Food.
        _context.Recipes.Add(recipe);

        // Stated nutrition stands in only while the lines cannot be summed. It is the person's word
        // for a serving, so it stays through edits until they change or clear it (#239).
        if (request.StatedNutritionPerServing is { } stated)
        {
            _context.RecipeNutritionSnapshots.Add(new RecipeNutritionSnapshot
            {
                RecipeId = recipe.Id,
                Calories = stated.Calories,
                ProteinGrams = stated.ProteinGrams,
                CarbsGrams = stated.CarbsGrams,
                FatGrams = stated.FatGrams,
                FiberGrams = stated.FiberGrams,
                Servings = recipe.Servings,
                IngredientsFingerprint = RecipeFingerprint.Of(recipe.Ingredients),
                Source = RecipeNutritionSnapshot.StatedSource,
                CapturedAt = DateTime.UtcNow,
            });
        }

        await _context.SaveChangesAsync(cancellationToken);

        await _cache.RemoveByTagAsync(CacheTags.Recipes, cancellationToken);

        if (_achievements is not null)
        {
            await _achievements.EvaluateAsync(cancellationToken, ["recipes_created"]);
        }

        _logger.LogInformation("[CreateRecipe] Created {RecipeId} with {Count} ingredients",
            recipe.Id, recipe.Ingredients.Count);

        return new CreateRecipeResult
        {
            Id = recipe.Id,
            Slug = recipe.Slug,
            Title = recipe.Title,
            UnresolvedIngredients = RecipeWriting.Unresolved(recipe.Ingredients, foods),
        };
    }
}
