using System.Text.Json;
using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Mizan.Domain.Entities;
using Mizan.Infrastructure.Data;
using Mizan.Infrastructure.Migrations;
using Xunit;

namespace Mizan.Tests.Integration;

/// <summary>Stories of the workout module: logging every kind of exercise, templates, records and the catalogue.</summary>
[Collection("ApiIntegration")]
public sealed class WorkoutModuleStoryTests
{
    private static readonly Guid SitUp = CatalogueId("Sit-Up");
    private static readonly Guid Plank = CatalogueId("Plank");
    private static readonly Guid BenchPress = CatalogueId("Bench Press");
    private static readonly Guid LyingToeTouch = CatalogueId("Lying Toe Touch");

    private readonly ApiTestFixture _fixture;
    public WorkoutModuleStoryTests(ApiTestFixture fixture) => _fixture = fixture;

    /// <summary>
    /// The web sends when a session started and finished, not how long it ran. The length is kept,
    /// and stats average only sessions that have one.
    /// </summary>
    [Fact]
    public async Task AWorkoutLoggedFromTheWebKeepsItsLength_AndStatsAverageOnlyTimedSessions()
    {
        await _fixture.ResetDatabaseAsync();
        using var client = await SignInAsync("duration");
        var started = DateTime.UtcNow.AddMinutes(-47);

        var timed = await PostAsync(client, new
        {
            name = "Push",
            workoutDate = Today,
            startedAt = started,
            completedAt = DateTime.UtcNow,
            exercises = new[] { Exercise(BenchPress, new { reps = 5, weightKg = 80m, completed = true }) }
        });
        await PostAsync(client, new
        {
            name = "Untimed",
            workoutDate = Today,
            exercises = new[] { Exercise(BenchPress, new { reps = 5, weightKg = 80m, completed = true }) }
        });

        var workout = await client.GetFromJsonAsync<WorkoutResponse>($"/api/Workouts/{timed.Id}");
        workout!.DurationMinutes.Should().Be(47);
        var stats = await client.GetFromJsonAsync<StatsResponse>("/api/Workouts/stats");
        stats!.AverageSessionMinutes.Should().Be(47);
    }

    /// <summary>Sit-ups set a record in reps and a plank in seconds, beside a lift's record in kilograms.</summary>
    [Fact]
    public async Task BodyweightRepsAndHoldTimesSetPersonalRecords()
    {
        await _fixture.ResetDatabaseAsync();
        using var client = await SignInAsync("records");

        var first = await PostAsync(client, new
        {
            workoutDate = Today,
            exercises = new[]
        {
            Exercise(SitUp, new { reps = 25, completed = true }, new { reps = 30, completed = true }),
            Exercise(Plank, new { durationSeconds = 45, completed = true }),
        }
        });
        var second = await PostAsync(client, new
        {
            workoutDate = Today,
            exercises = new[]
        {
            Exercise(SitUp, new { reps = 32, completed = true }),
            Exercise(Plank, new { durationSeconds = 40, completed = true }),
            Exercise(SitUp, new { reps = 35, completed = false }),
        }
        });

        first.PersonalRecords.Should().BeEquivalentTo(new[]
        {
            new RecordResponse(SitUp, "Sit-Up", "Reps", 30, null),
            new RecordResponse(Plank, "Plank", "Time", 45, null),
        });
        second.PersonalRecords.Should().ContainSingle().Which.Should().Be(new RecordResponse(SitUp, "Sit-Up", "Reps", 32, 30));
        var stats = await client.GetFromJsonAsync<StatsResponse>("/api/Workouts/stats");
        stats!.PersonalRecordCount.Should().Be(3);
    }

