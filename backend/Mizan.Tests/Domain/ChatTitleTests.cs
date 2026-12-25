using CsCheck;
using FluentAssertions;
using Mizan.Domain.Ai;
using Xunit;

namespace Mizan.Tests.AiRules;

public class ChatTitleTests
{
    [Theory]
    [InlineData("Shiro for lunch", "Shiro for lunch")]
    [InlineData("\"Shiro for lunch\"", "Shiro for lunch")]
    [InlineData("**Title: Shiro for lunch.**", "Shiro for lunch")]
    [InlineData("\n\nName: “Shiro for lunch”\nIt fits the question.", "Shiro for lunch")]
    [InlineData("ሽሮ ለምሳ", "ሽሮ ለምሳ")]
    [InlineData("  ", null)]
    [InlineData("\"\"", null)]
    [InlineData("Title:", null)]
    [InlineData(null, null)]
    public void AModelsAnswerIsReadAsAPlainName(string? answer, string? name) =>
        ChatTitle.FromModel(answer).Should().Be(name);

    [Fact]
    public void ALongNameIsCutAtAWord() =>
        ChatTitle.FromModel("Planning five cheap high protein dinners with lentils, eggs and shiro this week")
            .Should().Be("Planning five cheap high protein dinners with lentils, eggs…");

    [Fact]
    public void AnOpeningPhotoWithNoWordsHasAName() => ChatTitle.FromMessage("  ").Should().Be("Photo");

    [Fact]
    public void AnyNameFitsAListOnOneLine() =>
        Gen.String.Sample(text =>
        {
            var opening = ChatTitle.FromMessage(text);
            var written = ChatTitle.FromModel(text);
            return opening.Length is > 0 and <= ChatTitle.MaxGenerated && !opening.Contains('\n')
                && (written is null || (written.Length is > 0 and <= ChatTitle.MaxGenerated && !written.Contains('\n')
                    && ChatTitle.FromModel(written) is not null));
        });
}
