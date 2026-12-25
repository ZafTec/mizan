using System.Globalization;
using System.Text;
using Mizan.Application.Planning;
using Mizan.Contracts.Ai;
using Mizan.Contracts.Planning;
using Mizan.Domain.Ai;
using Mizan.Domain.Pricing;

namespace Mizan.Application.Ai.Tools;

/// <summary>
/// What the planning task tools tell the assistant's model and show the person
/// (docs/PLANNING.md#ai-planning): plain text with the ids the next call needs, and the typed
/// cards built from the same results.
/// </summary>
public static class AiPlanningTools
{
    public static PlanPreviewCardData Preview(GeneratedPlanDto draft) => new(
        draft.Plan.Id,
        draft.Plan.Name,
        draft.Plan.Status,
        draft.Plan.StartDate,
        draft.Plan.DurationDays,
        draft.Plan.EntryCount,
        draft.Unresolved.Count,
        draft.BudgetCeiling,
        draft.Cost.PricedItems == 0 ? null : draft.Cost.WeeklyTotal,
        draft.Cost.Currency,
        draft.Violations,
        draft.Plan.Slug,
        draft.Cost.WeeklyCostIsProjected);

    /// <summary>What the model reads back: each draft with its ids, entries, cost and problems, in plain lines.</summary>
    internal static string DescribeGenerated(GenerateMealPlanResult result)
    {
        var text = new StringBuilder();
        foreach (var draft in result.Drafts)
        {
            var plan = draft.Plan;
            var costs = PlanCostWords.Say(draft.Cost.PricedItems, draft.Cost.Total, draft.Cost.WeeklyTotal, plan.DurationDays, draft.Cost.Currency);
            text.Append(CultureInfo.InvariantCulture,
                $"Drafted \"{plan.Name}\" (plan {plan.Id}, {plan.Status}): {plan.DurationDays} days, {plan.EntryCount} entries, "
                + $"{costs ?? "cost not known, because nothing in it has a price in this region yet"} ({draft.Cost.PricedItems} of {draft.Cost.TotalItems} lines priced)");
            if (draft.BudgetCeiling is { } ceiling) text.Append(CultureInfo.InvariantCulture, $" against a {Money.Format(ceiling, plan.Rules.Currency ?? draft.Cost.Currency)} budget");
            text.Append(".\n");
            foreach (var day in plan.Days)
            {
                var entries = day.Slots.SelectMany(s => s.Entries).ToList();
                if (entries.Count == 0) continue;
                text.Append(CultureInfo.InvariantCulture, $"Day {day.DayIndex}: ")
                    .Append(string.Join("; ", entries.Select(Entry)))
                    .Append('\n');
            }
            // Code's verdict, not the model's: what the draft does not meet, with amounts and targets.
            text.Append("Checked: ").Append(draft.Note).Append('\n');
            foreach (var unmet in draft.Unmet)
                text.Append("Not met (days counted from 1): ").Append(unmet).Append('\n');
            foreach (var line in draft.Unresolved)
                text.Append(CultureInfo.InvariantCulture, $"To review, day {line.DayIndex} {line.Slot}: {line.Text} ({line.Reason})\n");
        }
        foreach (var skipped in result.Skipped)
            text.Append(CultureInfo.InvariantCulture, $"No draft for the {Money.Format(skipped.BudgetCeiling, null)} budget: {skipped.Reason}\n");
        text.Append("A draft is not active until the user accepts it in the app.");
        return text.ToString();
    }

    /// <summary>What a plan costs, and how its budget stands when it has one.</summary>
    internal static string? DescribeMoney(MealPlanDetailDto plan)
    {
        var cost = plan.TotalCost is { } total ? $"It costs {Money.Format(total, plan.Currency)} so far" : null;
        if (plan.Budget is not { } budget) return cost is null ? null : cost + ", with no budget.";
        if (budget.OtherCurrency) return $"{cost ?? "Nothing is priced"}. Its budget, {Money.Format(budget.Amount, budget.Currency)}, is in another currency.";
        return $"{cost ?? "Nothing is priced"} of a {Money.Format(budget.Amount, budget.Currency)} budget; "
            + (budget.Over ? $"{Money.Format(-(budget.Left ?? 0), budget.Currency)} over." : $"{Money.Format(budget.Left ?? 0, budget.Currency)} left.");
    }

