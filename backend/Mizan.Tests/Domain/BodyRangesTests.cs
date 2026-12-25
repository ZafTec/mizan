using FluentAssertions;
using Mizan.Domain.Body;
using Xunit;

namespace Mizan.Tests.BodyRules;

public class BodyRangesTests
{
    public static TheoryData<BodyRange, decimal, decimal> Ranges => new()
    {
        { BodyRanges.Weight, 20, 400 },
        { BodyRanges.BodyFat, 2, 75 },
        { BodyRanges.MuscleMass, 10, 150 },
        { BodyRanges.Waist, 30, 300 },
        { BodyRanges.Hips, 30, 300 },
        { BodyRanges.Chest, 30, 300 },
        { BodyRanges.LeftArm, 10, 100 },
        { BodyRanges.RightArm, 10, 100 },
        { BodyRanges.LeftThigh, 20, 150 },
        { BodyRanges.RightThigh, 20, 150 },
    };

    [Theory]
    [MemberData(nameof(Ranges))]
    public void A_measurement_is_taken_from_its_least_to_its_most(BodyRange range, decimal least, decimal most)
    {
        range.Contains(least).Should().BeTrue();
        range.Contains(most).Should().BeTrue();
        range.Contains((least + most) / 2).Should().BeTrue();
        range.Contains(least - 0.1m).Should().BeFalse();
        range.Contains(most + 0.1m).Should().BeFalse();
    }

    [Fact]
    public void The_message_names_the_value_and_the_range() =>
        BodyRanges.Waist.Problem(1).Should().Be("Waist 1 cm is not possible. Enter 30 to 300 cm.");
}
