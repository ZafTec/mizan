using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Mizan.Application.Queries;
using Mizan.Domain;
using Mizan.Infrastructure.Data;
using Mizan.Infrastructure.Data.Seed;
using Xunit;

namespace Mizan.Tests.Integration;

/// <summary>Stories of training against what was done before: the kinds of set, the last session, records and one exercise's history.</summary>
[Collection("ApiIntegration")]
public sealed class ExerciseHistoryStoryTests
{
    private static readonly Guid BenchPress = CatalogueId("Bench Press");
    private static readonly Guid Plank = CatalogueId("Plank");

    private readonly ApiTestFixture _fixture;
    public ExerciseHistoryStoryTests(ApiTestFixture fixture) => _fixture = fixture;

    /// <summary>
    /// A person warms up heavier than they then work. The warm-up is kept with its kind, and no record, volume,
    /// set count or statistic takes it in.
    /// </summary>
    [Fact]
    public async Task AWarmUpIsKeptButCountsInNoRecordVolumeOrStatistic()
    {
        await _fixture.ResetDatabaseAsync();
        using var client = await SignInAsync("warmup");

        var logged = await LogAsync(client, Today, BenchPress,
            new { reps = 1, weightKg = 120m, kind = "WarmUp" },
            new { reps = 5, weightKg = 100m, rpe = 8.5m },
            new { reps = 8, weightKg = 80m, kind = "Drop" });

        logged.PersonalRecords.Should().ContainSingle().Which.Value.Should().Be(100);
        var workout = await client.GetFromJsonAsync<Workout>($"/api/Workouts/{logged.Id}");
        workout!.Exercises.Single().Sets.Select(s => (s.Kind, s.Rpe)).Should()
            .Equal(("WarmUp", null), ("Working", 8.5m), ("Drop", null));
        workout.CompletedSets.Should().Be(2);
        workout.VolumeKg.Should().Be((5 * 100) + (8 * 80));
        var stats = await client.GetFromJsonAsync<Stats>("/api/Workouts/stats");
        stats!.TotalVolumeKg.Should().Be(1140);
        stats.MaxSessionVolume.Should().Be(1140);
        stats.HeaviestLift.WeightKg.Should().Be(100);
        stats.PerMuscleGroup.Should().ContainSingle().Which.Sets.Should().Be(2);
    }

    /// <summary>The next session of a template follows the working sets: warm-ups and drops around them change nothing.</summary>
    [Fact]
    public async Task ProgressionFollowsTheWorkingSetsOnly()
    {
        await _fixture.ResetDatabaseAsync();
        using var client = await SignInAsync("progression");
        var saved = await client.PostAsJsonAsync("/api/WorkoutTemplates", new
        {
            name = "Push",
            exercises = new[] { new { exerciseId = BenchPress, sets = 2, repsPerSet = 5, progressionType = "IncreaseAllEvenly", progressionStrategy = "all", progressionAmountKg = 2.5m, targetType = "Reps" } },
        });
        saved.IsSuccessStatusCode.Should().BeTrue(await saved.Content.ReadAsStringAsync());
        var template = (await client.GetFromJsonAsync<List<Named>>("/api/WorkoutTemplates"))!.Single(t => t.Name == "Push");

        var response = await client.PostAsJsonAsync("/api/Workouts", new
        {
            workoutDate = Today,
            templateId = template.Id,
            exercises = new[]
            {
                new
                {
                    exerciseId = BenchPress,
                    sets = new object[]
                    {
                        new { reps = 10, weightKg = 40m, kind = "WarmUp" },
                        new { reps = 5, weightKg = 80m },
                        new { reps = 5, weightKg = 80m, kind = "Failure" },
                        new { reps = 3, weightKg = 50m, kind = "Drop" },
                    },
                },
            },
        });
        response.IsSuccessStatusCode.Should().BeTrue(await response.Content.ReadAsStringAsync());

        var next = await client.GetFromJsonAsync<NextSession>($"/api/WorkoutTemplates/{template.Id}/next-session");
        next!.Exercises.Single().Sets.Select(s => s.WeightKg).Should().Equal(82.5m, 82.5m);
    }