    /// <summary>
    /// A template with toe touches early and again as a slow cool-down plans each copy from its own
    /// copy in the last workout, and says how each exercise is tracked.
    /// </summary>
    [Fact]
    public async Task ATemplateThatRepeatsAnExercisePlansEachCopyFromItsOwnSets()
    {
        await _fixture.ResetDatabaseAsync();
        using var client = await SignInAsync("repeat");
        var save = await client.PostAsJsonAsync("/api/WorkoutTemplates", new
        {
            name = "Core finisher",
            exercises = new object[]
            {
                TemplateExercise(LyingToeTouch, 30),
                TemplateExercise(Plank, null, "time", 45),
                TemplateExercise(LyingToeTouch, 15),
            },
        });
        save.StatusCode.Should().Be(HttpStatusCode.Created, await save.Content.ReadAsStringAsync());
        var templateId = (await save.Content.ReadFromJsonAsync<IdResponse>())!.Id;

        await PostAsync(client, new
        {
            workoutDate = Today,
            templateId,
            exercises = new[]
        {
            Exercise(LyingToeTouch, new { reps = 30, weightKg = 5m, completed = true }),
            Exercise(Plank, new { durationSeconds = 45, completed = true }),
            Exercise(LyingToeTouch, new { reps = 15, completed = true }),
        }
        });

        var next = await client.GetFromJsonAsync<NextSessionResponse>($"/api/WorkoutTemplates/{templateId}/next-session");
        next!.Exercises.Select(e => e.Tracking).Should().Equal("Reps", "Time", "Reps");
        next.Exercises.Select(e => e.TargetType).Should().Equal("Reps", "Time", "Reps");
        next.Exercises[0].Sets.Single().WeightKg.Should().Be(5m);
        next.Exercises[2].Sets.Single().WeightKg.Should().BeNull("nothing says a weight for it");
        next.Exercises[2].Sets.Single().TargetReps.Should().Be(15);
    }

    /// <summary>A template's next session can be logged as done in one step, on today's date.</summary>
    [Fact]
    public async Task ATemplatesNextSessionIsLoggedAsPlanned()
    {
        await _fixture.ResetDatabaseAsync();
        using var client = await SignInAsync("planned");
        var save = await client.PostAsJsonAsync("/api/WorkoutTemplates", new
        {
            name = "Quick core",
            exercises = new object[] { TemplateExercise(SitUp, 20), TemplateExercise(Plank, null, "Time", 30) },
        });
        var templateId = (await save.Content.ReadFromJsonAsync<IdResponse>())!.Id;

        var logged = await client.PostAsync($"/api/WorkoutTemplates/{templateId}/log-planned", null);

        logged.StatusCode.Should().Be(HttpStatusCode.OK, await logged.Content.ReadAsStringAsync());
        var history = await client.GetFromJsonAsync<HistoryResponse>("/api/Workouts");
        var workout = history!.Items.Single();
        workout.TemplateId.Should().Be(templateId);
        workout.CompletedSets.Should().Be(2);
        workout.Exercises.Select(e => (e.ExerciseName, e.Tracking)).Should().Equal(("Sit-Up", "Reps"), ("Plank", "Time"));
        workout.Exercises[1].Sets.Single().DurationSeconds.Should().Be(30);
    }

