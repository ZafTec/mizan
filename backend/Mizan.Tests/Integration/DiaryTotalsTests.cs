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
    public async Task The_logging_sheet_shows_what_is_left_today_and_the_meals_balance_from_the_server()
    {
        await _fixture.ResetDatabaseAsync();
        var (_, client) = await _world.PersonAsync("sheet-day");
        var chicken = await _world.FoodAsync("Chicken", 165, 31, 0, 3.6m);
        var rice = await _world.FoodAsync("Rice", 130, 2.7m, 28, 0.3m);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        (await client.PostAsJsonAsync("/api/Goals", new { GoalType = "general", TargetCalories = 2200, TargetProteinGrams = 160, TargetCarbsGrams = 250 }))
            .StatusCode.Should().Be(HttpStatusCode.Created);
        (await client.PostAsJsonAsync("/api/Meals", new { name = "Breakfast", entryDate = today, mealType = "BREAKFAST", servings = 1, calories = 1240, proteinGrams = 96, carbsGrams = 110, fatGrams = 42 }))
            .EnsureSuccessStatusCode();

        // An empty meal still says what the day holds and what is left of it.
        var empty = await client.PostAsJsonAsync("/api/Meals/preview", new MealPreviewRequest { Date = today });
        empty.StatusCode.Should().Be(HttpStatusCode.OK, await empty.Content.ReadAsStringAsync());
        var day = (await empty.Content.ReadFromJsonAsync<MealPreviewResult>())!;
        day.Balance.Should().BeNull("nothing is in the meal yet");
        day.Day!.Eaten.Should().Be(new MacroFigures(1240m, 96m, 110m, 42m));
        day.Day.Targets.Should().Be(new MacroFigures(2200m, 160m, 250m, null), "no fat target was set");
        day.Day.LeftNow.Should().Be(new MacroFigures(960m, 64m, 140m, null));

        var meal = (await (await client.PostAsJsonAsync("/api/Meals/preview", new MealPreviewRequest
        {
            Date = today,
            Lines =
            [
                new MealPreviewLine { Key = "chicken", FoodId = chicken.Id, Grams = 200 },
                new MealPreviewLine { Key = "rice", FoodId = rice.Id, Grams = 150 },
            ],
        })).Content.ReadFromJsonAsync<MealPreviewResult>())!;

        // 200 g chicken: 330 kcal, 62 g protein, 7.2 g fat. 150 g rice: 195 kcal, 4.05 g protein, 42 g carbs, 0.45 g fat.
        meal.Lines.Select(l => (l.Key, l.ProteinShare)).Should().Equal(("chicken", 94), ("rice", 6));
        (meal.ProteinGrams, meal.CarbsGrams, meal.FatGrams).Should().Be((66m, 42m, 7.6m), "each total is rounded to a tenth, half to even");
        meal.Balance.Should().Be(new MacroEnergyShares(53, 33, 14), "264, 168 and 68.4 kcal of 500.4");
        meal.Day!.LeftAfterMeal.Should().Be(new MacroFigures(435m, -2m, 98m, null), "protein goes 2 g over");
        meal.Day.LeftNow.Should().Be(day.Day.LeftNow, "the day before the meal does not move");
    }

    [Fact]
    public async Task The_logging_sheet_offers_the_persons_usual_lunch_and_what_they_pair_with_it()
    {
        await _fixture.ResetDatabaseAsync();
        var (me, client) = await _world.PersonAsync("sheet-quick");
        var (_, stranger) = await _world.PersonAsync("sheet-stranger");
        var yogurt = await _world.FoodAsync("Greek yogurt", 97, 10, 3.6m, 5);
        var chicken = await _world.FoodAsync("Chicken", 165, 31, 0, 3.6m);
        var rice = await _world.FoodAsync("Rice", 130, 2.7m, 28, 0.3m);
        var bowl = await _world.RecipeAsync(me, "Chicken rice", 2, false, (rice, 200, "g", null), (chicken, 300, "g", null));
        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        async Task Log(object body) =>
            (await client.PostAsJsonAsync("/api/Nutrition/log", body)).StatusCode.Should().Be(HttpStatusCode.OK);
        await Log(new { foodId = yogurt.Id, entryDate = today.AddDays(-2), mealType = "LUNCH", amountGrams = 150 });
        await Log(new { foodId = chicken.Id, entryDate = today.AddDays(-2), mealType = "LUNCH", amountGrams = 200 });
        await Log(new { foodId = yogurt.Id, entryDate = today.AddDays(-1), mealType = "LUNCH", amountGrams = 170 });
        await Log(new { recipeId = bowl.Id, entryDate = today.AddDays(-1), mealType = "LUNCH", servings = 1.5 });
        await Log(new { foodId = rice.Id, entryDate = today.AddDays(-1), mealType = "DINNER", amountGrams = 180 });

        var response = await client.GetAsync($"/api/Meals/suggestions?mealType=lunch&date={today:yyyy-MM-dd}&foodIds={yogurt.Id}");
        response.StatusCode.Should().Be(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        var suggestions = (await response.Content.ReadFromJsonAsync<MealLogSuggestionsResult>())!;

        suggestions.MealType.Should().Be("LUNCH");
        // Yogurt twice at lunch, last at 170 g; the recipe once at 1.5 servings; chicken once; then rice from dinner.
        suggestions.Quick.Select(s => (s.Name, s.Grams, s.Servings, s.TimesLogged)).Should().Equal(
            ("Greek yogurt", 170m, (decimal?)null, 2),
            ("Chicken rice", (decimal?)null, 1.5m, 1),
            ("Chicken", 200m, (decimal?)null, 1),
            ("Rice", 180m, (decimal?)null, 1));
        suggestions.Quick[0].Calories.Should().Be(164.9m, "170 g at 97 kcal per 100 g, by today's figures");
        suggestions.Quick[1].Calories.Should().Be(566.2m, "one and a half servings of 377.5 kcal");
        suggestions.Paired.Select(s => s.Name).Should().Equal(["Chicken rice", "Chicken"], "both came with yogurt at lunch, the recipe most recently");

        // Another person's log is not theirs to see.
        (await (await stranger.GetAsync("/api/Meals/suggestions?mealType=LUNCH")).Content.ReadFromJsonAsync<MealLogSuggestionsResult>())!
            .Quick.Should().BeEmpty();
    }

    [Fact]
    public async Task A_recipe_logged_in_one_tap_can_be_undone_as_one()
    {
        await _fixture.ResetDatabaseAsync();
        var (me, client) = await _world.PersonAsync("sheet-undo");
        var rice = await _world.FoodAsync("Rice", 130, 2.7m, 28, 0.3m);
        var chicken = await _world.FoodAsync("Chicken", 165, 31, 0, 3.6m);
        var bowl = await _world.RecipeAsync(me, "Chicken rice", 2, false, (rice, 200, "g", null), (chicken, 300, "g", null));

        var logged = (await (await client.PostAsJsonAsync("/api/Nutrition/log", new { recipeId = bowl.Id, mealType = "LUNCH", servings = 1 }))
            .Content.ReadFromJsonAsync<Mizan.Application.Commands.LogFoodResult>())!;
        var food = (await (await client.PostAsJsonAsync("/api/Nutrition/log", new { foodId = rice.Id, mealType = "LUNCH", amountGrams = 100 }))
            .Content.ReadFromJsonAsync<Mizan.Application.Commands.LogFoodResult>())!;

        logged.GroupId.Should().NotBeNull();
        food.GroupId.Should().BeNull("a food is one row, undone by its id");
        (await client.DeleteAsync($"/api/Meals/groups/{logged.GroupId}")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await client.DeleteAsync($"/api/Meals/{food.Id}")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await _world.DbAsync(db => db.FoodDiaryEntries.CountAsync(e => e.UserId == me))).Should().Be(0);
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
