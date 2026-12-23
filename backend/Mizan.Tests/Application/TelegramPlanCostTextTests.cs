extern alias telegram;

using FluentAssertions;
using Mizan.Contracts.Planning;
using telegram::Mizan.Telegram.Bot;
using Xunit;

namespace Mizan.Tests.Application;

/// <summary>The cost lines the /plan and /shop replies carry: present only when the API sent a cost.</summary>
public class TelegramPlanCostTextTests
{
    [Fact]
    public void ADayWithACost_SaysItInTheRegionsCurrency_AndADayWithoutOneSaysNothing()
    {
        PlanCostText.Day(new PlanDayViewDto { Currency = "ETB", Day = new PlanDayDto { Cost = 1245.5m } }).Should().Be("Cost: ETB 1,245.50");
        PlanCostText.Day(new PlanDayViewDto { Currency = "ETB", Day = new PlanDayDto() }).Should().BeNull();
    }

    [Theory]
    [InlineData(true, "Cost: ETB 245.50, over the ETB 200.00 daily budget")]
    [InlineData(false, "Cost: ETB 245.50")]
    [InlineData(null, "Cost: ETB 245.50")]
    public void ADayTheApiMarkedOverItsDailyBudget_SaysSo(bool? over, string expected) =>
        PlanCostText.Day(new PlanDayViewDto
        {
            Currency = "ETB",
            Rules = new PlanRulesDto { DailyBudget = 200, Currency = "ETB" },
            Day = new PlanDayDto { Cost = 245.5m, OverBudget = over },
        }).Should().Be(expected);

    [Theory]
    [InlineData(340.5, "Observed", 0, "Total: ETB 340.50")]
    [InlineData(340.5, "Estimated", 1, "Total: ETB 340.50 (estimated), 1 item without a price")]
    [InlineData(12d, "Reported", 3, "Total: ETB 12.00, 3 items without a price")]
    [InlineData(null, null, 4, null)]
    public void AListTotal_NamesTheGaps(double? total, string? confidence, int unpriced, string? expected) =>
        PlanCostText.List(new ShoppingListDetailDto
        {
            Currency = "ETB",
            TotalCost = Dec.Of(total),
            TotalCostToBuy = Dec.Of(total),
            CostConfidence = confidence,
            UnpricedCount = unpriced,
        }).Should().Be(expected);

    [Fact]
    public void WholePacks_ShowWhatTheyCost_BesideWhatIsUsed()
    {
        PlanCostText.List(new ShoppingListDetailDto { Currency = "USD", TotalCost = 7.5m, TotalCostToBuy = 12m })
            .Should().Be("Total: USD 12.00 to buy, USD 7.50 used");
        PlanCostText.Item(new ShoppingListItemDto { Cost = 1.5m, CostToBuy = 4m, Packs = 2, CostBasis = "pack" }, "USD")
            .Should().Be(" · 2 packs, USD 4.00");
        PlanCostText.Item(new ShoppingListItemDto { Cost = 1.5m, CostToBuy = 1.5m, CostBasis = "amount" }, "USD")
            .Should().Be(" · USD 1.50");
    }
}