    /// <summary>
    /// Someone whose profile publishes workouts gets each one on their feed wherever it was logged: the API, an
    /// agent, or a planned session from Telegram. Any one can be kept off, nobody else is published, and sharing
    /// a workout that is already there adds the caption to its post instead of a second post.
    /// </summary>
    [Fact]
    public async Task WorkoutsGoToTheFeedByThePersonsOwnSetting_AndOneCanBeKeptOff()
    {
        await _fixture.ResetDatabaseAsync();
        using var client = await SignInAsync("publishes");
        var save = await client.PostAsJsonAsync("/api/WorkoutTemplates", new { name = "Core", exercises = new object[] { TemplateExercise(SitUp, 20) } });
        var templateId = (await save.Content.ReadFromJsonAsync<IdResponse>())!.Id;
        object Workout(string name, bool? publish = null) => new
        {
            name,
            workoutDate = Today,
            publish,
            exercises = new[] { Exercise(SitUp, new { reps = 20, completed = true }) },
        };
        async Task<JsonElement> LogAsync(HttpResponseMessage response)
        {
            response.IsSuccessStatusCode.Should().BeTrue(await response.Content.ReadAsStringAsync());
            return await response.Content.ReadFromJsonAsync<JsonElement>();
        }
        Task<HttpResponseMessage> AgentAsync(string name, bool? publish = null) => client.PostAsJsonAsync("/api/tools/log_workout/call",
            new { surface = "mcp", arguments = new { name, publish, exercises = new[] { new { exerciseName = "Sit-Up", sets = new[] { new { reps = 20 } } } } } });
        Task<HttpResponseMessage> ProfileAsync(bool publishes) => client.PostAsJsonAsync("/api/Social/profile",
            new { displayName = "Lifter", bio = (string?)null, avatarUrl = (string?)null, defaultPublishWorkouts = publishes });

        // Without a profile nothing is published, and asking for it still logs the workout and says why.
        (await LogAsync(await client.PostAsJsonAsync("/api/Workouts", Workout("No profile")))).GetProperty("feedItemId").ValueKind.Should().Be(JsonValueKind.Null);
        var refused = await LogAsync(await client.PostAsJsonAsync("/api/Workouts", Workout("Asked", publish: true)));
        refused.GetProperty("feedItemId").ValueKind.Should().Be(JsonValueKind.Null);
        refused.GetProperty("feedNote").GetString().Should().StartWith("Logged, but not shared").And.Contain("social profile");

        // The setting off: only the one asked for.
        (await ProfileAsync(false)).EnsureSuccessStatusCode();
        await LogAsync(await AgentAsync("Off by default"));
        await LogAsync(await AgentAsync("Asked by agent", publish: true));

        // The setting on: every surface publishes, and each can keep one off.
        (await ProfileAsync(true)).EnsureSuccessStatusCode();
        var api = await LogAsync(await client.PostAsJsonAsync("/api/Workouts", Workout("From the API")));
        await LogAsync(await client.PostAsJsonAsync("/api/Workouts", Workout("Private API", publish: false)));
        (await (await AgentAsync("From an agent")).Content.ReadAsStringAsync()).Should().Contain("feedItemId");
        await LogAsync(await AgentAsync("Private agent", publish: false));
        await LogAsync(await client.PostAsync($"/api/WorkoutTemplates/{templateId}/log-planned", null));
        await LogAsync(await client.PostAsync($"/api/WorkoutTemplates/{templateId}/log-planned?publish=false", null));

        var again = await LogAsync(await client.PostAsJsonAsync("/api/Social/feed",
            new { type = "WorkoutCompleted", workoutId = api.GetProperty("id").GetGuid(), templateId = (Guid?)null, achievementId = (Guid?)null, caption = "Felt light" }));
        again.GetProperty("id").GetGuid().Should().Be(api.GetProperty("feedItemId").GetGuid());

        using var scope = _fixture.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<MizanDbContext>();
        (await db.Workouts.CountAsync()).Should().Be(10);
        var posts = await db.FeedItems.OrderBy(item => item.CreatedAt).Select(item => new { item.Workout!.Name, item.Caption }).ToListAsync();
        posts.Select(post => post.Name).Should().Equal("Asked by agent", "From the API", "From an agent", "Core");
        posts.Single(post => post.Name == "From the API").Caption.Should().Be("Felt light");
    }

