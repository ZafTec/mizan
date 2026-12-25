using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Mizan.Domain.Entities;
using Mizan.Infrastructure.Data;
using Mizan.Infrastructure.Migrations;
using Xunit;

namespace Mizan.Tests.Integration;

/// <summary>One measurement a day, one shared exercise a name and one shared food for each real food, and what the migration does with the copies.</summary>
[Collection("ApiIntegration")]
public sealed class OneOfEachStoryTests
{
    private readonly ApiTestFixture _fixture;
    private readonly PlanningWorld _world;

    public OneOfEachStoryTests(ApiTestFixture fixture)
    {
        _fixture = fixture;
        _world = new PlanningWorld(fixture);
    }

    /// <summary>#198: writes that arrive together leave one row for the day, with every value.</summary>
    [Fact]
    public async Task MeasurementsAndCheckInsSentTogether_LeaveOneRowForTheDay()
    {
        await _fixture.ResetDatabaseAsync();
        var (user, client) = await _world.PersonAsync("quick");
        (await client.PostAsJsonAsync("/api/Goals", new { goalType = "maintenance", targetCalories = 2000 })).EnsureSuccessStatusCode();
        var today = DateTime.UtcNow.Date;

        var writes = await Task.WhenAll(
            client.PostAsJsonAsync("/api/BodyMeasurements", new { date = today, weightKg = 80m }),
            client.PostAsJsonAsync("/api/BodyMeasurements", new { date = today, waistCm = 90m }),
            client.PostAsJsonAsync("/api/BodyMeasurements", new { date = today, hipsCm = 100m }),
            client.PostAsJsonAsync("/api/BodyMeasurements", new { date = today, chestCm = 105m }));
        writes.Should().OnlyContain(r => r.IsSuccessStatusCode);
        var checkIns = await Task.WhenAll(Enumerable.Range(0, 4).Select(i =>
            client.PostAsJsonAsync("/api/Goals/progress", new { actualCalories = 1800 + i, date = DateOnly.FromDateTime(today) })));
        checkIns.Should().OnlyContain(r => r.IsSuccessStatusCode);

        var day = await _world.DbAsync(db => db.BodyMeasurements.AsNoTracking().SingleAsync(m => m.UserId == user));
        day.Should().Match<BodyMeasurement>(m => m.WeightKg == 80 && m.WaistCm == 90 && m.HipsCm == 100 && m.ChestCm == 105);
        (await _world.DbAsync(db => db.GoalProgress.CountAsync(p => p.UserId == user))).Should().Be(1);
    }

