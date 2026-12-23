using FluentAssertions;
using Mizan.Domain.Entities;
using Mizan.Domain.Planning;
using Mizan.Domain.Pricing;
using Xunit;
using static Mizan.Tests.PlanningRules.PlanFixtures;

namespace Mizan.Tests.PlanningRules;

/// <summary>#231: a food sold in packs is bought in whole packs; without a pack size the exact grams are costed and flagged.</summary>
public class PackCostTests
{
    public static TheoryData<string, decimal, decimal, decimal?, decimal?, decimal, decimal, int?, string> Lines => new()
    {
        // because, grams, price per gram, pack grams, pack price, used, to buy, packs, basis
        { "no pack size: the exact grams", 750m, 0.12m, null, null, 90m, 90m, null, CostBasis.Amount },
        { "a part pack rounds up to one", 750m, 0.12m, 1000m, 120m, 90m, 120m, 1, CostBasis.Pack },
        { "exactly one pack", 1000m, 0.12m, 1000m, 120m, 120m, 120m, 1, CostBasis.Pack },
        { "just over one pack buys two", 1001m, 0.12m, 1000m, 120m, 120.12m, 240m, 2, CostBasis.Pack },
        { "a sum a hair over whole packs stays whole", 1000.0004m, 0.12m, 500m, 60m, 120m, 120m, 2, CostBasis.Pack },
        { "a pack without its own price costs its grams", 300m, 0.01m, 454m, null, 3m, 4.54m, 1, CostBasis.Pack },
        { "a pack size of zero is no pack size", 300m, 0.01m, 0m, 5m, 3m, 3m, null, CostBasis.Amount },
    };

    [Theory]
    [MemberData(nameof(Lines))]
    public void ALineBuysWholePacks_OrTheExactAmountWithoutAPackSize(
        string because, decimal grams, decimal perGram, decimal? packGrams, decimal? packPrice,
        decimal used, decimal toBuy, int? packs, string basis)
    {
        PackCost.For(grams, perGram, packGrams, packPrice).Should().Be(new LineCost(used, toBuy, packs, basis), because);
    }

    [Fact]
    public void APriceForAPack_GivesTheQuoteItsSize_AndTheListBothTotals()
    {
        var rice = Food("Rice");
        var lentils = Food("Lentils");
        var bag = new FoodPrice
        {
            Id = Guid.NewGuid(),
            FoodId = rice.Id,
            RegionCode = "US-SGF",
            Price = 4m,
            Quantity = 2,
            Unit = "lb",
            IsPack = true,
            Confidence = PriceConfidence.Observed,
            ObservedAt = DateTime.UtcNow,
        };
        var loose = new FoodPrice
        {
            Id = Guid.NewGuid(),
            FoodId = lentils.Id,
            RegionCode = "US-SGF",
            Price = 2m,
            Quantity = 1,
            Unit = "lb",
            Confidence = PriceConfidence.Estimated,
            ObservedAt = DateTime.UtcNow,
        };
        var quotes = PriceBook.QuoteAll([rice, lentils], "US-SGF", "USD", [bag, loose]);
        quotes[rice.Id].PackGrams.Should().BeApproximately(907.18m, 0.01m);
        quotes[rice.Id].PackPrice.Should().Be(4m);
        quotes[lentils.Id].PackGrams.Should().BeNull("a price per pound is a rate");

        var summary = PlanCostCalculator.Cost(
            [
                new ShoppingDraftItem(rice.Id, "Rice", 1000m, null, null, false, null, 1),
                new ShoppingDraftItem(lentils.Id, "Lentils", 453.59237m, null, null, false, null, 1),
            ],
            quotes,
            "USD");

        summary.Items[0].Packs.Should().Be(2, "1 kg is more than one 2 lb bag");
        summary.Items[0].CostToBuy.Should().Be(8m);
        summary.Items[0].Cost.Should().Be(4.41m, "what the plan uses");
        summary.Items[1].CostBasis.Should().Be(CostBasis.Amount);
        summary.Items[1].CostToBuy.Should().Be(summary.Items[1].Cost);
        summary.Total.Should().Be(6.41m);
        summary.TotalToBuy.Should().Be(10m);
        summary.AmountBasedItems.Should().Be(1);
    }
}
