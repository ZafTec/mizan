using FluentValidation;
using MediatR;
using Microsoft.Extensions.Caching.Hybrid;
using Mizan.Application.Interfaces;
using Mizan.Contracts.Planning;
using Mizan.Domain.Planning;

namespace Mizan.Application.Planning;

/// <summary>Changes the fields of one item that were sent. Reviewing a generated line clears <c>NeedsReview</c>.</summary>
public record UpdateShoppingListItemCommand(Guid ItemId, UpdateShoppingListItemRequest Item) : IRequest<Unit>;

public class UpdateShoppingListItemCommandValidator : AbstractValidator<UpdateShoppingListItemCommand>
{
    public UpdateShoppingListItemCommandValidator()
    {
        RuleFor(x => x.ItemId).NotEmpty();
        RuleFor(x => x.Item).NotNull();
        RuleFor(x => x.Item.ItemName).NotEmpty().MaximumLength(255).When(x => x.Item.ItemName is not null);
        RuleFor(x => x.Item.Unit).MaximumLength(50);
        RuleFor(x => x.Item.Category).MaximumLength(100);
        RuleFor(x => x.Item.Amount).GreaterThan(0).When(x => x.Item.Amount.HasValue);
        RuleFor(x => x.Item.Grams).GreaterThan(0).When(x => x.Item.Grams.HasValue);
        RuleFor(x => x.Item.SortOrder).GreaterThanOrEqualTo(0).When(x => x.Item.SortOrder.HasValue);
    }
}

public class UpdateShoppingListItemCommandHandler : IRequestHandler<UpdateShoppingListItemCommand, Unit>
{
    private readonly IMizanDbContext _context;
    private readonly ShoppingListAccess _access;
    private readonly HybridCache _cache;

    public UpdateShoppingListItemCommandHandler(IMizanDbContext context, ShoppingListAccess access, HybridCache cache)
    {
        _context = context;
        _access = access;
        _cache = cache;
    }

    public async Task<Unit> Handle(UpdateShoppingListItemCommand request, CancellationToken cancellationToken)
    {
        var item = await _access.LoadEditableItemAsync(request.ItemId, cancellationToken);
        var change = request.Item;

        if (change.ItemName is not null && !FoodNameMatch.SameName(change.ItemName, item.ItemName))
        {
            item.ItemName = change.ItemName.Trim();
            // A new name is a new item: link the food of that name, or none (#225).
            item.FoodId = await ShoppingItemFoods.NamedAsync(_context, item.ItemName, item.ShoppingList.UserId, cancellationToken);
        }
        else if (change.ItemName is not null)
        {
            item.ItemName = change.ItemName.Trim();
        }

        if (change.Amount.HasValue || change.Unit is not null || change.Grams.HasValue)
        {
            // One stored amount: a weight becomes grams and anything else clears them, so a
            // change from 500 g to 2 kg or to 3 pieces is what the list shows and prices (#224).
            // A field left out keeps its value: a new amount alone keeps the unit it had.
            var keepWeight = change.Grams is null && change.Amount is null && item.Grams.HasValue
                && change.Unit is not null && ShoppingAmounts.IsWeight(change.Unit);
            var stored = change.Grams.HasValue
                ? ShoppingAmounts.FromTyped(null, null, change.Grams)
                : keepWeight
                    ? new ShoppingAmount(item.Grams, null, null)
                    : ShoppingAmounts.FromTyped(
                        change.Amount ?? item.Amount,
                        change.Unit ?? (item.Grams.HasValue ? "g" : item.Unit),
                        null);
            item.Grams = stored.Grams;
            item.Amount = stored.Amount;
            item.Unit = stored.Unit;
        }
        if (change.Category is not null) item.Category = string.IsNullOrWhiteSpace(change.Category) ? null : change.Category.Trim();
        if (change.IsChecked.HasValue) item.IsChecked = change.IsChecked.Value;
        if (change.HaveAtHome.HasValue) item.HaveAtHome = change.HaveAtHome.Value;
        if (change.SortOrder.HasValue) item.SortOrder = change.SortOrder.Value;
        if (change.NeedsReview.HasValue) item.NeedsReview = change.NeedsReview.Value;

        item.ShoppingList.UpdatedAt = DateTime.UtcNow;
        await _context.SaveChangesAsync(cancellationToken);
        await ShoppingListAccess.InvalidateAsync(_cache, item.ShoppingList, cancellationToken);
        return Unit.Value;
    }
}
