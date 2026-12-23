using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Hybrid;
using Mizan.Application.Exceptions;
using Mizan.Application.Interfaces;
using Mizan.Contracts.Planning;
using Mizan.Domain.Entities;
using Mizan.Domain.Planning;

namespace Mizan.Application.Planning;

/// <summary>
/// Builds a shopping list from a plan with <see cref="ShoppingAggregator"/>:
/// recipe lines scaled by servings, grams summed per food, unconvertible lines
/// and text entries kept for review, grouped by prep session. A new list is
/// created, or an existing list's items are replaced.
/// </summary>
public record GenerateShoppingListCommand(Guid PlanId, string? Name, Guid? ReplaceListId) : IRequest<GenerateShoppingListResult>;

public class GenerateShoppingListCommandValidator : AbstractValidator<GenerateShoppingListCommand>
{
    public GenerateShoppingListCommandValidator()
    {
        RuleFor(x => x.PlanId).NotEmpty();
        RuleFor(x => x.Name).MaximumLength(255);
    }
}

public class GenerateShoppingListCommandHandler : IRequestHandler<GenerateShoppingListCommand, GenerateShoppingListResult>
{
    private readonly IMizanDbContext _context;
    private readonly PlanAccess _plans;
    private readonly ShoppingListAccess _lists;
    private readonly PlanShoppingLists _planLists;
    private readonly HybridCache _cache;

    public GenerateShoppingListCommandHandler(
        IMizanDbContext context, PlanAccess plans, ShoppingListAccess lists, PlanShoppingLists planLists, HybridCache cache)
    {
        _context = context;
        _plans = plans;
        _lists = lists;
        _planLists = planLists;
        _cache = cache;
    }

    public async Task<GenerateShoppingListResult> Handle(GenerateShoppingListCommand request, CancellationToken cancellationToken)
    {
        var userId = _plans.RequireUserId();
        var plan = await _plans.LoadForReadingAsync(request.PlanId, cancellationToken);
        if (plan.Kind == PlanKind.Template)
            throw new DomainValidationException("Apply the template first, then make the list from the plan.");

        ShoppingList list;
        IReadOnlyList<ShoppingDraftItem> items;
        if (request.ReplaceListId is { } replaceId)
        {
            list = await _lists.LoadEditableAsync(replaceId, cancellationToken);
            items = await _planLists.UpdateAsync(list, plan, request.Name, cancellationToken);
        }
        else
        {
            (list, items) = await _planLists.MakeAsync(plan, userId, request.Name, cancellationToken);
        }

        await _context.SaveChangesAsync(cancellationToken);
        await ShoppingListAccess.InvalidateAsync(_cache, list, cancellationToken);
        return new GenerateShoppingListResult(list.Id, items.Count, items.Count(i => i.NeedsReview), list.Slug);
    }
}
