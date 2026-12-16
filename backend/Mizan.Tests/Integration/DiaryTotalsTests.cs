using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Mizan.Application.Queries;
using Mizan.Contracts.Meals;
using Xunit;

namespace Mizan.Tests.Integration;

/// <summary>
/// The diary and the meal form show numbers the server computed. The browser adds and multiplies
/// nothing (CLAUDE.md), so the subtotals and the form's running total come from the API.
/// </summary>
[Collection("ApiIntegration")]
public class DiaryTotalsTests
{
    private readonly ApiTestFixture _fixture;
    private readonly PlanningWorld _world;

    public DiaryTotalsTests(ApiTestFixture fixture)
    {
        _fixture = fixture;
        _world = new PlanningWorld(fixture);
    }

    [Fact]
    public async Task TheDiaryAddsUpEachMealAndEachLoggedRecipe_SoNoScreenDoes()
    {
        await _fixture.ResetDatabaseAsync();
        var (me, client) = await _world.PersonAsync("diary");
        var rice = await _world.FoodAsync("Rice", 130, 2.7m, 28, 0.3m);
        var chicken = await _world.FoodAsync("Chicken", 165, 31, 0, 3.6m);
        var chickenRice = await _world.RecipeAsync(me, "Chicken rice", 2, false, (rice, 200, "g", null), (chicken, 300, "g", null));
        var today = DateOnly.FromDateTime(DateTime.UtcNow).ToString("yyyy-MM-dd");

        (await client.PostAsJsonAsync("/api/Nutrition/log", new { recipeId = chickenRice.Id, entryDate = today, mealType = "LUNCH", servings = 1 }))
            .EnsureSuccessStatusCode();
        (await client.PostAsJsonAsync("/api/Meals", new { name = "Tea", entryDate = today, mealType = "lunch", servings = 1, calories = 30, proteinGrams = 1 }))
            .EnsureSuccessStatusCode();
        (await client.PostAsJsonAsync("/api/Meals", new { name = "Soup", entryDate = today, mealType = "DINNER", servings = 1, calories = 210.4 }))
            .EnsureSuccessStatusCode();

        var diary = (await client.GetFromJsonAsync<FoodDiaryResult>($"/api/Meals?date={today}"))!;

        // One serving is half of 200 g rice and 300 g chicken: 130 + 247.5 kcal, logged as one recipe group.
        diary.Groups.Should().ContainSingle().Which.Totals.Calories.Should().Be(377.5m);
        diary.Meals.Select(m => (m.MealType, m.Totals.Calories)).Should().Equal(("LUNCH", 407.5m), ("DINNER", 210.4m));
        diary.Meals[0].Totals.Protein.Should().Be(50.2m, "2.7 + 46.5 from the recipe and 1 from the tea");
    }

    [Fact]
    public async Task ADayWithAnEntryOfUnknownFiber_SaysItsFiberTotalIsNotComplete()
    {
        await _fixture.ResetDatabaseAsync();
        var (_, client) = await _world.PersonAsync("fiber");
        var today = DateOnly.FromDateTime(DateTime.UtcNow).ToString("yyyy-MM-dd");
        (await client.PostAsJsonAsync("/api/Meals", new { name = "Lentils", entryDate = today, mealType = "LUNCH", servings = 1, calories = 230, fiberGrams = 15.6 }))
            .EnsureSuccessStatusCode();
        (await client.PostAsJsonAsync("/api/Meals", new { name = "Mystery stew", entryDate = today, mealType = "LUNCH", servings = 1, calories = 300 }))
            .EnsureSuccessStatusCode();

        var diary = (await client.GetFromJsonAsync<FoodDiaryResult>($"/api/Meals?date={today}"))!;

        diary.Totals.Fiber.Should().Be(15.6m);
        diary.Totals.EntriesWithoutFiber.Should().Be(1);
        diary.Meals.Single().Totals.EntriesWithoutFiber.Should().Be(1);
    }

