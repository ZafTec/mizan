using FluentAssertions;
using Mizan.Domain;
using Xunit;

namespace Mizan.Tests.SlugRules;

/// <summary>#279: how a name becomes the slug a page address carries.</summary>
public class SlugsTests
{
    [Theory]
    [InlineData("Chipotle Steak Alfredo", "chipotle-steak-alfredo")]
    [InlineData("  Crème brûlée, à la maison!  ", "creme-brulee-a-la-maison")]
    [InlineData("Chef's Shelf", "chef-s-shelf")]
    [InlineData("10-min oats (v2)", "10-min-oats-v2")]
    [InlineData("---", "")]
    [InlineData("ሽሮ ወጥ", "")]
    [InlineData("", "")]
    [InlineData(null, "")]
    public void ANameBecomesLowerCaseWordsJoinedByDashes(string? name, string expected) =>
        Slugs.Base(name).Should().Be(expected);

    [Fact]
    public void ALongNameIsCutWithoutATrailingDash()
    {
        var slug = Slugs.Base(new string('a', 59) + " bbbb");
        slug.Should().Be(new string('a', 59));
        slug.Length.Should().BeLessThanOrEqualTo(Slugs.MaxLength);
    }

    [Theory]
    [InlineData("weekly-shop", true)]
    [InlineData("", false)]
    [InlineData("new", false)]
    [InlineData("shopping-list", false)]
    [InlineData("5d1f6a2e-0c4b-4f7e-9a51-2b8c3d4e5f60", false)]
    public void ASlugStandsAloneUnlessItIsEmptyARouteWordOrShapedLikeAnId(string slug, bool expected) =>
        Slugs.CanStandAlone(slug).Should().Be(expected);

    [Fact]
    public void ASuffixedSlugStaysWithinTheLimit()
    {
        var slug = Slugs.WithSuffix(new string('a', Slugs.MaxLength), "xyz234");
        slug.Should().EndWith("-xyz234");
        slug.Length.Should().BeLessThanOrEqualTo(Slugs.MaxLength);
        Slugs.WithSuffix(string.Empty, "xyz234").Should().Be("xyz234");
    }

    [Fact]
    public async Task ATakenNameARouteWordOrANameWithNothingToKeepGetsASuffix()
    {
        var taken = new HashSet<string> { "oats" };
        Task<bool> IsTaken(string candidate) => Task.FromResult(taken.Contains(candidate));

        (await Slugs.PickAsync("Oats", "recipe", IsTaken)).Should().MatchRegex("^oats-[a-z0-9]{6}$");
        (await Slugs.PickAsync("Overnight oats", "recipe", IsTaken)).Should().Be("overnight-oats");
        (await Slugs.PickAsync("New", "recipe", IsTaken)).Should().MatchRegex("^new-[a-z0-9]{6}$");
        (await Slugs.PickAsync("ሽሮ ወጥ", "recipe", IsTaken)).Should().Be("recipe");
        (await Slugs.PickAsync(null, "meal plan", IsTaken)).Should().Be("meal-plan");
    }
}
