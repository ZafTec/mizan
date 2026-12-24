using FluentAssertions;
using Mizan.Domain.Recipes;
using Xunit;

namespace Mizan.Tests.PlanningRules;

/// <summary>#356: which addresses may be a recipe's source, and which site each is on.</summary>
public class RecipeSourceRulesTests
{
    [Theory]
    [InlineData("https://youtube.com/shorts/d-RPec0cA2g", "https://youtube.com/shorts/d-RPec0cA2g")]
    [InlineData("  youtu.be/abc?si=who-shared-it ", "https://youtu.be/abc")]
    [InlineData("https://www.youtube.com/watch?v=qKy&utm_source=x&t=30", "https://www.youtube.com/watch?v=qKy&t=30")]
    [InlineData("https://www.instagram.com/reel/DhFy/?igsh=abc", "https://www.instagram.com/reel/DhFy/")]
    [InlineData("http://example.com/a#step-2", "http://example.com/a#step-2")]
    [InlineData("javascript:alert(1)", null)]
    [InlineData("data:text/html,hi", null)]
    [InlineData("ftp://example.com/x", null)]
    [InlineData("https://user:secret@example.com", null)]
    [InlineData("https://localhost/x", null)]
    [InlineData("https://127.0.0.1/x", null)]
    [InlineData("my grandmother", null)]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void AnAddressIsCleanedOrRefused(string? written, string? stored) => RecipeSourceRules.Clean(written).Should().Be(stored);

    [Theory]
    [InlineData("https://youtu.be/abc", "youtube", "YouTube")]
    [InlineData("https://m.youtube.com/watch?v=1", "youtube", "YouTube")]
    [InlineData("https://www.instagram.com/reel/1/", "instagram", "Instagram")]
    [InlineData("https://vm.tiktok.com/1", "tiktok", "TikTok")]
    [InlineData("https://docs.google.com/document/d/1", "google-docs", "Google Docs")]
    [InlineData("https://www.onceuponachef.com/recipes/jerky.html", "web", "onceuponachef.com")]
    [InlineData("https://notyoutube.com/x", "web", "notyoutube.com")]
    [InlineData("https://netflix.com/x", "web", "netflix.com")]
    public void TheSiteIsNamed(string url, string key, string name) => RecipeSourceRules.SiteOf(url).Should().Be((key, name));
}