    /// <summary>
    /// At the bar a person sees what they did last time and the record to beat. An exercise they never did is not
    /// in the answer, and another person's workouts are never in it.
    /// </summary>
    [Fact]
    public async Task AnExerciseShowsItsLastSessionAndTheRecordToBeat()
    {
        await _fixture.ResetDatabaseAsync();
        using var other = await SignInAsync("other");
        await LogAsync(other, Today, BenchPress, new { reps = 1, weightKg = 200m });
        using var client = await SignInAsync("last");
        await LogAsync(client, Today.AddDays(-7), BenchPress, new { reps = 3, weightKg = 105m });
        await LogAsync(client, Today.AddDays(-2), BenchPress,
            new { reps = 5, weightKg = 100m }, new { reps = 4, weightKg = 100m }, new { reps = 5, weightKg = 100m, completed = false });

        var performance = await client.GetFromJsonAsync<List<Performance>>($"/api/Exercises/performance?ids={BenchPress}&ids={Plank}");

        var bench = performance.Should().ContainSingle().Which;
        bench.ExerciseId.Should().Be(BenchPress);
        bench.Last.Should().ContainSingle().Which.Date.Should().Be(Today.AddDays(-2));
        bench.Last[0].Sets.Select(s => (s.Reps, s.WeightKg)).Should().Equal((5, 100m), (4, 100m));
        bench.Records.Should().Equal(new Record("Weight", 105, Today.AddDays(-7)));
    }

    /// <summary>One exercise opens with how it is done, its records, its trend and each session, newest first.</summary>
    [Fact]
    public async Task AnExercisePageHoldsTheHowToRecordsAndHistory()
    {
        await _fixture.ResetDatabaseAsync();
        using var client = await SignInAsync("history");
        await LogAsync(client, Today.AddDays(-9), BenchPress, new { reps = 10, weightKg = 90m });
        await LogAsync(client, Today.AddDays(-4), BenchPress, new { reps = 1, weightKg = 100m });
        await LogAsync(client, Today, BenchPress, new { reps = 5, weightKg = 95m });

        var history = await client.GetFromJsonAsync<History>($"/api/Exercises/{BenchPress}/history?pageSize=2");

        history!.Exercise.Name.Should().Be("Bench Press");
        history.Exercise.Description.Should().NotBeNullOrWhiteSpace();
        history.Records.Should().Equal(new Record("Weight", 100, Today.AddDays(-4)));
        history.EstimatedOneRepMax.Should().Be(new Record("Weight", OneRepMax.Estimate(90, 10), Today.AddDays(-9)));
        history.Points.Select(p => (p.Best, p.IsPersonalRecord)).Should().Equal((90, true), (100, true), (95, false));
        history.Sessions.TotalCount.Should().Be(3);
        history.Sessions.Items.Select(s => s.Date).Should().Equal(Today, Today.AddDays(-4));
    }

