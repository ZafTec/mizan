using CsCheck;
using FluentAssertions;
using Mizan.Domain.Planning;
using Xunit;
using static Mizan.Domain.Planning.BudgetRepair;

namespace Mizan.Tests.Oracles;

/// <summary>Laws of the budget repair, checked over generated drafts (README, "Laws").</summary>
public class BudgetRepairOracle
{
    private static readonly Gen<EntryNutrition> PerGram =
        Gen.Select(Gen.Int[0, 30], Gen.Int[0, 70], Gen.Int[0, 60], (p, c, f) =>
            new EntryNutrition((p * 4 + c * 4 + f * 9) / 100m, p / 100m, c / 100m, f / 100m, 0m));

    private static readonly Gen<Option> Food =
        Gen.Select(Gen.Guid, PerGram, Gen.Int[1, 200], (id, n, cost) => new Option(ItemKind.Food, id, id.ToString("N")[..6], n, cost / 100m));

    private static readonly Gen<(Option[] Options, Line[] Lines, Targets Targets, decimal Budget)> Draft =
        from options in Food.Array[1, 6]
        from picks in Gen.Select(Gen.Int[0, options.Length - 1], Gen.Int[1, 160], Gen.Int[0, 2]).Array[1, 8]
        from kcal in Gen.Int[0, 30]
        from protein in Gen.Int[0, 20]
        from carbs in Gen.Int[0, 30]
        from percent in Gen.Int[20, 120]
        let lines = picks.Select((p, i) =>
        {
            var (option, grams) = (options[p.Item1], p.Item2 * 5m);
            return new Line(i, p.Item3, ItemKind.Food, option.ItemId, option.Name, grams, Times(option.PerUnit, grams), option.CostPerUnit * grams);
        }).ToArray()
        select (options, lines,
            new Targets(kcal == 0 ? null : kcal * 100m, protein == 0 ? null : protein * 10m, carbs == 0 ? null : carbs * 10m),
            lines.Sum(l => l.Cost) * percent / 100m);

    /// <summary>The repaired plan is priced and eaten again from scratch: it costs less, by what the repair says, and every target met before is still met.</summary>
    [Fact]
    public void ARepair_SavesWhatItSays_AndBreaksNoTargetTheDayMet()
    {
        Draft.Sample(d =>
        {
            var (options, lines, targets, budget) = d;
            var cost = lines.Sum(l => l.Cost);
            var changes = Repair(lines, Days(lines), options, targets, cost, budget);

            var after = lines.ToArray();
            foreach (var change in changes)
            {
                var option = options.First(o => o.ItemId == change.ItemId);
                after[change.Index] = after[change.Index] with
                {
                    ItemId = option.ItemId,
                    Amount = change.Amount,
                    Nutrition = Times(option.PerUnit, change.Amount),
                    Cost = option.CostPerUnit * change.Amount,
                };
            }

            changes.Select(c => c.Index).Should().OnlyHaveUniqueItems();
            changes.Should().OnlyContain(c => c.Saving > 0);
            if (cost <= budget) changes.Should().BeEmpty();
            (cost - after.Sum(l => l.Cost)).Should().BeApproximately(changes.Sum(c => c.Saving), 0.0001m);

            var (before, now) = (Days(lines), Days(after));
            foreach (var day in before.Keys)
                foreach (var target in Met(before[day], targets))
                    Met(now[day], targets).Should().Contain(target);
        }, iter: 20_000);
    }

    /// <summary>
    /// PlanRuleCheck holds a day to its fat target too, a tenth either way, so a repair keeps that target as well.
    /// Fails until <see cref="Targets"/> carries the fat target.
    /// </summary>
    [Fact]
    public void ARepair_KeepsTheFatTargetTheDayMet()
    {
        Draft.Sample(d =>
        {
            var (options, lines, targets, budget) = d;
            var changes = Repair(lines, Days(lines), options, targets, lines.Sum(l => l.Cost), budget);
            var after = lines.ToArray();
            foreach (var change in changes)
            {
                var option = options.First(o => o.ItemId == change.ItemId);
                after[change.Index] = after[change.Index] with { Nutrition = Times(option.PerUnit, change.Amount) };
            }

            var (before, now) = (Days(lines), Days(after));
            // The day's own fat is its target, so every day meets it before the repair.
            foreach (var (day, eaten) in before)
                if (eaten.FatGrams > 0)
                    now[day].FatGrams.Should().BeInRange(eaten.FatGrams * 0.9m, eaten.FatGrams * 1.1m);
        }, iter: 5_000);
    }

    private static Dictionary<int, EntryNutrition> Days(IEnumerable<Line> lines) =>
        lines.GroupBy(l => l.DayIndex).ToDictionary(g => g.Key, g => g.Aggregate(EntryNutrition.Zero, (sum, l) => sum.Add(l.Nutrition)));

    /// <summary>The targets a day meets, as docs/PLANNING.md words them: a tenth either way for calories, a tenth under for protein, a hard ceiling for carbs.</summary>
    private static IEnumerable<string> Met(EntryNutrition day, Targets t)
    {
        const decimal hair = 0.000001m;
        if (t.Calories is { } kcal && day.Calories >= kcal * 0.9m - hair) yield return "calories floor";
        if (t.Calories is { } top && day.Calories <= top * 1.1m + hair) yield return "calories ceiling";
        if (t.Protein is { } protein && day.ProteinGrams >= protein * 0.9m - hair) yield return "protein";
        if (t.MaxCarbs is { } carbs && day.CarbsGrams <= carbs + hair) yield return "carbs";
    }

    private static EntryNutrition Times(EntryNutrition n, decimal by) =>
        new(n.Calories * by, n.ProteinGrams * by, n.CarbsGrams * by, n.FatGrams * by, n.FiberGrams * by);
}