    /// <summary>#198: the newest row of a day stays, takes what only an older one had, and the rest leave tombstones.</summary>
    [Fact]
    public async Task TheMigration_MergesTheMeasurementsOfADay()
    {
        await _fixture.ResetDatabaseAsync();
        var (user, _) = await _world.PersonAsync("twice");
        var day = new DateOnly(2026, 11, 2);
        var (older, newer, other) = (Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        await WithoutIndexAsync("ux_body_measurements_user_date", async db =>
        {
            db.BodyMeasurements.AddRange(
                new BodyMeasurement { Id = older, UserId = user, MeasurementDate = day, WeightKg = 82, WaistCm = 91, CreatedAt = DateTime.UtcNow.AddHours(-2) },
                new BodyMeasurement { Id = newer, UserId = user, MeasurementDate = day, WeightKg = 81, CreatedAt = DateTime.UtcNow.AddHours(-1) },
                new BodyMeasurement { Id = other, UserId = user, MeasurementDate = day.AddDays(1), WeightKg = 80, CreatedAt = DateTime.UtcNow });
            await db.SaveChangesAsync();
            await db.Database.ExecuteSqlRawAsync(OneOfEachMotion.MeasurementsSql);
        }, "CREATE UNIQUE INDEX ux_body_measurements_user_date ON body_measurements (user_id, measurement_date)");

        var rows = await _world.DbAsync(db => db.BodyMeasurements.AsNoTracking().Where(m => m.UserId == user).OrderBy(m => m.MeasurementDate).ToListAsync());
        rows.Select(m => m.Id).Should().Equal(newer, other);
        rows[0].Should().Match<BodyMeasurement>(m => m.WeightKg == 81 && m.WaistCm == 91);
        (await _world.DbAsync(db => db.DeletedRecords.AsNoTracking().SingleAsync(d => d.UserId == user))).EntityId.Should().Be(older);
    }

    /// <summary>#189: sets logged on the copy count on the library's exercise, and nobody can make a second shared one of the name.</summary>
    [Fact]
    public async Task ASharedExerciseName_IsUsedOnce()
    {
        await _fixture.ResetDatabaseAsync();
        var (user, client) = await _world.PersonAsync("lifter");
        var copy = Guid.NewGuid();
        await WithoutIndexAsync("ux_exercises_shared_name", async db =>
        {
            db.Exercises.Add(new Exercise { Id = copy, Name = "bench press", Category = "Strength", IsApproved = true, CreatedAt = DateTime.UtcNow });
            var workout = new Workout { Id = Guid.NewGuid(), UserId = user, WorkoutDate = new DateOnly(2026, 11, 2), CreatedAt = DateTime.UtcNow };
            workout.Exercises.Add(new WorkoutExercise { Id = Guid.NewGuid(), WorkoutId = workout.Id, ExerciseId = copy });
            db.Workouts.Add(workout);
            await db.SaveChangesAsync();
            await db.Database.ExecuteSqlRawAsync(OneOfEachMotion.ExercisesSql);
        }, OneOfEachMotion.ExerciseNameIndexSql);

        var bench = await _world.DbAsync(db => db.Exercises.AsNoTracking().SingleAsync(e => e.Name.ToLower() == "bench press"));
        bench.Id.Should().NotBe(copy);
        (await _world.DbAsync(db => db.WorkoutExercises.AsNoTracking().SingleAsync(e => e.Workout.UserId == user))).ExerciseId.Should().Be(bench.Id);

        // A person may name their own the same; making it shared is refused.
        var (_, admin) = await _world.PersonAsync("admin", role: "admin");
        var made = await (await admin.PostAsJsonAsync("/api/Exercises", new { name = "BENCH PRESS", category = "Strength" })).Content.ReadFromJsonAsync<JsonElement>();
        var promoted = await admin.PostAsync($"/api/Exercises/{made.GetProperty("id").GetGuid()}/promote", null);
        promoted.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await promoted.Content.ReadAsStringAsync()).Should().Contain("already has an exercise called BENCH PRESS");
    }

