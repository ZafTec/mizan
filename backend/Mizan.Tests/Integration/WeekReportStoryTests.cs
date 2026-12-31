using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Mizan.Application.Ai.Tools;
using Mizan.Application.Interfaces;
using Mizan.Application.Queries;
using Mizan.Contracts.Ai;
using Mizan.Contracts.Nutrition;
using Mizan.Domain.Entities;
using Mizan.Infrastructure.Data;
using Xunit;

namespace Mizan.Tests.Integration;

[Collection("ApiIntegration")]
public sealed class WeekReportStoryTests
{
    private static readonly DateOnly Today = DateOnly.FromDateTime(DateTime.UtcNow);
    private readonly ApiTestFixture _fixture;
    public WeekReportStoryTests(ApiTestFixture fixture) => _fixture = fixture;

    /// <summary>
    /// A person's last seven days: an unlogged day stays empty and out of the average, and so does today, which is not
    /// over. Training counts finished sets, and the weight is compared with the last one before the week. The same week
    /// comes as a picture, and nobody else's rows are in it.
    /// </summary>
    [Fact]
    public async Task AWeekIsReportedInNumbersWordsAndAPicture()
    {
        var (client, user) = await PersonWithAWeekAsync();

        var week = (await client.GetFromJsonAsync<WeekReportDto>("/api/Nutrition/week-report"))!;

        week.From.Should().Be(Today.AddDays(-6));
        week.Days.Should().HaveCount(7);
        week.Days.Where(day => day.Calories is null).Should().HaveCount(4);
        week.LoggedDays.Should().Be(3);
        week.AverageCalories.Should().Be(2000m, "the days of 1,800 and 2,200, not today's 400");
        week.AverageProteinGrams.Should().Be(110m);
        week.AverageLeavesOutToday.Should().BeTrue();
        week.Training.Should().Be(new WeekReportTraining(1, 2));
        week.Weight.Should().Be(new WeekReportWeight(80.4m, Today.AddDays(-1), -0.6m, Today.AddDays(-9)));
        week.Summary.Should().Equal(
            "Food logged on 3 of 7 days.",
            "Average day: 2,000 of 2,100 kcal, 110 of 140 g protein, today not counted.",
            "1 workout, 2 sets done.",
            $"Weight 80.4 kg, down 0.6 kg since {Today.AddDays(-9).ToString("d MMM", System.Globalization.CultureInfo.InvariantCulture)}.");

        var picture = await client.GetAsync("/api/Nutrition/week-report/image");
        picture.StatusCode.Should().Be(HttpStatusCode.OK);
        picture.Content.Headers.ContentType!.MediaType.Should().Be("image/png");
        picture.Headers.CacheControl!.NoStore.Should().BeTrue();
        (await picture.Content.ReadAsByteArrayAsync()).Take(4).Should().Equal(0x89, (byte)'P', (byte)'N', (byte)'G');

        var before = (await client.GetFromJsonAsync<WeekReportDto>($"/api/Nutrition/week-report?to={Today.AddDays(-7):yyyy-MM-dd}"))!;
        before.Summary.Should().Contain("No food was logged in these 7 days.").And.Contain("No workouts logged.");
        (await client.GetAsync($"/api/Nutrition/week-report/image?to={Today.AddDays(-7):yyyy-MM-dd}")).StatusCode.Should().Be(HttpStatusCode.OK);
        user.Should().NotBeEmpty();
    }

    /// <summary>
    /// A person looks back over more than a week: each logged day is judged against the calorie target except today, and
    /// the averages and the days that reached the protein target come with it. Without a goal nothing is judged.
    /// </summary>
    [Fact]
    public async Task APersonLooksBackOverTheirDays()
    {
        var (client, user) = await PersonWithAWeekAsync();

        var range = (await client.GetFromJsonAsync<DailyNutritionRangeResult>("/api/Meals/range?days=14"))!;

        range.Days.Select(day => (day.Date, day.Standing)).Should().Equal(
            (Today.AddDays(-5), "OnTarget"), (Today.AddDays(-2), "OnTarget"), (Today, "InProgress"));
        range.AverageCalories.Should().Be(2000m);
        range.AverageProteinGrams.Should().Be(110m);
        range.AverageLeavesOutToday.Should().BeTrue();
        range.TargetCalories.Should().Be(2100m);
        range.ProteinTargetDays.Should().Be(0);

        // A new goal is seen at once, though no food was logged since.
        (await client.PostAsJsonAsync("/api/Goals", new { goalType = "maintenance", targetCalories = 1500, targetProteinGrams = 100 }))
            .IsSuccessStatusCode.Should().BeTrue();
        var stricter = (await client.GetFromJsonAsync<DailyNutritionRangeResult>("/api/Meals/range?days=14"))!;
        stricter.Days.Select(day => day.Standing).Should().Equal("Over", "Over", "InProgress");
        stricter.ProteinTargetDays.Should().Be(2);
        user.Should().NotBeEmpty();
    }

