using System.Globalization;
using Mizan.Contracts.Planning;

namespace Mizan.Telegram.Bot;

/// <summary>
/// The cost lines of the /plan and /shop replies, as plain text: escape them
/// with the rest of the message. Every number comes from the API; nothing here
/// adds or prices anything. A line is null when the API sent no cost, so a
/// region without prices shows no cost line at all.
/// </summary>
public static class PlanCostText
{
    /// <summary>
    /// "Cost: ETB 245.50" for a plan day, when the day has priced items, and
    /// ", over the ETB 200.00 daily budget" when the API marked the day over it.
    /// </summary>
    public static string? Day(PlanDayViewDto view)
    {
        if (view.Day.Cost is not { } cost) return null;
        var line = $"Cost: {Money(cost, view.Currency)}";
        if (view.Day.OverBudget == true && view.Rules.DailyBudget is { } budget)
            line += $", over the {Money(budget, view.Rules.Currency ?? view.Currency)} daily budget";
        return line;
    }

    /// <summary>
    /// "Total: ETB 1,234.00 (estimated), 2 items without a price" for a shopping list. When whole packs cost more than
    /// the amounts used, both show: "Total: ETB 1,300.00 to buy, ETB 1,234.00 used" (#231).
    /// </summary>
    public static string? List(ShoppingListDetailDto list)
    {
        if (list.TotalCost is not { } total) return Budget(list);
        var line = list.TotalCostToBuy is { } toBuy && toBuy != total
            ? $"Total: {Money(toBuy, list.Currency)} to buy, {Money(total, list.Currency)} used"
            : $"Total: {Money(total, list.Currency)}";
        if (string.Equals(list.CostConfidence, "Estimated", StringComparison.OrdinalIgnoreCase)) line += " (estimated)";
        if (list.UnpricedCount > 0) line += list.UnpricedCount == 1 ? ", 1 item without a price" : $", {list.UnpricedCount} items without a price";
        return Budget(list) is { } budget ? line + "\n" + budget : line;
    }

    /// <summary>"Paid: ETB 400.00. Budget: ETB 1,500.00, ETB 266.00 left", as far as the list has either.</summary>
    private static string? Budget(ShoppingListDetailDto list)
    {
        var paid = list.PaidTotal > 0 ? $"Paid: {Money(list.PaidTotal, list.Currency)}" : null;
        var budget = list is { Budget: { } amount, BudgetLeft: { } left }
            ? $"Budget: {Money(amount, list.Currency)}, {Money(Math.Abs(left), list.Currency)} {(left < 0 ? "over" : "left")}"
            : null;
        return paid is null ? budget : budget is null ? paid : $"{paid}. {budget}";
    }

    /// <summary>
    /// The price after an item's name, " · ETB 120.00", or nothing. A food sold in packs shows the packs to buy and
    /// what they cost, " · 2 packs, ETB 240.00" (#231).
    /// </summary>
    public static string Item(ShoppingListItemDto item, string currency) => item switch
    {
        { CostBasis: Mizan.Domain.Pricing.CostBasis.Pack, Packs: { } packs, CostToBuy: { } toBuy } =>
            $" · {(packs == 1 ? "1 pack" : $"{packs} packs")}, {Money(toBuy, currency)}",
        { Cost: { } cost } => $" · {Money(cost, currency)}",
        _ => string.Empty,
    };

    private static string Money(decimal amount, string currency) => Mizan.Domain.Pricing.Money.Format(amount, currency);
}