    [Fact]
    public async Task TheMealFormPreview_ComesToWhatLoggingStores()
    {
        await _fixture.ResetDatabaseAsync();
        var (me, client) = await _world.PersonAsync("preview");
        var (someoneElse, _) = await _world.PersonAsync("other");
        var rice = await _world.FoodAsync("Rice", 130, 2.7m, 28, 0.3m);
        var chicken = await _world.FoodAsync("Chicken", 165, 31, 0, 3.6m);
        var chickenRice = await _world.RecipeAsync(me, "Chicken rice", 2, false, (rice, 200, "g", null), (chicken, 300, "g", null));
        var secret = await _world.RecipeAsync(someoneElse, "Secret stew", 1, false, (rice, 100, "g", null));
        var estimate = new NutritionPer100g { Calories = 165.33m, ProteinGrams = 31, CarbsGrams = 0.1m, FatGrams = 3.6m };

        var response = await client.PostAsJsonAsync("/api/Meals/preview", new MealPreviewRequest
        {
            Lines =
            [
                new MealPreviewLine { Key = "rice", FoodId = rice.Id, Grams = 150 },
                new MealPreviewLine { Key = "bowl", RecipeId = chickenRice.Id, Servings = 1.5m },
                new MealPreviewLine { Key = "photo", Per100g = estimate, Grams = 180 },
                new MealPreviewLine { Key = "tea", Calories = 30, ProteinGrams = 1 },
                new MealPreviewLine { Key = "secret", RecipeId = secret.Id, Servings = 1 },
            ],
        });

        response.StatusCode.Should().Be(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        var preview = (await response.Content.ReadFromJsonAsync<MealPreviewResult>())!;
        preview.Lines.Select(l => (l.Key, l.Calories)).Should().Equal(
            ("rice", 195m), ("bowl", 566.25m), ("photo", 297.59m), ("tea", 30m), ("secret", (decimal?)null));
        preview.Calories.Should().Be(1088.8m, "195 + 566.25 + 297.59 + 30, rounded to a tenth");
        preview.Complete.Should().BeFalse("another person's private recipe previews as unknown");

        // Logging the estimate stores exactly what the preview showed for it.
        (await client.PostAsJsonAsync("/api/Meals", new
        {
            name = "Grilled chicken",
            mealType = "LUNCH",
            servings = 1,
            amountGrams = 180,
            per100g = estimate,
        })).EnsureSuccessStatusCode();
        (await _world.DbAsync(db => db.FoodDiaryEntries.Where(e => e.UserId == me).Select(e => e.Calories).SingleAsync()))
            .Should().Be(297.59m);

        // The form sends the grams typed for a food; the server turns them into servings and stores the preview's figure.
        var byWeight = await client.PostAsJsonAsync("/api/Nutrition/log", new LogFoodRequest { FoodId = rice.Id, MealType = "LUNCH", AmountGrams = 150 });
        byWeight.StatusCode.Should().Be(HttpStatusCode.OK, await byWeight.Content.ReadAsStringAsync());
        (await _world.DbAsync(db => db.FoodDiaryEntries.Where(e => e.UserId == me && e.FoodId == rice.Id).SingleAsync()))
            .Should().Match<Mizan.Domain.Entities.FoodDiaryEntry>(e => e.AmountGrams == 150 && e.Servings == 1.5m && e.Calories == 195m);
        (await client.PostAsJsonAsync("/api/Nutrition/log", new LogFoodRequest { RecipeId = chickenRice.Id, MealType = "LUNCH", AmountGrams = 300 }))
            .StatusCode.Should().Be(HttpStatusCode.BadRequest, "a recipe is logged by servings");
    }

    [Fact]
    public async Task A_person_deletes_a_logged_recipe_and_every_row_of_it_goes_while_the_rest_of_the_day_stays()
    {
        await _fixture.ResetDatabaseAsync();
        var (me, client) = await _world.PersonAsync("group-delete");
        var (_, stranger) = await _world.PersonAsync("group-stranger");
        var rice = await _world.FoodAsync("Rice", 130, 2.7m, 28, 0.3m);
        var chicken = await _world.FoodAsync("Chicken", 165, 31, 0, 3.6m);
        var chickenRice = await _world.RecipeAsync(me, "Chicken rice", 2, false, (rice, 200, "g", null), (chicken, 300, "g", null));
        var today = DateOnly.FromDateTime(DateTime.UtcNow).ToString("yyyy-MM-dd");

        (await client.PostAsJsonAsync("/api/Nutrition/log", new { recipeId = chickenRice.Id, entryDate = today, mealType = "LUNCH", servings = 1 }))
            .EnsureSuccessStatusCode();
        (await client.PostAsJsonAsync("/api/Meals", new { name = "Tea", entryDate = today, mealType = "LUNCH", servings = 1, calories = 30 }))
            .EnsureSuccessStatusCode();
        var before = (await client.GetFromJsonAsync<FoodDiaryResult>($"/api/Meals?date={today}"))!;
        var groupId = before.Groups.Single().GroupId;
        before.Entries.Count(e => e.GroupId == groupId).Should().Be(2);

        (await stranger.DeleteAsync($"/api/Meals/groups/{groupId}")).StatusCode
            .Should().Be(HttpStatusCode.NotFound, "another person's recipe group is not theirs to delete");

        var response = await client.DeleteAsync($"/api/Meals/groups/{groupId}");
        response.StatusCode.Should().Be(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        (await response.Content.ReadFromJsonAsync<Mizan.Application.Commands.DeleteDiaryGroupResult>())!
            .Should().Be(new Mizan.Application.Commands.DeleteDiaryGroupResult(2, "Chicken rice"));

        var after = (await client.GetFromJsonAsync<FoodDiaryResult>($"/api/Meals?date={today}"))!;
        after.Entries.Select(e => e.Name).Should().Equal("Tea");
        after.Groups.Should().BeEmpty();
        after.Totals.Calories.Should().Be(30m, "the totals are read again after the delete");
        (await client.DeleteAsync($"/api/Meals/groups/{groupId}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }
}
