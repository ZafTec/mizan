using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Hybrid;
using Mizan.Application.Common;
using Mizan.Application.Exceptions;
using Mizan.Application.Interfaces;
using Mizan.Contracts.Recipes;
using Mizan.Domain.Recipes;

namespace Mizan.Application.Commands;

/// <summary>Changes a recipe's steps and notes and nothing else (#361).</summary>
public record SetRecipeStepsCommand : SetRecipeStepsRequest, IRequest<SetRecipeStepsResult>
{
    public Guid RecipeId { get; init; }
}

[Mizan.Contracts.WebPage(Mizan.Contracts.WebPageAttribute.Recipe)]
public record SetRecipeStepsResult
{
    public Guid Id { get; init; }
    public string Slug { get; init; } = string.Empty;
    public string Title { get; init; } = string.Empty;

    /// <summary>How many steps the recipe has now.</summary>
    public int StepCount { get; init; }

    /// <summary>The method as it is stored, one step per line.</summary>
    public string? Instructions { get; init; }
}

public class SetRecipeStepsCommandValidator : AbstractValidator<SetRecipeStepsCommand>
{
    public SetRecipeStepsCommandValidator()
    {
        RuleFor(x => x.RecipeId).NotEmpty();
        RuleFor(x => x).Must(x => x.Steps is not null || x.Notes is not null).WithName("Steps").WithMessage("Send steps, notes or both.");
        Include(new RecipeMethodValidator());
    }
}

public class SetRecipeStepsCommandHandler(IMizanDbContext context, IResourceAccess resources, HybridCache cache)
    : IRequestHandler<SetRecipeStepsCommand, SetRecipeStepsResult>
{
    public async Task<SetRecipeStepsResult> Handle(SetRecipeStepsCommand request, CancellationToken cancellationToken)
    {
        var recipe = await context.Recipes.FirstOrDefaultAsync(r => r.Id == request.RecipeId, cancellationToken)
            ?? throw new EntityNotFoundException("Recipe", request.RecipeId);
        resources.EnsureOwnerOrAdmin(recipe.UserId, "You do not have permission to edit this recipe");

        recipe.Instructions = RecipeWriting.Method(recipe.Instructions, null, request.Steps, request.Notes);
        recipe.UpdatedAt = DateTime.UtcNow;
        await context.SaveChangesAsync(cancellationToken);
        await cache.RemoveByTagAsync(CacheTags.Recipes, cancellationToken);

        return new SetRecipeStepsResult
        {
            Id = recipe.Id,
            Slug = recipe.Slug,
            Title = recipe.Title,
            StepCount = RecipeMethod.Read(recipe.Instructions).Steps.Count,
            Instructions = recipe.Instructions,
        };
    }
}
