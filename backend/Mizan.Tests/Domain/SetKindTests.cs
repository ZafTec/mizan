using FluentAssertions;
using Mizan.Domain;
using Xunit;

namespace Mizan.Tests.WorkoutRules;

public sealed class SetKindTests
{
    [Theory]
    [InlineData(SetKind.Working, true, true)]
    [InlineData(SetKind.Drop, true, false)]
    [InlineData(SetKind.Failure, true, true)]
    [InlineData(SetKind.WarmUp, false, false)]
    public void AWarmUpNeverCounts_AndADropIsNotPartOfThePlan(string kind, bool counts, bool planned)
    {
        SetKind.Counts(true, kind).Should().Be(counts);
        SetKind.Counts(false, kind).Should().BeFalse();
        SetKind.IsPlanned(kind).Should().Be(planned);
    }

    [Theory]
    [InlineData(0.5, false)]
    [InlineData(1, true)]
    [InlineData(7.5, true)]
    [InlineData(8.2, false)]
    [InlineData(10, true)]
    [InlineData(10.5, false)]
    public void EffortIsOneToTenInHalfSteps(double rpe, bool valid) => Effort.IsValid((decimal)rpe).Should().Be(valid);
}
