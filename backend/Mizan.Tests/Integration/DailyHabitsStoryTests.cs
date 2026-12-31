using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Mizan.Application.Ai.Tools;
using Mizan.Application.Interfaces;
using Mizan.Contracts.Nutrition;
using Mizan.Domain.Entities;
using Mizan.Infrastructure.Data;
using Xunit;

namespace Mizan.Tests.Integration;

[Collection("ApiIntegration")]
public sealed class DailyHabitsStoryTests
{
    private static readonly DateOnly Today = DateOnly.FromDateTime(DateTime.UtcNow);
    private readonly ApiTestFixture _fixture;
    public DailyHabitsStoryTests(ApiTestFixture fixture) => _fixture = fixture;

    /// <summary>
    /// A person's check-in fills up as they log, and a goal adds its targets to it. Another day has its own, nobody
    /// else's food counts, and the assistant reads the same answer.
    /// </summary>
    [Fact]
    public async Task ACheckInFollowsTheDiaryAndTheGoal()
    {
        await _fixture.ResetDatabaseAsync();
        var (user, other, oats) = (Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        await _fixture.SeedUserAsync(user, "habits@example.com");
        await _fixture.SeedUserAsync(other, "habits-other@example.com");
        using var scope = _fixture.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<MizanDbContext>();
        db.Foods.Add(new Food { Id = oats, Name = "Oats", CaloriesPer100g = 400, ProteinPer100g = 20, CarbsPer100g = 60, FatPer100g = 7, ServingSize = 100, IsVerified = true });
        db.UserAiConsents.Add(new UserAiConsent { UserId = user, Enabled = true, ShareNutrition = true, UpdatedAt = DateTime.UtcNow });
        await db.SaveChangesAsync();
        using var client = _fixture.CreateAuthenticatedClient(user, "habits@example.com");
        using var stranger = _fixture.CreateAuthenticatedClient(other, "habits-other@example.com");

        await LogAsync(client, oats, "BREAKFAST", 200);
        await LogAsync(stranger, oats, "DINNER", 500);
        var morning = await HabitsAsync(client);
        morning.Date.Should().Be(Today);
        morning.Done.Should().Be(1);
        morning.Habits.Should().Equal(
            new DailyHabitDto("breakfast", true, null, null),
            new DailyHabitDto("lunch", false, null, null),
            new DailyHabitDto("dinner", false, null, null));

        (await client.PostAsJsonAsync("/api/Goals", new { targetCalories = 2000, targetProteinGrams = 100, goalType = "maintenance" }))
            .IsSuccessStatusCode.Should().BeTrue();
        await LogAsync(client, oats, "LUNCH", 220);
        var noon = await HabitsAsync(client);
        noon.Done.Should().Be(4);
        noon.Habits[3].Should().Be(new DailyHabitDto("calories", true, 1680, 2000));
        noon.Habits[4].Should().Be(new DailyHabitDto("protein", true, 84, 100));

        (await HabitsAsync(client, $"?date={Today.AddDays(-1):yyyy-MM-dd}")).Done.Should().Be(0);

        scope.ServiceProvider.GetRequiredService<IHttpContextAccessor>().HttpContext = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, user.ToString())], "test")),
        };
        var run = await scope.ServiceProvider.GetRequiredService<IAiToolRunner>()
            .RunAssistantAsync(new AiToolCall("1", "get_nutrition", """{"view":"habits"}"""), new AiToolContext(user));
        run.Invocation.Succeeded.Should().BeTrue(run.Invocation.Error);
        run.ModelText.Should().Contain("dinner").And.Contain("\"done\":4");
    }

    private static async Task<DailyHabitsDto> HabitsAsync(HttpClient client, string query = "") =>
        (await client.GetFromJsonAsync<DailyHabitsDto>("/api/Nutrition/habits" + query))!;

    private static async Task LogAsync(HttpClient client, Guid food, string meal, int grams) =>
        (await client.PostAsJsonAsync("/api/Nutrition/log", new { foodId = food, mealType = meal, amountGrams = grams }))
            .StatusCode.Should().Be(HttpStatusCode.OK);
}