    /// <summary>
    /// Someone who let the assistant read food only gets the picture from it, but the model is told nothing about
    /// their training or weight.
    /// </summary>
    [Fact]
    public async Task TheAssistantShowsTheWeek_AndReadsOnlyTheFood()
    {
        var (_, user) = await PersonWithAWeekAsync();
        using var scope = _fixture.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<MizanDbContext>();
        db.UserAiConsents.Add(new UserAiConsent { UserId = user, Enabled = true, ShareNutrition = true, UpdatedAt = DateTime.UtcNow });
        await db.SaveChangesAsync();
        scope.ServiceProvider.GetRequiredService<IHttpContextAccessor>().HttpContext = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, user.ToString())], "test")),
        };
        var signedIn = scope.ServiceProvider.GetRequiredService<IAiToolRunner>();

        var run = await signedIn.RunAssistantAsync(new AiToolCall("1", "get_nutrition", """{"view":"week"}"""), new AiToolContext(user));

        run.Invocation.Succeeded.Should().BeTrue(run.Invocation.Error);
        run.ModelText.Should().Contain("Average day").And.NotContain("workout").And.NotContain("Weight");
        var card = run.Cards.Should().ContainSingle().Subject;
        card.Type.Should().Be(AiCardTypes.WeekReport);
        card.Data.GetProperty("to").GetString().Should().Be(Today.ToString("yyyy-MM-dd"));
    }

    private async Task<(HttpClient Client, Guid User)> PersonWithAWeekAsync()
    {
        await _fixture.ResetDatabaseAsync();
        var user = Guid.NewGuid();
        var other = Guid.NewGuid();
        await _fixture.SeedUserAsync(user, $"week-{user:N}@example.com");
        await _fixture.SeedUserAsync(other, $"week-{other:N}@example.com");
        using var scope = _fixture.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<MizanDbContext>();
        FoodDiaryEntry Food(Guid who, int daysAgo, decimal calories, decimal protein) => new()
        {
            Id = Guid.NewGuid(),
            UserId = who,
            EntryDate = Today.AddDays(-daysAgo),
            MealType = "LUNCH",
            Name = "Lunch",
            Servings = 1,
            Calories = calories,
            ProteinGrams = protein,
            LoggedAt = DateTime.UtcNow,
        };
        db.FoodDiaryEntries.AddRange(Food(user, 0, 400, 20), Food(user, 2, 1800, 100), Food(user, 5, 2000, 100), Food(user, 5, 200, 20), Food(other, 1, 9000, 900));
        db.UserGoals.Add(new UserGoal { Id = Guid.NewGuid(), UserId = user, GoalType = "maintenance", TargetCalories = 2100, TargetProteinGrams = 140, IsActive = true, CreatedAt = DateTime.UtcNow });
        db.BodyMeasurements.AddRange(
            new BodyMeasurement { Id = Guid.NewGuid(), UserId = user, MeasurementDate = Today.AddDays(-9), WeightKg = 81m, CreatedAt = DateTime.UtcNow },
            new BodyMeasurement { Id = Guid.NewGuid(), UserId = user, MeasurementDate = Today.AddDays(-1), WeightKg = 80.4m, CreatedAt = DateTime.UtcNow });
        var exercise = await db.Exercises.Where(e => !e.IsCustom).Select(e => e.Id).FirstAsync();
        var workout = new Workout { Id = Guid.NewGuid(), UserId = user, WorkoutDate = Today.AddDays(-3), CreatedAt = DateTime.UtcNow };
        var done = new WorkoutExercise { Id = Guid.NewGuid(), WorkoutId = workout.Id, ExerciseId = exercise };
        foreach (var completed in new[] { true, true, false })
            done.Sets.Add(new ExerciseSet { Id = Guid.NewGuid(), SetNumber = done.Sets.Count + 1, Reps = 8, Completed = completed });
        workout.Exercises.Add(done);
        db.Workouts.Add(workout);
        await db.SaveChangesAsync();
        return (_fixture.CreateAuthenticatedClient(user, $"week-{user:N}@example.com"), user);
    }
}
