namespace Mizan.Domain.Pricing;

/// <summary>Where a budget stands once an amount is spent of it. The one place the plan and the shopping list work it out.</summary>
/// <param name="Left">Below zero when more is spent than the budget allows.</param>
/// <param name="Share">The share of the budget that is spent, 1 when all of it is.</param>
public sealed record BudgetStanding(decimal Budget, decimal Spent, decimal Left, decimal? Share, bool Over)
{
    public static BudgetStanding Of(decimal budget, decimal spent)
    {
        var (b, s) = (Math.Round(budget, 2), Math.Round(spent, 2));
        return new BudgetStanding(b, s, b - s, b > 0 ? Math.Round(s / b, 4) : null, s > b);
    }
}

/// <summary>One line of a shopping list, as its money is counted.</summary>
/// <param name="CostToBuy">What the line is expected to cost, in whole packs where they are known; null when it has no price.</param>
/// <param name="Paid">What was paid for it, once it was entered.</param>
public readonly record struct ShoppingMoneyLine(decimal? CostToBuy, decimal? Paid, bool Ticked, bool AtHome);

/// <summary>
/// What a shopping list costs in all: what was paid, and what the rest is expected to cost. A line at home costs
/// nothing. A line that was paid for counts at what was paid, never at its price too.
/// </summary>
/// <param name="Paid">What was entered as paid.</param>
/// <param name="ToBuy">What the lines still to buy are expected to cost.</param>
/// <param name="Expected">The whole list: paid, bought without a price entered, and still to buy.</param>
public sealed record ShoppingMoney(decimal Paid, decimal ToBuy, decimal Expected)
{
    public static ShoppingMoney Of(IEnumerable<ShoppingMoneyLine> lines)
    {
        decimal paid = 0, toBuy = 0, bought = 0;
        foreach (var line in lines)
        {
            if (line.Paid is { } price) paid += price;
            else if (line.AtHome) continue;
            else if (line.Ticked) bought += line.CostToBuy ?? 0m;
            else toBuy += line.CostToBuy ?? 0m;
        }
        return new ShoppingMoney(Math.Round(paid, 2), Math.Round(toBuy, 2), Math.Round(paid + bought + toBuy, 2));
    }
}