    /// <summary>
    /// #188 and #358: a raw twin is merged into the food that has the price, and a food named dry with cooked values goes
    /// to the cooked food or the dry one, by what each recipe line says.
    /// </summary>
    [Fact]
    public async Task TheMigration_MergesTheCopiesOfAFood_AndPutsCookedValuesUnderACookedName()
    {
        await _fixture.ResetDatabaseAsync();
        var (user, client) = await _world.PersonAsync("cook");
        var (_, admin) = await _world.PersonAsync("admin", role: "admin");
        (await admin.PostAsync("/api/admin/prices/import-starter-foods", null)).EnsureSuccessStatusCode();
        var tilapia = await SharedAsync("Tilapia");
        var chickpeas = await SharedAsync("Chickpeas");
        (await admin.PostAsJsonAsync("/api/admin/prices/prices", new { foodId = tilapia.Id, regionCode = "ET-AA", price = 450, quantity = 1, unit = "kg", confidence = "Observed" })).EnsureSuccessStatusCode();
        var oldTilapia = await _world.FoodAsync("Tilapia (raw)", 96, 20, 0, 1.7m);
        var wrongChickpeas = await _world.FoodAsync("Chickpeas (dry)", 164, 8.9m, 27, 2.6m);
        var wrongBeans = await _world.FoodAsync("Kidney beans (dry)", 127, 8.7m, 23, 0.5m);
        var corrected = await _world.FoodAsync("Lentils (dry)", 352, 24.6m, 63.4m, 1.1m);
        var recipe = await _world.RecipeAsync(user, "Fish and beans", 2, false,
            (oldTilapia, 300, "g", "300 g tilapia"),
            (wrongChickpeas, 100, "g", "100 g dried chickpeas"),
            (wrongChickpeas, 240, "g", "1 can chickpeas, drained"),
            (wrongBeans, 200, "g", "200 g cooked kidney beans"),
            (corrected, 50, "g", "50 g lentils"));

        for (var run = 0; run < 2; run++)
            await _world.DbAsync(db => db.Database.ExecuteSqlRawAsync(OneOfEachMotion.FoodsSql));
        await _world.DbAsync(db => SlugBackfill.FillAsync(db));

        var lines = await _world.DbAsync(db => db.RecipeIngredients.AsNoTracking().Include(i => i.Food)
            .Where(i => i.RecipeId == recipe.Id).OrderBy(i => i.SortOrder).ToListAsync());
        lines.Select(l => l.Food!.Name).Should().Equal("Tilapia", "Chickpeas", "Chickpeas (cooked)", "Kidney beans (cooked)", "Lentils (dry)");
        lines.Select(l => l.Food!.Slug).Should().OnlyContain(slug => slug != string.Empty);
        lines[0].FoodId.Should().Be(tilapia.Id);
        lines[1].FoodId.Should().Be(chickpeas.Id);
        lines[2].Food!.CaloriesPer100g.Should().Be(164);
        (await SharedAsync("Kidney beans")).CaloriesPer100g.Should().Be(333);
        (await _world.DbAsync(db => db.Foods.AnyAsync(f => f.Id == oldTilapia.Id))).Should().BeFalse();

        // The starter foods come in once: "Tilapia (raw)" stands for Tilapia where only it exists.
        var priced = await client.PostAsJsonAsync("/api/tools/find_food/call", new { surface = "mcp", arguments = new { foodId = lines[0].FoodId, includePrice = true } });
        (await priced.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("text").GetString().Should().Contain("Price in ET-AA: ETB 450.00 a kg (observed)");
    }

    /// <summary>#188: the import does not add a second food beside one that is the same but for the word raw.</summary>
    [Fact]
    public async Task TheStarterImport_LeavesOutAFoodTheCatalogueHasAsRaw()
    {
        await _fixture.ResetDatabaseAsync();
        var (_, admin) = await _world.PersonAsync("admin", role: "admin");
        await _world.FoodAsync("Tilapia (raw)", 96, 20, 0, 1.7m);
        await _world.FoodAsync("Chicken breast (cooked)", 165, 31, 0, 3.6m);

        (await admin.PostAsync("/api/admin/prices/import-starter-foods", null)).EnsureSuccessStatusCode();

        var names = await _world.DbAsync(db => db.Foods.AsNoTracking().Where(f => f.UserId == null).Select(f => f.Name).ToListAsync());
        names.Should().Contain(["Chicken breast", "Black beans"]).And.NotContain("Tilapia");
    }

    private Task<Food> SharedAsync(string name) =>
        _world.DbAsync(db => db.Foods.AsNoTracking().SingleAsync(f => f.UserId == null && f.Name == name));

    /// <summary>Puts the table back to how it was before the index, runs the work, and makes the index again: it fails when copies are left.</summary>
    private Task WithoutIndexAsync(string index, Func<MizanDbContext, Task> work, string createSql) => _world.DbAsync(async db =>
    {
#pragma warning disable EF1002, EF1003
        await db.Database.ExecuteSqlRawAsync("DROP INDEX IF EXISTS " + index);
        await work(db);
        return await db.Database.ExecuteSqlRawAsync(createSql);
#pragma warning restore EF1002, EF1003
    });
}
