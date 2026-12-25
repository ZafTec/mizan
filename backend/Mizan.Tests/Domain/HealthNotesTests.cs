using FluentAssertions;
using Mizan.Domain.Guidance;
using Xunit;

namespace Mizan.Tests.Guidance;

public class HealthNotesTests
{
    /// <summary>A claim without its people, its limits or a source that opens is not a note.</summary>
    [Fact]
    public void EveryNoteIsWhole_AndEveryTopicHasOne()
    {
        HealthNotes.All.Select(note => note.Slug).Should().OnlyHaveUniqueItems();
        HealthNotes.All.Select(note => note.Topic).Distinct().Should().BeEquivalentTo(HealthNotes.Topics);
        foreach (var note in HealthNotes.All)
        {
            new[] { note.Claim, note.AppliesTo, note.InPractice, note.Limits, note.Source.Title, note.Source.Publisher }
                .Should().NotContain(text => string.IsNullOrWhiteSpace(text), note.Slug);
            note.Evidence.Should().BeOneOf(EvidenceKinds.Guideline, EvidenceKinds.Trials, EvidenceKinds.Observed);
            Uri.TryCreate(note.Source.Url, UriKind.Absolute, out var url).Should().BeTrue(note.Slug);
            url!.Scheme.Should().Be(Uri.UriSchemeHttps);
            note.Source.Year.Should().BeInRange(2010, note.LastReviewed.Year);
        }
    }
}
