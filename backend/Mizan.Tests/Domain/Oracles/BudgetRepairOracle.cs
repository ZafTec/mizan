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
        from fat in Gen.Int[0, 12]
        from percent in Gen.Int[20, 120]
        let lines = picks.Select((p, i) =>
        {
            var (option, grams) = (options[p.Item1], p.Item2 * 5m);
            return new Line(i, p.Item3, ItemKind.Food, option.ItemId, option.Name, grams, Times(option.PerUnit, grams), option.CostPerUnit * grams);
        }).ToArray()
        select (options, lines,
            new Targets(kcal == 0 ? null : kcal * 100m, protein == 0 ? null : protein * 10m, carbs == 0 ? null : carbs * 10m, fat == 0 ? null : fat * 10m),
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
    /// A day at its fat target exactly keeps it, a tenth either way (#342). Each day is repaired alone, with the fat it
    /// has as its target, so every day has a target that a careless swap would break.
    /// </summary>
    [Fact]
    public void ARepair_KeepsTheFatTargetTheDayMet()
    {
        Draft.Sample(d =>
        {
            foreach (var day in d.Lines.GroupBy(l => l.DayIndex))
            {
                var lines = day.ToArray();
                var before = Days(lines);
                var fat = before[day.Key].FatGrams;
                if (fat <= 0) continue;
                var after = lines.ToDictionary(l => l.Index);
                foreach (var change in Repair(lines, before, d.Options, d.Targets with { Fat = fat }, lines.Sum(l => l.Cost), 0m))
                    after[change.Index] = after[change.Index] with { Nutrition = Times(d.Options.First(o => o.ItemId == change.ItemId).PerUnit, change.Amount) };
                Days(after.Values)[day.Key].FatGrams.Should().BeInRange(fat * 0.9m - 0.000001m, fat * 1.1m + 0.000001m);
            }
        }, iter: 10_000);
    }

    /// <summary>
    /// The least a day costs is the true least. With two foods every corner of what may be eaten can be tried, so the
    /// answer is checked against the cheapest corner, and against there being none.
    /// </summary>
    [Fact]
    public void TheLeastCost_IsTheCheapestDayThatMeetsTheTargets()
    {
        Gen.Select(Food, Food, Gen.Int[4, 30], Gen.Int[0, 20], Gen.Int[0, 30]).Sample((a, b, kcal, protein, carbs) =>
        {
            if (a.PerUnit.Calories <= 0 || b.PerUnit.Calories <= 0) return;
            var targets = new Targets(kcal * 100m, protein == 0 ? null : protein * 10m, carbs == 0 ? null : carbs * 10m);

            var corner = CheapestCorner(a, b, targets);
            var least = LeastCost.PerDay([a, b], targets);

            if (corner is not { } expected) least.Should().BeNull();
            else ((double)least!.Value).Should().BeApproximately(expected, expected * 0.002 + 0.01);
        }, iter: 5_000);
    }

    /// <summary>Every crossing of two limits, kept when it breaks none of the others; the cheapest one is the answer.</summary>
    private static double? CheapestCorner(Option a, Option b, Targets t)
    {
        // Each limit is x*A + y*B <= C, in grams of the two foods.
        var (na, nb) = (a.PerUnit, b.PerUnit);
        var most = (double)LeastCost.MostGrams;
        List<(double A, double B, double C)> limits =
        [
            (-1, 0, 0), (0, -1, 0), (1, 0, most), (0, 1, most),
            ((double)na.Calories, (double)nb.Calories, (double)t.Calories!.Value * 1.1),
            (-(double)na.Calories, -(double)nb.Calories, -(double)t.Calories.Value * 0.9),
        ];
        if (t.Protein is { } p) limits.Add((-(double)na.ProteinGrams, -(double)nb.ProteinGrams, -(double)p * 0.9));
        if (t.MaxCarbs is { } c) limits.Add(((double)na.CarbsGrams, (double)nb.CarbsGrams, (double)c));

        double? best = null;
        for (var i = 0; i < limits.Count; i++)
            for (var j = i + 1; j < limits.Count; j++)
            {
                var (l, m) = (limits[i], limits[j]);
                var det = l.A * m.B - m.A * l.B;
                if (Math.Abs(det) < 1e-12) continue;
                var (x, y) = ((l.C * m.B - m.C * l.B) / det, (l.A * m.C - m.A * l.C) / det);
                if (limits.Any(k => k.A * x + k.B * y > k.C + 1e-6)) continue;
                var cost = x * (double)a.CostPerUnit + y * (double)b.CostPerUnit;
                if (best is null || cost < best) best = cost;
            }
        return best;
    }

    private static Dictionary<int, EntryNutrition> Days(IEnumerable<Line> lines) =>
        lines.GroupBy(l => l.DayIndex).ToDictionary(g => g.Key, g => g.Aggregate(EntryNutrition.Zero, (sum, l) => sum.Add(l.Nutrition)));

    /// <summary>The targets a day meets, as docs/PLANNING.md words them: a tenth either way for calories and fat, a tenth under for protein, a hard ceiling for carbs.</summary>
    private static IEnumerable<string> Met(EntryNutrition day, Targets t)
    {
        const decimal hair = 0.000001m;
        if (t.Calories is { } kcal && day.Calories >= kcal * 0.9m - hair) yield return "calories floor";
        if (t.Calories is { } top && day.Calories <= top * 1.1m + hair) yield return "calories ceiling";
        if (t.Protein is { } protein && day.ProteinGrams >= protein * 0.9m - hair) yield return "protein";
        if (t.MaxCarbs is { } carbs && day.CarbsGrams <= carbs + hair) yield return "carbs";
        if (t.Fat is { } lean && day.FatGrams >= lean * 0.9m - hair) yield return "fat floor";
        if (t.Fat is { } rich && day.FatGrams <= rich * 1.1m + hair) yield return "fat ceiling";
    }

    private static EntryNutrition Times(EntryNutrition n, decimal by) =>
        new(n.Calories * by, n.ProteinGrams * by, n.CarbsGrams * by, n.FatGrams * by, n.FiberGrams * by);
}
