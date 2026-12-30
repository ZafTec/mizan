using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Hybrid;
using Mizan.Application.Common;
using Mizan.Application.Exceptions;
using Mizan.Application.Interfaces;
using Mizan.Domain.Entities;
using Mizan.Domain.Recipes;
using Mizan.Contracts.Recipes;

namespace Mizan.Application.Commands;

public record UpdateRecipeCommand : UpdateRecipeRequest, IRequest<UpdateRecipeResult>;

public record UpdateRecipeResult
{
    public bool Success { get; init; }
    public string? Message { get; init; }

    /// <summary>
    /// Measured lines with no linked food, or no weight in grams. While there is one, the recipe's nutrition
    /// is not calculated.
    /// </summary>
    public List<string> UnresolvedIngredients { get; init; } = new();
}

public class UpdateRecipeCommandValidator : AbstractValidator<UpdateRecipeCommand>
{
    public UpdateRecipeCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Title).NotEmpty().MaximumLength(255);
        RuleFor(x => x.Servings).GreaterThan(0);
        RuleFor(x => x.Ingredients).NotEmpty().WithMessage("At least one ingredient is required");
        RuleFor(x => x.StatedNutritionPerServing!).SetValidator(new StatedRecipeNutritionValidator()).When(x => x.StatedNutritionPerServing is not null);
        RuleFor(x => x.ClearStatedNutrition).Equal(false).When(x => x.StatedNutritionPerServing is not null)
            .WithMessage("Send new stated nutrition or clear it, not both.");
        RuleForEach(x => x.Ingredients).SetValidator(new RecipeIngredientValidator());
        Include(new RecipeMethodValidator());
        RuleFor(x => x.Sources!.Count).LessThanOrEqualTo(RecipeSourceRules.MaxSources).When(x => x.Sources is not null)
            .WithName("Sources").WithMessage($"A recipe holds at most {RecipeSourceRules.MaxSources} sources.");
        RuleForEach(x => x.Sources).SetValidator(new RecipeSourceValidator());
    }
}

public class UpdateRecipeCommandHandler : IRequestHandler<UpdateRecipeCommand, UpdateRecipeResult>
{
    private readonly IMizanDbContext _context;
    private readonly ICurrentUserService _currentUser;
    private readonly HybridCache _cache;
    private readonly StoredPhotos _photos;

    public UpdateRecipeCommandHandler(
        IMizanDbContext context, ICurrentUserService currentUser, HybridCache cache, StoredPhotos photos)
    {
        _context = context;
        _currentUser = currentUser;
        _cache = cache;
        _photos = photos;
    }

    public async Task<UpdateRecipeResult> Handle(UpdateRecipeCommand request, CancellationToken cancellationToken)
    {
        if (!_currentUser.UserId.HasValue)
        {
            return new UpdateRecipeResult { Success = false, Message = "Unauthorized" };
        }

        var recipe = await _context.Recipes
            .Include(r => r.Ingredients)
            .Include(r => r.Sources)
            .FirstOrDefaultAsync(r => r.Id == request.Id, cancellationToken);

        if (recipe == null)
        {
            return new UpdateRecipeResult { Success = false, Message = "Recipe not found" };
        }

        // The role the request carries, not the account row: a service acting for an administrator
        // without the admin key acts as an ordinary user (docs/ARCHITECTURE.md).
        var isAdmin = _currentUser.IsInRole("admin");

        if (recipe.UserId != _currentUser.UserId && !isAdmin)
        {
            return new UpdateRecipeResult { Success = false, Message = "You do not have permission to edit this recipe" };
        }

        var foods = await RecipeWriting.FoodsAsync(
            _context, request.Ingredients, recipe.UserId, "One or more ingredients are unavailable to this recipe's owner", cancellationToken);

        recipe.Title = request.Title;
        recipe.Description = request.Description;
        recipe.Instructions = RecipeWriting.Method(recipe.Instructions, request.Instructions, request.Steps, request.Notes);
        recipe.Servings = request.Servings;
        recipe.PrepTimeMinutes = request.PrepTimeMinutes;
        recipe.CookTimeMinutes = request.CookTimeMinutes;
        if (recipe.ImageUrl != request.ImageUrl) await _photos.StageRemovalAsync([recipe.ImageUrl], cancellationToken);
        recipe.ImageUrl = request.ImageUrl;
        recipe.IsPublic = request.IsPublic;
        recipe.UpdatedAt = DateTime.UtcNow;

        _context.RecipeIngredients.RemoveRange(recipe.Ingredients.ToList());
        recipe.Ingredients.Clear();
        _context.RecipeIngredients.AddRange(RecipeWriting.Ingredients(recipe.Id, request.Ingredients));

        // Left out, the sources stay: a quantity edit or an older client must not drop them.
        if (request.Sources is not null)
        {
            _context.RecipeSources.RemoveRange(recipe.Sources.ToList());
            recipe.Sources.Clear();
            _context.RecipeSources.AddRange(RecipeWriting.Sources(recipe.Id, request.Sources));
        }

        // Stated nutrition is the person's word for a serving, so an edit to the lines keeps it.
        // Only new values or a clear change it; imported values still retire on their own (#239).
        var snapshot = await _context.RecipeNutritionSnapshots.FirstOrDefaultAsync(s => s.RecipeId == recipe.Id, cancellationToken);
        if (request.ClearStatedNutrition && snapshot is { Source: RecipeNutritionSnapshot.StatedSource })
        {
            _context.RecipeNutritionSnapshots.Remove(snapshot);
        }
        else if (request.StatedNutritionPerServing is { } stated)
        {
            if (snapshot is null)
            {
                snapshot = new RecipeNutritionSnapshot { RecipeId = recipe.Id };
                _context.RecipeNutritionSnapshots.Add(snapshot);
            }
            snapshot.Calories = stated.Calories;
            snapshot.ProteinGrams = stated.ProteinGrams;
            snapshot.CarbsGrams = stated.CarbsGrams;
            snapshot.FatGrams = stated.FatGrams;
            snapshot.FiberGrams = stated.FiberGrams;
            snapshot.Servings = recipe.Servings;
            snapshot.IngredientsFingerprint = RecipeFingerprint.Of(recipe.Ingredients);
            snapshot.Source = RecipeNutritionSnapshot.StatedSource;
            snapshot.CapturedAt = DateTime.UtcNow;
        }

        // Nutrition is not stored, so there is nothing here to keep in step -
        // it is summed from the ingredients on read. That is the point of
        // dropping recipe_nutrition: it could not go stale if it does not exist.
        // A preparation derived from this recipe keeps its snapshot until it is
        // re-promoted, which is deliberate; see docs/ARCHITECTURE.md#navigation-and-logging.
        await _context.SaveChangesAsync(cancellationToken);

        await _cache.RemoveByTagAsync(CacheTags.Recipes, cancellationToken);

        return new UpdateRecipeResult
        {
            Success = true,
            Message = "Recipe updated successfully",
            UnresolvedIngredients = RecipeWriting.Unresolved(recipe.Ingredients.OrderBy(i => i.SortOrder), foods),
        };
    }
}
