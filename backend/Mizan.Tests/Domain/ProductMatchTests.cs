using FluentAssertions;
using Mizan.Domain.Pricing;
using Xunit;

namespace Mizan.Tests.PlanningRules;

/// <summary>When a shop's product is plainly one catalogue food (#329).</summary>
public class ProductMatchTests
{
    private static readonly string[] Catalogue =
        ["Teff", "Rice", "Eggs", "Whole milk", "Milk", "Chicken breast", "Chicken breast (raw)", "Butter", "Onion", "Beef mince"];

    [Theory]
    [InlineData("Teff 1kg", "Teff")]
    [InlineData("TEFF (500 gm)", "Teff")]
    [InlineData("Egg 12pcs", "Eggs")]
    [InlineData("Rice, white, long grain, uncooked", "Rice")]
    [InlineData("Eggs, grade A, large, dozen", "Eggs")]
    [InlineData("Teff Magna 1kg", null)]                 // another word: which teff is for a person to say
    [InlineData("Whole Milk 1L", null)]                  // Milk is a near twin
    [InlineData("Chicken breast, boneless", null)]       // two chicken breasts
    [InlineData("Butter cookies 200g", null)]
    [InlineData("Lemon", null)]                          // not in the catalogue
    [InlineData("Egg እንቁላል", "Eggs")]                  // the same name twice, in two scripts
    public void Clear_NamesOneFoodOrNone(string product, string? food) =>
        ProductMatch.Clear(product, Catalogue, f => f).Should().Be(food);

    [Theory]
    [InlineData("Alema Farms chicken breast", "Chicken breast")]
    [InlineData("Fortune Basmati rice 5kg", "Rice")]
    [InlineData("Tesfaye peanut butter 500gm", "Peanut butter")]
    [InlineData("Red onion (elfora)", "Onion")]
    [InlineData("Ottima Rice Magna 500gm", "Rice")]
    [InlineData("Ginger 1kg ዝንጅብል", "Ginger")]
    [InlineData("Lemon", "Lemons (raw)")]
    [InlineData("Azzy Caring Hand Wash Orange 5l", null)]
    [InlineData("Sunsilk Conditioner Avocado 350ml", null)]
    [InlineData("Queen Elizabeth Cocoa butter 250ml", null)]
    [InlineData("Yeshareg Rice Spices 50gm", null)]
    [InlineData("Nib Honey Candy 400gm", null)]
    [InlineData("Holland yoghurt Banana 425gm", null)]     // yogurt, which this catalogue lacks
    [InlineData("Guada Kulate with berbere 250g", null)]
    public void Suggest_OffersAFoodOnlyWhenTheProductMayBeIt(string product, string? food) =>
        ProductMatch.Suggest(product, ["Rice", "Chicken breast", "Butter", "Peanut butter", "Onion", "Ginger", "Lemons (raw)",
            "Orange", "Avocado", "Honey", "Banana", "Berbere"], f => f).Should().Be(food);

    [Theory]
    [InlineData(0.10, null, true)]
    [InlineData(0.10, 0.10, true)]
    [InlineData(0.39, 0.10, true)]
    [InlineData(0.41, 0.10, false)]
    [InlineData(0.02, 0.10, false)]
    [InlineData(0, null, false)]
    public void PlausiblePrice_StaysWithinFourTimesThePriceInForce(double price, double? current, bool plausible) =>
        ProductMatch.PlausiblePrice((decimal)price, (decimal?)current).Should().Be(plausible);

    [Fact]
    public void Size_PrefersWhatAPersonWrote_ThenTheListing_ThenTheName()
    {
        ProductMatch.Size("Teff 1kg", 2, "kg", 500, "g", true).Should().Be(new ListingSize(2, "kg", true));
        ProductMatch.Size("Teff 1kg", null, null, 500, "g", true).Should().Be(new ListingSize(500, "g", true));
        ProductMatch.Size("Teff 1kg", null, null, null, null, false).Should().Be(new ListingSize(1, "kg", false));
        ProductMatch.Size("Butter, stick", null, null, null, null, false).Should().Be(new ListingSize(1, "lb", true));
        ProductMatch.Size("House blend", null, null, null, null, false).Should().BeNull();
    }
}
