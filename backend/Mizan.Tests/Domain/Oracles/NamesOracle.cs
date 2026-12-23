using System.Text.RegularExpressions;
using CsCheck;
using FluentAssertions;
using Mizan.Domain;
using Mizan.Domain.Nutrition;
using Mizan.Domain.Planning;
using Xunit;

namespace Mizan.Tests.Oracles;

/// <summary>Laws of names, links and shares, checked over generated text and amounts (README, "Laws").</summary>
public partial class NamesOracle
{
    /// <summary>Foods people log, each with the plural a person would write.</summary>
    private static readonly (string One, string Many)[] Nouns =
    [
        ("egg", "eggs"), ("apple", "apples"), ("berry", "berries"), ("cherry", "cherries"), ("tomato", "tomatoes"), ("potato", "potatoes"),
        ("peach", "peaches"), ("radish", "radishes"), ("sandwich", "sandwiches"), ("olive", "olives"), ("date", "dates"), ("lentil", "lentils"),
        ("cookie", "cookies"), ("brownie", "brownies"), ("smoothie", "smoothies"), ("pie", "pies"), ("fry", "fries"), ("patty", "patties"),
        ("quiche", "quiches"), ("brioche", "brioches"), ("cheese", "cheeses"), ("sausage", "sausages"), ("bagel", "bagels"), ("avocado", "avocados"),
    ];

    /// <summary>Case, spacing, punctuation and a plural never make a different food, in either direction.</summary>
    [Fact]
    public void APlural_InAnyCaseOrSpacing_NamesTheSameFood()
    {
        var noun = Gen.OneOf(Nouns);
        Gen.Select(Gen.OneOf("", "baked ", "red ", "chocolate "), noun, Gen.OneOf(" ", "  ", ", ", "-"), Gen.Bool).Sample((first, n, gap, upper) =>
        {
            var one = first + n.One;
            var many = (first.Replace(" ", gap) + n.Many) is var m && upper ? m.ToUpperInvariant() : m;

            FoodNameMatch.SameName(one, many).Should().BeTrue();
            FoodNameMatch.SameName(many, one).Should().BeTrue();
            FoodNameMatch.SearchKeys(many).Should().Contain(key => one.Contains(key), "the database is searched by these before the names are compared");
        }, iter: 5_000);
    }

    /// <summary>A slug always fits the link: lower-case words with single dashes, at most 60 characters, and stable.</summary>
    [Fact]
    public async Task ASlug_IsAlwaysASafeLink()
    {
        var text = Gen.Frequency(
            (3, Gen.OneOf(Gen.Char['a', 'z'], Gen.Char['A', 'Z'], Gen.Char['0', '9'])),
            (1, Gen.OneOf(' ', '-', '/', '\'', 'é', 'ñ', 'İ', 'ሽ', 'ሮ', '\u0301'))).Array[0, 120].Select(c => new string(c));
        await Gen.Select(text, Gen.Int[0, 40]).SampleAsync(async (name, clash) =>
        {
            var slug = Slugs.Base(name);
            if (slug.Length > 0) Link().IsMatch(slug).Should().BeTrue(slug);
            slug.Length.Should().BeLessThanOrEqualTo(Slugs.MaxLength);
            Slugs.Base(slug).Should().Be(slug);

            var asked = 0;
            var picked = await Slugs.PickAsync(name, "recipe", _ => Task.FromResult(asked++ < clash));
            Link().IsMatch(picked).Should().BeTrue(picked);
            picked.Length.Should().BeLessThanOrEqualTo(Slugs.MaxLength);
            Slugs.CanStandAlone(picked).Should().BeTrue();
        }, iter: 5_000);
    }

    /// <summary>The balance bar is always full: whole shares that add up to 100, each within one of the exact share.</summary>
    [Fact]
    public void EnergyShares_AddUpTo100()
    {
        var grams = Gen.Int[0, 50_000].Select(i => i / 100m);
        Gen.Select(grams, grams, grams).Sample((protein, carbs, fat) =>
        {
            var energy = protein * 4 + carbs * 4 + fat * 9;
            var shares = MacroBalance.Of(protein, carbs, fat);
            if (energy == 0) { shares.Should().BeNull(); return; }

            (shares!.Value.Protein + shares.Value.Carbs + shares.Value.Fat).Should().Be(100);
            ((decimal)shares.Value.Protein).Should().BeApproximately(protein * 400 / energy, 1m);
            ((decimal)shares.Value.Carbs).Should().BeApproximately(carbs * 400 / energy, 1m);
            ((decimal)shares.Value.Fat).Should().BeApproximately(fat * 900 / energy, 1m);
        }, iter: 20_000);
    }

    [GeneratedRegex("^[a-z0-9]+(-[a-z0-9]+)*$")]
    private static partial Regex Link();
}
