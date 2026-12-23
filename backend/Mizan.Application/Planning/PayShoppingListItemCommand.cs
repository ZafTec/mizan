using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Hybrid;
using Mizan.Application.Common;
using Mizan.Application.Exceptions;
using Mizan.Application.Interfaces;
using Mizan.Application.Prices;
using Mizan.Contracts.Planning;
using Mizan.Domain.Entities;
using Mizan.Domain.Pricing;

namespace Mizan.Application.Planning;

/// <summary>
/// Records what a person paid for one line and ticks it. When the line is a catalogue food with a known amount,
/// the price is also kept as theirs (<see cref="FoodPurchase"/>), so their next plans and lists cost what they
/// really pay (docs/PLANNING.md#prices). Entering it again replaces it.
/// </summary>
public record PayShoppingListItemCommand(Guid ItemId, decimal Price, decimal? Quantity = null, string? Unit = null) : IRequest<ShoppingItemPaidResult>;

public class PayShoppingListItemCommandValidator : AbstractValidator<PayShoppingListItemCommand>
{
    public PayShoppingListItemCommandValidator()
    {
        RuleFor(x => x.ItemId).NotEmpty();
        RuleFor(x => x.Price).GreaterThan(0).WithMessage("What you paid must be above zero.").LessThan(10_000_000m);
        RuleFor(x => x.Quantity).GreaterThan(0).When(x => x.Quantity.HasValue).WithMessage("The amount must be above zero.");
        RuleFor(x => x.Unit).Must(PriceUnits.IsValid).When(x => !string.IsNullOrWhiteSpace(x.Unit))
            .WithMessage($"Unit must be one of: {string.Join(", ", PriceUnits.All)}.");
        RuleFor(x => x).Must(x => x.Quantity.HasValue == !string.IsNullOrWhiteSpace(x.Unit)).WithName("Quantity")
            .WithMessage("Give the amount with its unit, or neither.");
    }
}

public class PayShoppingListItemCommandHandler : IRequestHandler<PayShoppingListItemCommand, ShoppingItemPaidResult>
{
    private readonly IMizanDbContext _context;
    private readonly ShoppingListAccess _access;
    private readonly PriceBookReader _prices;
    private readonly HybridCache _cache;

    public PayShoppingListItemCommandHandler(IMizanDbContext context, ShoppingListAccess access, PriceBookReader prices, HybridCache cache)
    {
        _context = context;
        _access = access;
        _prices = prices;
        _cache = cache;
    }

    public async Task<ShoppingItemPaidResult> Handle(PayShoppingListItemCommand request, CancellationToken cancellationToken)
    {
        var userId = _access.RequireUserId();
        var item = await _access.LoadEditableItemAsync(request.ItemId, cancellationToken);
        var region = await _prices.RegionForAsync(userId, cancellationToken);
        var now = DateTime.UtcNow;
        var price = Math.Round(request.Price, 2);

        item.PaidPrice = price;
        item.PaidCurrency = region.Currency;
        item.PaidAt = now;
        item.IsChecked = true;
        item.HaveAtHome = false;
        item.ShoppingList.UpdatedAt = now;

        var (perKg, message) = await RememberAsync(request, item, price, region, userId, now, cancellationToken);
        await _context.SaveChangesAsync(cancellationToken);
        await ShoppingPaid.InvalidateAsync(_cache, item.ShoppingList, userId, cancellationToken);
        return new ShoppingItemPaidResult(price, region.Currency, perKg, message);
    }