    internal static string DescribeSwaps(PlanSwapsDto swaps)
    {
        if (swaps.Swaps.Count == 0) return "Nothing priced here is cheaper and keeps each day's targets.";
        var text = new StringBuilder();
        if (swaps.OverBy is { } over) text.Append($"The plan is {Money.Format(over, swaps.Currency)} over its budget.\n");
        foreach (var swap in swaps.Swaps.Take(12))
        {
            var entry = swap.Entry;
            var to = entry.RecipeId is { } recipe
                ? string.Create(CultureInfo.InvariantCulture, $"recipeId {recipe}, servings {entry.Servings:0.##}")
                : string.Create(CultureInfo.InvariantCulture, $"foodId {entry.FoodId}, grams {entry.Grams:0}");
            text.Append(CultureInfo.InvariantCulture, $"Day {swap.DayIndex} {swap.Slot}, entry {swap.EntryId}: {swap.FromName} to {swap.ToName} ({to}) saves {Money.Format(swap.Saving, swaps.Currency)}.\n");
        }
        return text.ToString().TrimEnd();
    }

    internal static string DescribeLists(IReadOnlyCollection<ShoppingListSummaryDto> lists) => lists.Count == 0
        ? "There are no shopping lists."
        : string.Join('\n', lists.Select(l => $"\"{l.Name}\" (list {l.Id}): {l.TotalItems} items, {l.CheckedItems} ticked."));

    internal static string DescribeList(ShoppingListDetailDto list)
    {
        var text = new StringBuilder();
        text.Append(CultureInfo.InvariantCulture, $"\"{list.Name}\" (list {list.Id}): {list.TotalItems} items, {list.CheckedItems} ticked, {list.AtHomeItems} at home.");
        if (list.ExpectedTotal is { } expected) text.Append($" It comes to {Money.Format(expected, list.Currency)}, {Money.Format(list.PaidTotal, list.Currency)} of it paid.");
        if (list.Budget is { } budget)
        {
            text.Append($" The budget is {Money.Format(budget, list.BudgetCurrency ?? list.Currency)}");
            text.Append(list.BudgetLeft is { } left
                ? left < 0 ? $"; {Money.Format(-left, list.Currency)} over." : $"; {Money.Format(left, list.Currency)} left."
                : ".");
        }
        // One food can have a line for a prep session and one for the rest of the plan (#187), so each line stands under its session.
        var bySession = list.Items.GroupBy(i => i.PrepSessionTitle).ToList();
        foreach (var session in bySession)
        {
            if (bySession.Count > 1 || session.Key is not null)
                text.Append(session.Key is { } title ? $"\nFor \"{title}\":" : "\nFor the rest of the plan:");
            foreach (var item in session) text.Append(Line(item, list.Currency));
        }
        return text.ToString();
    }

    private static string Line(ShoppingListItemDto item, string? currency)
    {
        var state = item.PaidPrice is { } paid ? $"paid {Money.Format(paid, item.PaidCurrency)}"
            : item.HaveAtHome ? "at home"
            : item.IsChecked ? "ticked"
            : item.CostToBuy is { } cost ? $"about {Money.Format(cost, currency)}" : "no price";
        return $"\n{item.Id} {item.ItemName}{(item.AmountText is { } amount ? $" {amount}" : "")}: {state}";
    }

    internal static string DescribeDay(PlanDayViewDto view)
    {
        var day = view.Day;
        var text = new StringBuilder();
        text.Append(CultureInfo.InvariantCulture,
            $"Day {day.DayIndex} ({view.Date:yyyy-MM-dd}) of \"{view.PlanName}\" (plan {view.PlanId}): ");
        var entries = day.Slots.SelectMany(s => s.Entries).ToList();
        text.Append(entries.Count == 0 ? "no entries" : string.Join("; ", entries.Select(Entry)));
        text.Append(CultureInfo.InvariantCulture,
            $". Totals: {day.Totals.Calories:0} kcal, P {day.Totals.ProteinGrams:0} g, C {day.Totals.CarbsGrams:0} g, F {day.Totals.FatGrams:0} g.");
        foreach (var violation in day.Violations) text.Append(" Violation: ").Append(violation.Message);
        return text.ToString();
    }

    internal static string Entry(PlanEntryDto entry)
    {
        var what = entry.Kind switch
        {
            "Recipe" => string.Create(CultureInfo.InvariantCulture, $"{entry.RecipeTitle} x{entry.Servings:0.##}"),
            "Food" => string.Create(CultureInfo.InvariantCulture, $"{entry.FoodName} {entry.Grams:0} g"),
            "Note" => $"\"{entry.Text}\" (note)",
            _ => $"\"{entry.Text}\" (text)",
        };
        return $"{entry.Slot} {entry.Id} {what}";
    }
}
