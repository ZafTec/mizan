using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Mizan.Application.Queries;
using Mizan.Contracts.Achievements;
using Mizan.Domain.Entities;
using Mizan.Infrastructure.Data;
using Xunit;

namespace Mizan.Tests.Integration;

[Collection("ApiIntegration")]
public sealed class FoldGuideStoryTests
{
    private readonly ApiTestFixture _fixture;
    public FoldGuideStoryTests(ApiTestFixture fixture) => _fixture = fixture;

    /// <summary>
    /// A badge's guide stays on the server until the badge is earned, words and video alike, also for an administrator.
    /// A person who earned it before guides existed has it at once.
    /// </summary>
    [Fact]
    public async Task EarningABadgeUnlocksHowToFoldIt()
    {
        var (client, user, crane, _) = await PersonAsync();

        (await client.GetAsync("/api/Achievements/quarter-year-habit/fold-guide")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        var locked = await client.GetAsync("/api/Achievements/quarter-year-habit/fold-guide/video");
        locked.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        locked.Content.Headers.ContentType!.MediaType.Should().NotBe("video/mp4");
        using var admin = _fixture.CreateAuthenticatedClient(user, "fold@example.com", role: "admin");
        (await admin.GetAsync($"/api/Achievements/{crane}/fold-guide/video")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        using var nobody = _fixture.CreateClient();
        (await nobody.GetAsync("/api/Achievements/quarter-year-habit/fold-guide/video")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        await EarnAsync(user, crane, DateTime.UtcNow.AddMonths(-3));

        var guide = (await client.GetFromJsonAsync<FoldGuideDto>("/api/Achievements/quarter-year-habit/fold-guide"))!;
        guide.Should().BeEquivalentTo(new { Achievement = "Quarter-Year Habit", Slug = "quarter-year-habit", Model = "Crane", Traditional = true }, options => options.ExcludingMissingMembers());
        guide.Steps.Should().HaveCountGreaterThan(5).And.OnlyContain(step => step.StartsAt < guide.Seconds);

        using var jump = new HttpRequestMessage(HttpMethod.Get, "/api/Achievements/quarter-year-habit/fold-guide/video");
        jump.Headers.Range = new RangeHeaderValue(4, 7);
        var piece = await client.SendAsync(jump);
        piece.StatusCode.Should().Be(HttpStatusCode.PartialContent, "a player jumps to a step");
        piece.Content.Headers.ContentType!.MediaType.Should().Be("video/mp4");
        piece.Headers.CacheControl!.Private.Should().BeTrue("a shared cache would hand it to somebody who has not earned it");
        (await piece.Content.ReadAsByteArrayAsync()).Should().Equal("ftyp"u8.ToArray());
    }

    /// <summary>A badge that an administrator uploaded keeps working as it did: it has no guide, and says so.</summary>
    [Fact]
    public async Task AnUploadedBadgeHasNoGuide()
    {
        var (client, user, _, uploaded) = await PersonAsync();
        await EarnAsync(user, uploaded, DateTime.UtcNow);

        var list = (await client.GetFromJsonAsync<GetAchievementsResult>("/api/Achievements"))!;
        list.Items.Single(item => item.Id == uploaded).Should().Match<AchievementDto>(item => item.IsEarned && !item.HasFoldGuide);
        list.Items.Single(item => item.Slug == "quarter-year-habit").Should().Match<AchievementDto>(item => !item.IsEarned && item.HasFoldGuide);

        (await client.GetAsync($"/api/Achievements/{uploaded}/fold-guide")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await client.GetAsync("/api/Achievements/no-such-badge/fold-guide")).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    private async Task<(HttpClient Client, Guid User, Guid Crane, Guid Uploaded)> PersonAsync()
    {
        await _fixture.ResetDatabaseAsync();
        var user = Guid.NewGuid();
        await _fixture.SeedUserAsync(user, "fold@example.com");
        var (crane, uploaded) = (Guid.NewGuid(), Guid.NewGuid());
        using var scope = _fixture.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<MizanDbContext>();
        await db.UserAchievements.ExecuteDeleteAsync();
        await db.Achievements.ExecuteDeleteAsync();
        db.Achievements.AddRange(
            new Achievement { Id = crane, Name = "Quarter-Year Habit", CriteriaType = "streak_nutrition", Threshold = 90, Points = 500, IconUrl = "/badges/128/achievement-quarter-year-habit.png" },
            new Achievement { Id = uploaded, Name = "Our Gym", CriteriaType = "workouts_logged", Threshold = 1, Points = 5, IconUrl = "https://media.example.com/achievements/gym.png" });
        await db.SaveChangesAsync();
        return (_fixture.CreateAuthenticatedClient(user, "fold@example.com"), user, crane, uploaded);
    }

    private async Task EarnAsync(Guid user, Guid achievement, DateTime at)
    {
        using var scope = _fixture.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<MizanDbContext>();
        db.UserAchievements.Add(new UserAchievement { UserId = user, AchievementId = achievement, EarnedAt = at });
        await db.SaveChangesAsync();
    }
}