    /// <summary>Keeps the price as the person's own for the food, or says why it cannot.</summary>
    private async Task<(decimal? PerKg, string? Message)> RememberAsync(
        PayShoppingListItemCommand request, ShoppingListItem item, decimal price, PriceRegionInfo region, Guid userId, DateTime now, CancellationToken cancellationToken)
    {
        await ShoppingPaid.ForgetAsync(_context, item.Id, userId, cancellationToken);
        var food = item.FoodId is { } foodId ? await _context.Foods.AsNoTracking().FirstOrDefaultAsync(f => f.Id == foodId, cancellationToken) : null;
        if (food is null) return (null, "The price is on your list. It is not kept for later, because the line is not linked to a food.");

        var (quantity, unit) = (request.Quantity, request.Unit);
        if (quantity is null)
        {
            // Whole packs are what a shopper pays for, so a line sold in packs was paid by the pack.
            var quotes = await _prices.QuotesAsync([food], region, cancellationToken);
            var packs = item.Grams is { } needed && quotes.TryGetValue(food.Id, out var quote) && quote.PackGrams is { } size
                ? PackCost.For(needed, quote.PricePerGram, size, quote.PackPrice).Packs * size
                : null;
            (quantity, unit) = (packs ?? item.Grams, PriceUnits.Gram);
        }
        var row = new FoodPrice { FoodId = food.Id, Price = price, Quantity = quantity ?? 0, Unit = PriceUnits.Normalize(unit!) };
        if (quantity is null || PriceBook.PerGram(row, food) is not { } perGram)
            return (null, "The price is on your list. It is not kept for later, because the amount is not known in grams.");

        var perKg = PriceBook.PerKg(perGram);
        _context.FoodPurchases.Add(new FoodPurchase
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            FoodId = food.Id,
            RegionCode = region.Code,
            Price = price,
            Quantity = row.Quantity,
            Unit = row.Unit,
            PricePerKg = perKg,
            ShoppingListItemId = item.Id,
            PaidAt = now,
            CreatedAt = now,
        });
        return (perKg, null);
    }
}

/// <summary>Takes back what was entered as paid for a line. The tick stays; the price the person's own prices learnt from it goes.</summary>
public record ClearPaidShoppingListItemCommand(Guid ItemId) : IRequest<Unit>;

public class ClearPaidShoppingListItemCommandHandler : IRequestHandler<ClearPaidShoppingListItemCommand, Unit>
{
    private readonly IMizanDbContext _context;
    private readonly ShoppingListAccess _access;
    private readonly HybridCache _cache;

    public ClearPaidShoppingListItemCommandHandler(IMizanDbContext context, ShoppingListAccess access, HybridCache cache)
    {
        _context = context;
        _access = access;
        _cache = cache;
    }

    public async Task<Unit> Handle(ClearPaidShoppingListItemCommand request, CancellationToken cancellationToken)
    {
        var userId = _access.RequireUserId();
        var item = await _access.LoadEditableItemAsync(request.ItemId, cancellationToken);
        item.PaidPrice = null;
        item.PaidCurrency = null;
        item.PaidAt = null;
        item.ShoppingList.UpdatedAt = DateTime.UtcNow;
        await ShoppingPaid.ForgetAsync(_context, item.Id, userId, cancellationToken);
        await _context.SaveChangesAsync(cancellationToken);
        await ShoppingPaid.InvalidateAsync(_cache, item.ShoppingList, userId, cancellationToken);
        return Unit.Value;
    }
}

internal static class ShoppingPaid
{
    /// <summary>
    /// Drops the person's purchase entered on a line. One that another member of the household entered stays theirs and is
    /// only let go of by the line, because it prices their plans.
    /// </summary>
    public static async Task ForgetAsync(IMizanDbContext context, Guid itemId, Guid userId, CancellationToken cancellationToken)
    {
        var purchase = await context.FoodPurchases.FirstOrDefaultAsync(p => p.ShoppingListItemId == itemId, cancellationToken);
        if (purchase is null) return;
        if (purchase.UserId == userId) context.FoodPurchases.Remove(purchase);
        else purchase.ShoppingListItemId = null;
    }

    /// <summary>A paid price changes the list and every cost this person sees.</summary>
    public static async Task InvalidateAsync(HybridCache cache, ShoppingList list, Guid userId, CancellationToken cancellationToken)
    {
        await ShoppingListAccess.InvalidateAsync(cache, list, cancellationToken);
        await cache.RemoveByTagAsync(CacheTags.PriceRegion(userId), cancellationToken);
    }
}
