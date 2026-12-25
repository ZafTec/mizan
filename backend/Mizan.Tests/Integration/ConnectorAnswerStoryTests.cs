using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Mizan.Contracts.Planning;
using Mizan.Domain.Entities;
using Mizan.Domain.Planning;
using Xunit;
using static Mizan.Tests.Integration.PlanningWorld;

namespace Mizan.Tests.Integration;

/// <summary>What a connected app reads back: a change that keeps what it was not told, and an answer that says what happened.</summary>
[Collection("ApiIntegration")]
public sealed class ConnectorAnswerStoryTests
{
    private readonly ApiTestFixture _fixture;
    private readonly PlanningWorld _world;

    public ConnectorAnswerStoryTests(ApiTestFixture fixture)
    {
        _fixture = fixture;
        _world = new PlanningWorld(fixture);
    }

    /// <summary>#184: a rename changes the name and nothing else; an empty text clears a field.</summary>
    [Fact]
    public async Task RenamingAnExercise_KeepsTheRestOfIt()
    {
        await _fixture.ResetDatabaseAsync();
        var (_, client) = await _world.PersonAsync("lifter");
        var made = await DoAsync(client, "save_workout_template", new { kind = "exercise", name = "Rope pull", category = "Cardio", muscleGroup = "Back", equipment = "Rope", description = "Pull hard." });
        var exerciseId = made.GetProperty("data").GetProperty("id").GetGuid();

        await DoAsync(client, "save_workout_template", new { kind = "exercise", exerciseId, name = "Battle rope" });
        (await ExerciseAsync(exerciseId)).Should().Match<Exercise>(e =>
            e.Name == "Battle rope" && e.Category == "Cardio" && e.MuscleGroup == "Back" && e.Equipment == "Rope" && e.Description == "Pull hard.");

        (await client.PutAsJsonAsync($"/api/Exercises/{exerciseId}", new { id = exerciseId, description = "" })).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await ExerciseAsync(exerciseId)).Should().Match<Exercise>(e => e.Name == "Battle rope" && e.Description == null);
    }

    /// <summary>#185: every delete says deleted, which kind and which id, and one that found nothing is an error.</summary>
    [Fact]
    public async Task EveryDelete_AnswersWithTheSameReceipt()
    {
        await _fixture.ResetDatabaseAsync();
        var (user, client) = await _world.PersonAsync("tidy");
        var food = await _world.FoodAsync("Teff", 367, 13, 73, 2.4m);
        await DoAsync(client, "log_body", new { weightKg = 80 });
        var planId = await CreatePlanAsync(client, new CreateMealPlanRequest { Name = "Week", StartDate = DateOnly.FromDateTime(DateTime.UtcNow), DurationDays = 1, Entries = [FoodEntry(food.Id, 100, 0)] });
        var entryId = Entries((await PlanAsync(client, planId)).Days[0]).Single().Id;
        var measurementId = (await _world.DbAsync(db => db.BodyMeasurements.SingleAsync(m => m.UserId == user))).Id;
        await DoAsync(client, "log_food", new { items = new[] { new { foodId = food.Id, amountGrams = 100 } } });
        var logged = (await _world.DbAsync(db => db.FoodDiaryEntries.SingleAsync(e => e.UserId == user))).Id;

        foreach (var (kind, arguments) in new (string, object)[]
        {
            ("measurement", new { kind = "measurement", id = measurementId }),
            ("plan_entry", new { kind = "plan_entry", planId, id = entryId }),
            ("diary_entry", new { kind = "diary_entry", id = logged }),
        })
        {
            var data = (await DoAsync(client, "delete", arguments)).GetProperty("data");
            data.GetProperty("deleted").GetBoolean().Should().BeTrue(kind);
            data.GetProperty("kind").GetString().Should().Be(kind);
            data.GetProperty("id").GetGuid().Should().NotBeEmpty();
        }

        var again = await CallAsync(client, "delete", new { kind = "measurement", id = measurementId });
        again.GetProperty("isError").GetBoolean().Should().BeTrue(again.ToString());

        var preview = await DoAsync(client, "delete", new { kind = "meal_plan", id = planId });
        var token = preview.GetProperty("confirmation").GetProperty("token").GetString();
        var confirmed = (await DoAsync(client, "delete", new { kind = "confirm", token })).GetProperty("data");
        confirmed.GetProperty("deleted").GetBoolean().Should().BeTrue();
        confirmed.GetProperty("kind").GetString().Should().Be("meal_plan");
    }

    /// <summary>#190: a slip is refused with the value and the range, wherever it is written.</summary>
    [Fact]
    public async Task AnImpossibleMeasurement_IsRefusedWithItsRange()
    {
        await _fixture.ResetDatabaseAsync();
        var (user, client) = await _world.PersonAsync("slip");

        var refused = await CallAsync(client, "log_body", new { waistCm = 1 });
        refused.GetProperty("isError").GetBoolean().Should().BeTrue();
        refused.GetProperty("text").GetString().Should().Contain("Waist 1 cm is not possible. Enter 30 to 300 cm.");
        (await _world.DbAsync(db => db.BodyMeasurements.AnyAsync(m => m.UserId == user))).Should().BeFalse();
    }

    /// <summary>#192: the household the list marks active is the one it names, also before the person ever picked one.</summary>
    [Fact]
    public async Task TheActiveHousehold_IsTheSameInTheListAndInItsMark()
    {
        await _fixture.ResetDatabaseAsync();
        var (user, client) = await _world.PersonAsync("member");
        await _world.HouseholdAsync(user);

        var households = await client.GetFromJsonAsync<JsonElement>("/api/Households/mine");
        var active = households.GetProperty("activeHouseholdId").GetGuid();
        households.GetProperty("households").EnumerateArray().Should().ContainSingle(h => h.GetProperty("isActive").GetBoolean())
            .Which.GetProperty("id").GetGuid().Should().Be(active);
    }

    /// <summary>#194: an exercise nobody has a weight for says so; one the last session skipped takes it from an earlier one.</summary>
    [Fact]
    public async Task TheNextSession_NeverMakesUpAWeight()
    {
        await _fixture.ResetDatabaseAsync();
        var (_, client) = await _world.PersonAsync("planner");
        var ids = await _world.DbAsync(db => db.Exercises.Where(e => !e.IsCustom).ToDictionaryAsync(e => e.Name, e => e.Id));
        object Planned(string name, decimal? target = null) => new { exerciseId = ids[name], sets = 2, repsPerSet = 5, targetWeightKg = target, progressionType = "None", progressionStrategy = "all", targetType = "Reps" };
        object Done(string name, decimal kg) => new { exerciseId = ids[name], sets = new[] { new { reps = 5, weightKg = kg, completed = true }, new { reps = 5, weightKg = kg, completed = true } } };
        var saved = await client.PostAsJsonAsync("/api/WorkoutTemplates", new
        {
            name = "Day 1",
            exercises = new[] { Planned("Bench Press"), Planned("Barbell Row"), Planned("Barbell Curl", 20), Planned("Back Squat") },
        });
        var templateId = (await saved.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        foreach (var (day, exercises) in new[] { (3, new[] { Done("Bench Press", 60), Done("Barbell Row", 50) }), (1, [Done("Bench Press", 62.5m)]) })
            (await client.PostAsJsonAsync("/api/Workouts", new { workoutDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-day)), templateId, exercises })).EnsureSuccessStatusCode();

        var session = (await DoAsync(client, "get_training", new { view = "next_session", templateId })).GetProperty("data");

        session.GetProperty("exercises").EnumerateArray().Select(e => (
                Source: e.GetProperty("weightSource").GetString(),
                Weight: e.GetProperty("sets")[0].TryGetProperty("weightKg", out var kg) && kg.ValueKind == JsonValueKind.Number ? kg.GetDecimal() : (decimal?)null))
            .Should().Equal(("last_session", 62.5m), ("earlier_session", 50m), ("template_target", 20m), ("none", null));
        session.GetProperty("weightNote").GetString().Should().StartWith("No weight is known yet for Back Squat.");
    }

    /// <summary>#186: a note is neither a rule break nor something to buy, and new words leave it a note.</summary>
    [Fact]
    public async Task ANoteInAPlan_IsNotFood()
    {
        await _fixture.ResetDatabaseAsync();
        var (_, client) = await _world.PersonAsync("noter");
        var food = await _world.FoodAsync("Teff", 367, 13, 73, 2.4m);
        var planId = await CreatePlanAsync(client, new CreateMealPlanRequest { Name = "Day", StartDate = DateOnly.FromDateTime(DateTime.UtcNow), DurationDays = 1, Entries = [FoodEntry(food.Id, 100, 0)] });
        var added = await DoAsync(client, "edit_meal_plan", new { planId, changes = new[] { new { action = "add_entry", dayIndex = 0, slot = "SNACK", text = "Drink 3 L of water", isNote = true } } });
        added.GetProperty("text").GetString().Should().NotContain("failed");

        var plan = await PlanAsync(client, planId);
        plan.Violations.Should().BeEmpty();
        var note = Entries(plan.Days[0]).Single(e => e.Kind == "Note");
        await DoAsync(client, "edit_meal_plan", new { planId, changes = new[] { new { action = "update_entry", entryId = note.Id, text = "Drink 2 L of water" } } });
        Entries((await PlanAsync(client, planId)).Days[0]).Should().ContainSingle(e => e.Kind == "Note" && e.Text == "Drink 2 L of water");

        var made = await DoAsync(client, "update_shopping_list", new { action = "from_plan", planId });
        made.GetProperty("text").GetString().Should().Contain("with 1 item(s), 0 to review");
        (await client.PostAsJsonAsync($"/api/MealPlans/{planId}/entries/{note.Id}/log", new { date = DateOnly.FromDateTime(DateTime.UtcNow) }))
            .StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    /// <summary>#187: a food used in a prep session and outside it has two lines, and the answer says which is which.</summary>
    [Fact]
    public async Task AShoppingList_IsReadUnderItsPrepSessions()
    {
        await _fixture.ResetDatabaseAsync();
        var (_, client) = await _world.PersonAsync("shopper");
        var broccoli = await _world.FoodAsync("Broccoli", 34, 2.8m, 7, 0.4m);
        var planId = await CreatePlanAsync(client, new CreateMealPlanRequest
        {
            Name = "Keto",
            StartDate = DateOnly.FromDateTime(DateTime.UtcNow),
            DurationDays = 2,
            PrepSessions = [new PrepSessionRequest { DayIndex = 0, Title = "Sunday batch" }],
            Entries = [FoodEntry(broccoli.Id, 450, 0) with { PrepSessionIndex = 0 }, FoodEntry(broccoli.Id, 450, 1)],
        });
        var listId = (await DoAsync(client, "update_shopping_list", new { action = "from_plan", planId })).GetProperty("data").GetProperty("listId").GetGuid();

        var text = (await DoAsync(client, "get_shopping_list", new { view = "list", listId })).GetProperty("text").GetString()!;
        text.Split('\n').Skip(1).Select(line => line.Contains("Broccoli") ? "Broccoli" : line)
            .Should().Equal("For \"Sunday batch\":", "Broccoli", "For the rest of the plan:", "Broccoli");
    }

    /// <summary>#188: a food with no price says why, on the food's page and to a connected app.</summary>
    [Fact]
    public async Task AFoodWithNoPrice_SaysWhy()
    {
        await _fixture.ResetDatabaseAsync();
        var (_, client) = await _world.PersonAsync("buyer");
        var food = await _world.FoodAsync("Dragon fruit", 60, 1, 13, 0);

        (await DoAsync(client, "find_food", new { foodId = food.Id, includePrice = true })).GetProperty("text").GetString()
            .Should().Contain("No price for this region yet.");
        var quote = await client.GetFromJsonAsync<JsonElement>($"/api/Foods/{food.Id}/price");
        quote.GetProperty("priced").GetBoolean().Should().BeFalse();
        quote.GetProperty("unpricedReason").GetString().Should().Be("No price for this region yet.");
    }

    private Task<Exercise> ExerciseAsync(Guid id) => _world.DbAsync(db => db.Exercises.AsNoTracking().SingleAsync(e => e.Id == id));

    private static async Task<JsonElement> DoAsync(HttpClient client, string tool, object arguments)
    {
        var result = await CallAsync(client, tool, arguments);
        result.GetProperty("isError").GetBoolean().Should().BeFalse(result.ToString());
        return result;
    }

    private static async Task<JsonElement> CallAsync(HttpClient client, string tool, object arguments)
    {
        var response = await client.PostAsJsonAsync($"/api/tools/{tool}/call", new { surface = "mcp", arguments });
        response.StatusCode.Should().Be(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }
}
