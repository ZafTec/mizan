using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Hybrid;
using Mizan.Application.Common;
using Mizan.Application.Interfaces;

namespace Mizan.Application.Commands;

public record DeleteRecipeCommand : IRequest<DeleteRecipeResult>
{
    public Guid Id { get; init; }
}

public record DeleteRecipeResult
{
    public bool Success { get; init; }
    public string? Message { get; init; }
}

public class DeleteRecipeCommandHandler : IRequestHandler<DeleteRecipeCommand, DeleteRecipeResult>
{
    private readonly IMizanDbContext _context;
    private readonly ICurrentUserService _currentUser;
    private readonly HybridCache _cache;
    private readonly StoredPhotos _photos;

    public DeleteRecipeCommandHandler(
        IMizanDbContext context, ICurrentUserService currentUser, HybridCache cache, StoredPhotos photos)
    {
        _context = context;
        _currentUser = currentUser;
        _cache = cache;
        _photos = photos;
    }

    public async Task<DeleteRecipeResult> Handle(DeleteRecipeCommand request, CancellationToken cancellationToken)
    {
        if (!_currentUser.UserId.HasValue)
        {
            return new DeleteRecipeResult { Success = false, Message = "Unauthorized" };
        }

        var recipe = await _context.Recipes
            .FirstOrDefaultAsync(r => r.Id == request.Id, cancellationToken);

        if (recipe == null)
        {
            return new DeleteRecipeResult { Success = false, Message = "Recipe not found" };
        }

        // The role the request carries, not the account row: a service acting for an administrator
        // without the admin key acts as an ordinary user (docs/ARCHITECTURE.md).
        var isAdmin = _currentUser.IsInRole("admin");

        if (recipe.UserId != _currentUser.UserId && !isAdmin)
        {
            return new DeleteRecipeResult { Success = false, Message = "You do not have permission to delete this recipe" };
        }

        var mealPlanUsage = await _context.PlanEntries
            .Where(e => e.RecipeId == request.Id)
            .Select(e => e.MealPlanId)
            .Distinct()
            .CountAsync(cancellationToken);

        if (mealPlanUsage > 0)
        {
            return new DeleteRecipeResult
            {
                Success = false,
                Message = $"Cannot delete recipe. It is currently used in {mealPlanUsage} meal plan(s). Please remove it from all meal plans first or archive it instead."
            };
        }

        await _photos.StageRemovalAsync([recipe.ImageUrl], cancellationToken);
        _context.Recipes.Remove(recipe);
        await _context.SaveChangesAsync(cancellationToken);

        await _cache.RemoveByTagAsync(CacheTags.Recipes, cancellationToken);

        return new DeleteRecipeResult { Success = true, Message = "Recipe deleted successfully" };
    }
}
