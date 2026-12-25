using FluentAssertions;
using Mizan.Domain.Planning;
using Mizan.Domain.Pricing;
using Xunit;
using static Mizan.Tests.PlanningRules.PlanFixtures;

namespace Mizan.Tests.PlanningRules;

/// <summary>A note in a plan is not food (#186), and the cost of a short plan says what is real and what is projected (#193).</summary>
public class PlanNoteTests
{
    [Theory]
    [InlineData(PlanEntryKind.Note, 0, 0)]
    [InlineData(PlanEntryKind.Text, 1, 1)]
    public void Only_a_meal_in_words_is_unresolved_and_bought(PlanEntryKind kind, int unresolved, int lines)
    {
        var entry = TextEntry("Drink 3 L of water");
        entry.Kind = kind;

        PlanNutrition.ByDay([entry], 1, new Dictionary<Guid, Mizan.Domain.Recipes.RecipeNutritionTotals>(), Foods()).Single()
            .UnresolvedEntryIds.Should().HaveCount(unresolved);
        ShoppingAggregator.Aggregate([entry], Recipes(), Foods()).Should().HaveCount(lines);
    }

    [Theory]
    [InlineData(1, 432, "ETB 432.00 for 1 day (about ETB 3,024.00 a week)")]
    [InlineData(3, 900, "ETB 900.00 for 3 days (about ETB 2,100.00 a week)")]
    [InlineData(7, 700, "ETB 700.00 a week")]
    [InlineData(14, 1400, "ETB 700.00 a week")]
    public void A_cost_says_what_was_planned_and_what_is_projected(int days, int total, string expected) =>
        PlanCostWords.Say(1, total, PlanCostCalculator.PerWeek(total, days), days, "ETB").Should().Be(expected);

    [Fact]
    public void A_plan_with_no_price_has_no_cost_to_say() => PlanCostWords.Say(0, 0, 0, 7, "ETB").Should().BeNull();

    [Fact]
    public void A_draft_says_what_it_still_repeats_and_that_its_week_is_projected()
    {
        var repeats = DraftVariety.Repeats(Enumerable.Range(0, 4).Select(day => new DraftVariety.Item(day, "DINNER", Guid.Empty, "Tilapia")), 5, batch: false);

        var note = DraftSummary.Describe([], 700, null, "ETB", 0, [], repeats: repeats, durationDays: 5, totalCost: 500).Note;

        note.Should().Be("Meets every rule of the plan. Some meals repeat: Tilapia is at dinner on 4 of 5 days. "
            + "More foods or recipes that fit the rules would give more variety. It costs ETB 500.00 for 5 days (about ETB 700.00 a week).");
    }
}