    /// <summary>Another person's own exercise is not there to look at.</summary>
    [Fact]
    public async Task AnotherPersonsOwnExerciseIsNotFound()
    {
        await _fixture.ResetDatabaseAsync();
        using var owner = await SignInAsync("owner");
        var created = await (await owner.PostAsJsonAsync("/api/Exercises", new { name = "Garage lift", category = "Strength" }))
            .Content.ReadFromJsonAsync<Named>();
        using var client = await SignInAsync("stranger");

        (await owner.GetAsync($"/api/Exercises/{created!.Id}/history")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await client.GetAsync($"/api/Exercises/{created.Id}/history")).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Theory]
    [InlineData("Cooldown", 8)]
    [InlineData("Working", 11)]
    public async Task AnUnknownKindOrEffortIsRefused(string kind, int rpe)
    {
        await _fixture.ResetDatabaseAsync();
        using var client = await SignInAsync("refused");
        var response = await client.PostAsJsonAsync("/api/Workouts", new
        {
            workoutDate = Today,
            exercises = new[] { new { exerciseId = BenchPress, sets = new[] { new { reps = 5, weightKg = 80, kind, rpe } } } },
        });
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    /// <summary>Every catalogue exercise says how it is done, and running the text again keeps an administrator's words.</summary>
    [Fact]
    public async Task EveryCatalogueExerciseSaysHowItIsDone()
    {
        await _fixture.ResetDatabaseAsync();
        using var scope = _fixture.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<MizanDbContext>();
        (await db.Exercises.Where(e => !e.IsCustom && e.Description == null).Select(e => e.Name).ToListAsync()).Should().BeEmpty();

        await db.Exercises.Where(e => e.Id == BenchPress).ExecuteUpdateAsync(e => e.SetProperty(x => x.Description, "Our own words"));
        await db.Database.ExecuteSqlRawAsync(ExerciseGuides.Sql);
        (await db.Exercises.Where(e => e.Id == BenchPress).Select(e => e.Description).SingleAsync()).Should().Be("Our own words");
        await db.Exercises.Where(e => e.Id == BenchPress).ExecuteUpdateAsync(e => e.SetProperty(x => x.Description, (string?)null));
        await db.Database.ExecuteSqlRawAsync(ExerciseGuides.Sql);
    }

    private static DateOnly Today => DateOnly.FromDateTime(DateTime.UtcNow);

    private static Guid CatalogueId(string name) =>
        Guid.Parse(Convert.ToHexString(System.Security.Cryptography.MD5.HashData(System.Text.Encoding.UTF8.GetBytes($"mizan-exercise:{name}"))));

    private async Task<HttpClient> SignInAsync(string prefix)
    {
        var id = Guid.NewGuid();
        var email = $"{prefix}-{id:N}@example.com";
        await _fixture.SeedUserAsync(id, email);
        return _fixture.CreateAuthenticatedClient(id, email);
    }

    private static async Task<Logged> LogAsync(HttpClient client, DateOnly date, Guid exerciseId, params object[] sets)
    {
        var response = await client.PostAsJsonAsync("/api/Workouts", new { workoutDate = date, exercises = new[] { new { exerciseId, sets } } });
        response.IsSuccessStatusCode.Should().BeTrue(await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<Logged>())!;
    }

    private sealed record Named(Guid Id, string Name);
    private sealed record Logged(Guid Id, List<LoggedRecord> PersonalRecords);
    private sealed record LoggedRecord(string Measure, decimal Value);
    private sealed record Set(int? Reps, decimal? WeightKg, string Kind, decimal? Rpe);
    private sealed record WorkoutExercise(List<Set> Sets);
    private sealed record Workout(List<WorkoutExercise> Exercises, int CompletedSets, decimal VolumeKg);
    private sealed record Heaviest(decimal WeightKg);
    private sealed record Muscle(int Sets);
    private sealed record Stats(decimal TotalVolumeKg, decimal MaxSessionVolume, Heaviest HeaviestLift, List<Muscle> PerMuscleGroup);
    private sealed record NextSession(List<WorkoutExercise> Exercises);
    private sealed record Record(string Measure, decimal Value, DateOnly Date);
    private sealed record Session(DateOnly Date, List<Set> Sets);
    private sealed record Performance(Guid ExerciseId, List<Session> Last, List<Record> Records);
    private sealed record Point(decimal Best, bool IsPersonalRecord);
    private sealed record Sessions(List<Session> Items, int TotalCount);
    private sealed record Shown(string Name, string? Description);
    private sealed record History(Shown Exercise, List<Record> Records, Record? EstimatedOneRepMax, List<Point> Points, Sessions Sessions);
}