    /// <summary>A template's sets must be loggable: a known target, reps above zero, rest that makes sense.</summary>
    [Fact]
    public async Task ATemplateWithATargetThatCannotBeLoggedIsRefusedWithTheField()
    {
        await _fixture.ResetDatabaseAsync();
        using var client = await SignInAsync("checks");

        var response = await client.PostAsJsonAsync("/api/WorkoutTemplates", new
        {
            name = "Broken",
            exercises = new object[] { TemplateExercise(SitUp, 20, "laps", null) },
        });

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync()).Should().Contain("Reps, Time or Distance");
    }

    /// <summary>
    /// "Bodyweight" is not refused as a category: the exercise is saved as strength work with bodyweight
    /// equipment and is tracked in reps. Deleting it while a template uses it names that template.
    /// </summary>
    [Fact]
    public async Task ABodyweightExerciseIsSavedAndItsDeleteNamesTheTemplateThatUsesIt()
    {
        await _fixture.ResetDatabaseAsync();
        using var client = await SignInAsync("custom");

        var created = await client.PostAsJsonAsync("/api/Exercises", new { name = "Frog Crunch", category = "Bodyweight", muscleGroup = "Core" });
        created.IsSuccessStatusCode.Should().BeTrue(await created.Content.ReadAsStringAsync());
        var exerciseId = (await created.Content.ReadFromJsonAsync<IdResponse>())!.Id;
        var found = await client.GetFromJsonAsync<ExercisesResponse>("/api/Exercises?searchTerm=frogcrunch");
        found!.Items.Should().ContainSingle().Which.Should().Be(new ExerciseResponse(exerciseId, "Frog Crunch", "Strength", "Bodyweight", "Reps"));

        await client.PostAsJsonAsync("/api/WorkoutTemplates", new { name = "Abs day", exercises = new object[] { TemplateExercise(exerciseId, 20) } });
        var delete = await client.DeleteAsync($"/api/Exercises/{exerciseId}");

        delete.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await delete.Content.ReadAsStringAsync()).Should().Contain("Abs day");
    }

    /// <summary>
    /// An old duplicate row ("Planks" beside "Plank") is merged into the catalogue row: the workouts and
    /// templates that used it, and the draft in progress, move over, and the old row is gone. A person's
    /// own "Sit-Up" folds into the catalogue's.
    /// </summary>
    [Fact]
    public async Task OldDuplicateExercisesAndSameNamedCustomOnesMergeIntoTheCatalogue()
    {
        await _fixture.ResetDatabaseAsync();
        var userId = Guid.NewGuid();
        await _fixture.SeedUserAsync(userId, $"merge-{userId:N}@example.com");
        var legacy = Guid.NewGuid();
        var custom = Guid.NewGuid();
        using (var scope = _fixture.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<MizanDbContext>();
            db.Exercises.Add(new Exercise { Id = legacy, Name = "Planks", Category = "Bodyweight", MuscleGroup = "Core", IsApproved = true, CreatedAt = DateTime.UtcNow });
            db.Exercises.Add(new Exercise { Id = custom, Name = "sit-up", Category = "Strength", IsCustom = true, CreatedByUserId = userId, CreatedAt = DateTime.UtcNow });
            var workout = new Workout { Id = Guid.NewGuid(), UserId = userId, WorkoutDate = DateOnly.FromDateTime(DateTime.UtcNow), CreatedAt = DateTime.UtcNow };
            workout.Exercises.Add(new WorkoutExercise { Id = Guid.NewGuid(), WorkoutId = workout.Id, ExerciseId = legacy });
            workout.Exercises.Add(new WorkoutExercise { Id = Guid.NewGuid(), WorkoutId = workout.Id, ExerciseId = custom, SortOrder = 1 });
            db.Workouts.Add(workout);
            var template = new WorkoutTemplate { Id = Guid.NewGuid(), UserId = userId, Name = "Old core", CreatedAt = DateTime.UtcNow, UpdatedAt = DateTime.UtcNow };
            template.Exercises.Add(new WorkoutTemplateExercise { Id = Guid.NewGuid(), TemplateId = template.Id, ExerciseId = legacy, Sets = 3 });
            db.WorkoutTemplates.Add(template);
            db.WorkoutDrafts.Add(new WorkoutDraft { UserId = userId, Payload = $$"""{"exercises":[{"exerciseId":"{{legacy}}","sets":[]},{"exerciseId":"{{custom}}","sets":[]}]}""", UpdatedAt = DateTime.UtcNow });
            await db.SaveChangesAsync();

#pragma warning disable EF1002
            await db.Database.ExecuteSqlRawAsync(WorkoutCatalogueMotion.MergeSql);
#pragma warning restore EF1002
        }

        using (var scope = _fixture.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<MizanDbContext>();
            (await db.Exercises.AnyAsync(e => e.Id == legacy || e.Id == custom)).Should().BeFalse();
            (await db.WorkoutExercises.Where(e => e.Workout.UserId == userId).OrderBy(e => e.SortOrder).Select(e => e.ExerciseId).ToListAsync())
                .Should().Equal(Plank, SitUp);
            (await db.WorkoutTemplateExercises.Where(e => e.Template.UserId == userId).Select(e => e.ExerciseId).SingleAsync()).Should().Be(Plank);
            var draft = await db.WorkoutDrafts.SingleAsync(d => d.UserId == userId);
            draft.Payload.Should().Contain(Plank.ToString()).And.Contain(SitUp.ToString()).And.NotContain(legacy.ToString());
            (await db.Exercises.AnyAsync(e => e.Category == "Bodyweight")).Should().BeFalse();
        }
    }

    private static DateOnly Today => DateOnly.FromDateTime(DateTime.UtcNow);

    private static Guid CatalogueId(string name)
    {
        var hash = System.Security.Cryptography.MD5.HashData(System.Text.Encoding.UTF8.GetBytes($"mizan-exercise:{name}"));
        return Guid.Parse(Convert.ToHexString(hash));
    }

    private static object Exercise(Guid exerciseId, params object[] sets) => new { exerciseId, sets };

    private static object TemplateExercise(Guid exerciseId, int? reps, string targetType = "Reps", int? targetSeconds = null) => new
    {
        exerciseId,
        sets = 1,
        repsPerSet = reps,
        progressionType = "None",
        progressionStrategy = "all",
        targetType,
        targetSeconds,
    };

    private async Task<HttpClient> SignInAsync(string prefix)
    {
        var id = Guid.NewGuid();
        var email = $"{prefix}-{id:N}@example.com";
        await _fixture.SeedUserAsync(id, email);
        return _fixture.CreateAuthenticatedClient(id, email);
    }

    private static async Task<LoggedResponse> PostAsync(HttpClient client, object body)
    {
        var response = await client.PostAsJsonAsync("/api/Workouts", body);
        response.IsSuccessStatusCode.Should().BeTrue(await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<LoggedResponse>())!;
    }

    private sealed record IdResponse(Guid Id);
    private sealed record RecordResponse(Guid ExerciseId, string ExerciseName, string Measure, decimal Value, decimal? PreviousBest);
    private sealed record LoggedResponse(Guid Id, List<RecordResponse> PersonalRecords);
    private sealed record WorkoutResponse(Guid Id, int? DurationMinutes);
    private sealed record StatsResponse(decimal AverageSessionMinutes, int PersonalRecordCount);
    private sealed record PlannedSet(int SetNumber, int? TargetReps, decimal? WeightKg, int? TargetSeconds);
    private sealed record NextExercise(Guid ExerciseId, string TargetType, string Tracking, List<PlannedSet> Sets);
    private sealed record NextSessionResponse(List<NextExercise> Exercises);
    private sealed record LoggedSet(int? Reps, decimal? WeightKg, int? DurationSeconds);
    private sealed record LoggedExercise(string ExerciseName, string Tracking, List<LoggedSet> Sets);
    private sealed record LoggedWorkout(Guid? TemplateId, int CompletedSets, List<LoggedExercise> Exercises);
    private sealed record HistoryResponse(List<LoggedWorkout> Items);
    private sealed record ExerciseResponse(Guid Id, string Name, string Category, string? Equipment, string Tracking);
    private sealed record ExercisesResponse(List<ExerciseResponse> Items);
}
