using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Mizan.Domain.Entities;
using Mizan.Infrastructure.Data;
using Xunit;

namespace Mizan.Tests.Integration;

[Collection("ApiIntegration")]
public sealed class RewardsAtOnceStoryTests
{
    private readonly ApiTestFixture _fixture;
    public RewardsAtOnceStoryTests(ApiTestFixture fixture) => _fixture = fixture;

    /// <summary>
    /// The first meals of a person arrive together, from two devices or a phone that comes back online. Each one is
    /// logged and answered as logged, and the badge and the streak they all earn are given once.
    /// </summary>
    [Fact]
    public async Task MealsLoggedAtTheSameMoment_AllSucceed_AndEarnTheirBadgeOnce()
    {
        await _fixture.ResetDatabaseAsync();
        var user = Guid.NewGuid();
        await _fixture.SeedUserAsync(user, "at-once@example.com");
        var (food, badge) = (Guid.NewGuid(), Guid.NewGuid());
        using (var scope = _fixture.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<MizanDbContext>();
            db.Foods.Add(new Food { Id = food, Name = "Oats", CaloriesPer100g = 370, ProteinPer100g = 13, CarbsPer100g = 60, FatPer100g = 7, ServingSize = 100, IsVerified = true });
            db.Achievements.Add(new Achievement { Id = badge, Name = "First meal", Points = 10, Category = "nutrition", CriteriaType = "meals_logged", Threshold = 1 });
            await db.SaveChangesAsync();
        }
        using var client = _fixture.CreateAuthenticatedClient(user, "at-once@example.com");

        var answers = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ =>
            client.PostAsJsonAsync("/api/Nutrition/log", new { foodId = food, mealType = "LUNCH", amountGrams = 50 })));

        answers.Should().OnlyContain(answer => answer.StatusCode == HttpStatusCode.OK);
        using var after = _fixture.Services.CreateScope();
        var saved = after.ServiceProvider.GetRequiredService<MizanDbContext>();
        (await saved.FoodDiaryEntries.CountAsync(entry => entry.UserId == user)).Should().Be(8);
        (await saved.UserAchievements.CountAsync(earned => earned.UserId == user && earned.AchievementId == badge)).Should().Be(1);
        (await saved.Streaks.SingleAsync(streak => streak.UserId == user)).CurrentCount.Should().Be(1);
        (await saved.Notifications.CountAsync(notification => notification.UserId == user && notification.Type == "achievement_unlocked")).Should().Be(1);
    }
}
