using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Hybrid;
using Mizan.Application.Exceptions;
using Mizan.Application.Interfaces;
using Mizan.Application.Prices;
using Mizan.Contracts.Planning;

namespace Mizan.Application.Planning;

/// <summary>Changes a list's name or its budget; what is left out stays.</summary>
public record UpdateShoppingListCommand(Guid Id, string? Name = null, ShoppingBudgetRequest? Budget = null) : IRequest<Unit>;

public class UpdateShoppingListCommandValidator : AbstractValidator<UpdateShoppingListCommand>
{
    public UpdateShoppingListCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x).Must(x => x.Name is not null || x.Budget is not null).WithMessage("Give a name or a budget to change.").WithName("Name");
        RuleFor(x => x.Name).NotEmpty().MaximumLength(255).When(x => x.Name is not null);
        RuleFor(x => x.Budget!.Amount).GreaterThan(0).When(x => x.Budget?.Amount is not null).WithMessage("A budget must be above zero.");
        RuleFor(x => x.Budget!.Currency).Length(3).When(x => !string.IsNullOrWhiteSpace(x.Budget?.Currency)).WithMessage("Currency must be a three-letter code.");
        RuleFor(x => x.Budget!).Must(b => !b.FromPlan || b.Amount is null).When(x => x.Budget is not null)
            .WithMessage("Give an amount, or keep the plan's budget; not both.");
    }
}

public class UpdateShoppingListCommandHandler : IRequestHandler<UpdateShoppingListCommand, Unit>
{
    private readonly IMizanDbContext _context;
    private readonly ShoppingListAccess _access;
    private readonly PriceBookReader _prices;
    private readonly HybridCache _cache;

    public UpdateShoppingListCommandHandler(IMizanDbContext context, ShoppingListAccess access, PriceBookReader prices, HybridCache cache)
    {
        _context = context;
        _access = access;
        _prices = prices;
        _cache = cache;
    }

    public async Task<Unit> Handle(UpdateShoppingListCommand request, CancellationToken cancellationToken)
    {
        var list = await _access.LoadEditableAsync(request.Id, cancellationToken);
        if (request.Name is not null) list.Name = request.Name.Trim();
        if (request.Budget is { FromPlan: true })
        {
            var plan = await _context.MealPlans.AsNoTracking().FirstOrDefaultAsync(p => p.Id == list.MealPlanId, cancellationToken)
                ?? throw new DomainValidationException("This list was not made from a plan, so it has no plan's budget to keep.");
            PlanShoppingLists.TakeBudget(list, plan);
        }
        else if (request.Budget is { } budget)
        {
            list.BudgetFromPlan = false;
            list.Budget = budget.Amount;
            list.BudgetCurrency = budget.Amount is null ? null
                : string.IsNullOrWhiteSpace(budget.Currency)
                    ? (await _prices.RegionForAsync(_access.RequireUserId(), cancellationToken)).Currency
                    : budget.Currency.Trim().ToUpperInvariant();
        }
        list.UpdatedAt = DateTime.UtcNow;
        await _context.SaveChangesAsync(cancellationToken);
        await ShoppingListAccess.InvalidateAsync(_cache, list, cancellationToken);
        return Unit.Value;
    }
}
