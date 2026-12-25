using System.Globalization;

namespace Mizan.Domain.Pricing;

/// <summary>What a plan costs in words. A plan shorter than a week has a real cost for its days and only a projection for a week (#193).</summary>
public static class PlanCostWords
{
    /// <summary>True when a week of the plan was never planned: its weekly cost is its days' cost scaled up.</summary>
    public static bool WeekIsProjected(int durationDays) => durationDays < 7;

    /// <summary>"ETB 432.00 for 1 day (about ETB 3,024.00 a week)", "ETB 700.00 a week", or null when nothing is priced.</summary>
    public static string? Say(int pricedItems, decimal total, decimal weekly, int durationDays, string? currency) =>
        pricedItems == 0 ? null
        : WeekIsProjected(durationDays)
            ? string.Create(CultureInfo.InvariantCulture, $"{Money.Format(total, currency)} for {durationDays} {(durationDays == 1 ? "day" : "days")} (about {Money.Format(weekly, currency)} a week)")
            : $"{Money.Format(weekly, currency)} a week";
}
