using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using Xunit;

namespace Mizan.Tests.Integration;

[Collection("ApiIntegration")]
public class NutritionGoalsTests
{
    private readonly ApiTestFixture _fixture;

    public NutritionGoalsTests(ApiTestFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task LogFood_ReturnsDailyTotals_AndGoalTargets()
    {
        await _fixture.ResetDatabaseAsync();

        var userId = Guid.NewGuid();
        var email = $"nutrition-{userId:N}@example.com";
        await _fixture.SeedUserAsync(userId, email);

        var food = await _fixture.SeedFoodAsync("Test Food", 100m, 10m, 20m, 5m);

        using var client = _fixture.CreateAuthenticatedClient(userId, email);

        var goalCommand = new
        {
            GoalType = "general",
            TargetCalories = 2000,
            TargetProteinGrams = 150m,
            TargetCarbsGrams = 250m,
            TargetFatGrams = 60m
        };

        var goalResponse = await client.PostAsJsonAsync("/api/Goals", goalCommand);
        goalResponse.StatusCode.Should().Be(HttpStatusCode.Created);

        var entryDate = DateOnly.FromDateTime(DateTime.UtcNow);
        var logCommand = new
        {
            FoodId = food.Id,
            EntryDate = entryDate,
            MealType = "lunch",
            Servings = 2m
        };

        var logResponse = await client.PostAsJsonAsync("/api/Nutrition/log", logCommand);
        logResponse.StatusCode.Should().Be(HttpStatusCode.OK);

        var dailyResponse = await client.GetAsync($"/api/Nutrition/daily?date={entryDate:yyyy-MM-dd}");
        dailyResponse.StatusCode.Should().Be(HttpStatusCode.OK);

        var daily = await dailyResponse.Content.ReadFromJsonAsync<DailyNutritionResponse>();
        daily.Should().NotBeNull();
        daily!.TotalCalories.Should().Be(200m);
        daily.TotalProtein.Should().Be(20m);
        daily.TotalCarbs.Should().Be(40m);
        daily.TotalFat.Should().Be(10m);
        daily.TargetCalories.Should().Be(2000m);
        daily.TargetProtein.Should().Be(150m);
    }

    [Fact]
    public async Task APersonGetsACalorieEstimate_AndNothingIsSaved()
    {
        await _fixture.ResetDatabaseAsync();
        var userId = Guid.NewGuid();
        var email = $"estimate-{userId:N}@example.com";
        await _fixture.SeedUserAsync(userId, email);
        using var client = _fixture.CreateAuthenticatedClient(userId, email);

        async Task<int?> Estimate(object typed)
        {
            var response = await client.PostAsJsonAsync("/api/Goals/estimate", typed);
            response.StatusCode.Should().Be(HttpStatusCode.OK);
            return (await response.Content.ReadFromJsonAsync<EstimateResponse>())!.CaloriesPerDay;
        }

        (await Estimate(new { Sex = "male", Age = 30, Activity = "moderate" })).Should().BeNull();
        (await Estimate(new { Sex = "male", Age = 30, Weight = 70, WeightUnit = "kg", HeightCm = 175, Activity = "moderate" }))
            .Should().Be(2556);
        (await client.GetAsync("/api/Goals")).StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    private sealed record EstimateResponse(int? CaloriesPerDay);

    [Fact]
    public async Task RecordGoalProgress_ReturnsHistory()
    {
        await _fixture.ResetDatabaseAsync();

        var userId = Guid.NewGuid();
        var email = $"goals-{userId:N}@example.com";
        await _fixture.SeedUserAsync(userId, email);

        using var client = _fixture.CreateAuthenticatedClient(userId, email);

        var goalCommand = new
        {
            GoalType = "general",
            TargetCalories = 1800,
            TargetProteinGrams = 120m,
            TargetCarbsGrams = 200m,
            TargetFatGrams = 50m
        };

        var goalResponse = await client.PostAsJsonAsync("/api/Goals", goalCommand);
        goalResponse.StatusCode.Should().Be(HttpStatusCode.Created);

        var progressDate = DateOnly.FromDateTime(DateTime.UtcNow);
        var progressCommand = new
        {
            ActualCalories = 1750,
            ActualProteinGrams = 110m,
            ActualCarbsGrams = 190m,
            ActualFatGrams = 45m,
            Date = progressDate
        };

        var progressResponse = await client.PostAsJsonAsync("/api/Goals/progress", progressCommand);
        progressResponse.StatusCode.Should().Be(HttpStatusCode.OK);

        var historyResponse = await client.GetAsync("/api/Goals/progress?days=7");
        historyResponse.StatusCode.Should().Be(HttpStatusCode.OK);

        var history = await historyResponse.Content.ReadFromJsonAsync<GoalProgressHistoryResponse>();
        history.Should().NotBeNull();
        history!.ProgressEntries.Should().HaveCount(1);
        history.ProgressEntries[0].ActualCalories.Should().Be(1750m);
    }

    [Fact]
    public async Task A_person_deletes_a_check_in_and_then_the_goal_and_is_left_without_targets()
    {
        await _fixture.ResetDatabaseAsync();
        var userId = Guid.NewGuid();
        var email = $"goal-delete-{userId:N}@example.com";
        await _fixture.SeedUserAsync(userId, email);
        var strangerId = Guid.NewGuid();
        await _fixture.SeedUserAsync(strangerId, "stranger@example.com");
        using var client = _fixture.CreateAuthenticatedClient(userId, email);
        using var stranger = _fixture.CreateAuthenticatedClient(strangerId, "stranger@example.com");

        var created = await client.PostAsJsonAsync("/api/Goals", new { GoalType = "general", TargetCalories = 2100 });
        created.StatusCode.Should().Be(HttpStatusCode.Created);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        (await client.PostAsJsonAsync("/api/Goals/progress", new { Date = today.AddDays(-1), ActualCalories = 1900 })).EnsureSuccessStatusCode();
        (await client.PostAsJsonAsync("/api/Goals/progress", new { Date = today, ActualCalories = 2000 })).EnsureSuccessStatusCode();
        var history = await client.GetFromJsonAsync<GoalProgressHistoryResponse>("/api/Goals/progress?days=7");
        var yesterday = history!.ProgressEntries.Single(e => e.Date == today.AddDays(-1));

        // Someone else's check-in is not found, so nothing is removed.
        (await stranger.DeleteAsync($"/api/Goals/progress/{yesterday.Id}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await client.DeleteAsync($"/api/Goals/progress/{yesterday.Id}")).StatusCode.Should().Be(HttpStatusCode.NoContent);
        history = await client.GetFromJsonAsync<GoalProgressHistoryResponse>("/api/Goals/progress?days=7");
        history!.ProgressEntries.Should().ContainSingle().Which.Date.Should().Be(today);

        var goal = await client.GetFromJsonAsync<GoalIdResponse>("/api/Goals");
        (await client.DeleteAsync($"/api/Goals/{goal!.Id}")).StatusCode.Should().Be(HttpStatusCode.NoContent);

        (await client.GetAsync("/api/Goals")).Content.Headers.ContentLength.Should().Be(0);
        var daily = await client.GetFromJsonAsync<DailyNutritionResponse>($"/api/Nutrition/daily?date={today:yyyy-MM-dd}");
        daily!.TargetCalories.Should().BeNull();
        history = await client.GetFromJsonAsync<GoalProgressHistoryResponse>("/api/Goals/progress?days=7");
        history!.ProgressEntries.Should().BeEmpty();
    }

    private sealed record GoalIdResponse(Guid Id);

    private sealed record DailyNutritionResponse(
        DateOnly Date,
        decimal TotalCalories,
        decimal TotalProtein,
        decimal TotalCarbs,
        decimal TotalFat,
        decimal? TargetCalories,
        decimal? TargetProtein
    );

    private sealed record GoalProgressHistoryResponse(GoalSummaryResponse? Goal, List<GoalProgressEntryResponse> ProgressEntries);
    private sealed record GoalSummaryResponse(decimal? TargetCalories, decimal? TargetProteinGrams, decimal? TargetCarbsGrams, decimal? TargetFatGrams);
    private sealed record GoalProgressEntryResponse(Guid Id, DateOnly Date, decimal ActualCalories, decimal ActualProteinGrams, decimal ActualCarbsGrams, decimal ActualFatGrams);
}
