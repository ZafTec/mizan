using FluentValidation;
using Mizan.Application.Prices;
using Mizan.Contracts.Planning;
using Mizan.Domain.Entities;
using Mizan.Domain.Planning;
using Mizan.Domain.Pricing;

namespace Mizan.Application.Planning;

/// <summary>
/// The currency and the size of a plan's budget. A budget is never required, and one without a currency is in the
/// price region's of the person who follows the plan, so nobody types a currency to say what they mean to spend.
/// </summary>
public sealed class PlanBudgets
{
    private readonly PriceBookReader _prices;

    public PlanBudgets(PriceBookReader prices) => _prices = prices;

    /// <summary>The rules with the budget's currency filled in from the region of <paramref name="personId"/>.</summary>
    public async Task<PlanRulesDto?> WithCurrencyAsync(PlanRulesDto? rules, Guid personId, CancellationToken cancellationToken)
    {
        if (rules is null || (rules.WeeklyBudget is null && rules.DailyBudget is null) || !string.IsNullOrWhiteSpace(rules.Currency)) return rules;
        return rules with { Currency = (await _prices.RegionForAsync(personId, cancellationToken)).Currency };
    }

    /// <summary>
    /// The rules a plan made from a template starts with. The budget asked for wins, and an empty one means none.
    /// Otherwise the template's budget is kept for the people who eat, when it is in the person's currency: an
    /// amount in another currency says nothing about what they pay.
    /// </summary>
    public async Task<PlanRules> FromTemplateAsync(
        MealPlan template, int people, PlanBudgetRequest? budget, Guid personId, CancellationToken cancellationToken)
    {
        var rules = PlanRulesMapping.ToDto(template.Rules);
        var currency = (await _prices.RegionForAsync(personId, cancellationToken)).Currency;
        if (budget is not null)
        {
            rules = rules with
            {
                WeeklyBudget = budget.Weekly,
                DailyBudget = budget.Daily,
                Currency = string.IsNullOrWhiteSpace(budget.Currency) ? currency : budget.Currency,
            };
        }
        else if (template.Rules.HasBudget)
        {
            var same = string.Equals(rules.Currency, currency, StringComparison.OrdinalIgnoreCase);
            decimal? Share(decimal? amount) => same && amount is { } a ? Math.Round(a * people / Math.Max(1, template.People), 2) : null;
            rules = rules with { WeeklyBudget = Share(rules.WeeklyBudget), DailyBudget = Share(rules.DailyBudget), Currency = same ? rules.Currency : null };
        }
        return PlanRulesMapping.ToDomain(rules);
    }

    /// <summary>The budget against the cost, over the plan's days; null without a budget.</summary>
    public static PlanBudgetDto? Of(MealPlan plan, PlanCost cost, string currency)
    {
        if (plan.Rules.BudgetFor(plan.DurationDays) is not { } amount) return null;
        var other = !string.Equals(plan.Rules.Currency, currency, StringComparison.OrdinalIgnoreCase);
        var standing = other ? null : BudgetStanding.Of(amount, cost.TotalCost ?? 0m);
        return new PlanBudgetDto
        {
            Amount = amount,
            Weekly = plan.Rules.WeeklyBudget,
            Daily = plan.Rules.DailyBudget,
            Currency = plan.Rules.Currency ?? currency,
            Spent = standing?.Spent,
            Left = standing?.Left,
            Share = standing?.Share,
            Over = standing?.Over ?? false,
            OtherCurrency = other,
            UnpricedItems = cost.Summary.Unpriced.Count(),
        };
    }
}

/// <summary>What a budget request may hold: amounts above zero, and a three-letter currency or none.</summary>
public sealed class PlanBudgetRequestValidator : AbstractValidator<PlanBudgetRequest>
{
    public PlanBudgetRequestValidator()
    {
        RuleFor(b => b.Weekly).GreaterThan(0).When(b => b.Weekly.HasValue).WithMessage("A weekly budget must be above zero.");
        RuleFor(b => b.Daily).GreaterThan(0).When(b => b.Daily.HasValue).WithMessage("A daily budget must be above zero.");
        RuleFor(b => b.Currency).Length(3).When(b => !string.IsNullOrWhiteSpace(b.Currency)).WithMessage("Currency must be a three-letter code.");
    }
}

/// <summary>How many people a plan may be for.</summary>
public static class PlanPeople
{
    public const int Most = 20;
    public const string Message = "A plan is for 1 to 20 people.";

    public static IRuleBuilderOptions<T, int> ForAPlan<T>(this IRuleBuilder<T, int> rule) => rule.InclusiveBetween(1, Most).WithMessage(Message);

    public static IRuleBuilderOptions<T, int?> ForAPlan<T>(this IRuleBuilder<T, int?> rule) => rule.InclusiveBetween(1, Most).WithMessage(Message);
}
