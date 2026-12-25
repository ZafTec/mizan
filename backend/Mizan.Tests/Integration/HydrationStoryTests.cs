using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using Mizan.Application.Queries;
using Mizan.Contracts.Nutrition;
using Xunit;

namespace Mizan.Tests.Integration;

/// <summary>
/// Water and other drinks in one hydration log (#88): what is logged by hand, from a photo and by an agent adds up to
/// the same day, and a drink with calories keeps its nutrition in the meal log, counted once.
/// </summary>
[Collection("ApiIntegration")]
public class HydrationStoryTests
{
    private readonly ApiTestFixture _fixture;

    public HydrationStoryTests(ApiTestFixture fixture) => _fixture = fixture;

    [Fact]
    public async Task WaterAlone_CountsInHydration_AndLeavesTheMealLogEmpty()
    {
        var client = await ClientAsync();

        (await DayAsync(client)).Should().Match<HydrationDayDto>(d => d.TotalMl == 0 && d.TargetMl == 2000 && d.RemainingMl == 2000);
        await DrinkAsync(client, new { volumeMl = 250 });
        var result = await DrinkAsync(client, new { volumeMl = 500, name = " Mint   tea " });

        result.Drink.Name.Should().Be("Mint tea");
        result.Day.Should().Match<HydrationDayDto>(d => d.TotalMl == 750 && d.RemainingMl == 1250 && d.Percent == 37);
        result.Day.Drinks.Select(d => d.Name).Should().Equal("Water", "Mint tea");
        (await DiaryAsync(client)).Entries.Should().BeEmpty();
    }

    [Fact]
    public async Task ADrinkWithCalories_KeepsItsNutritionInTheMealLog_AndAddsItsVolumeOnce()
    {
        var client = await ClientAsync();

        // Per 100 g with a volume and no weight: 1 ml counts as 1 g.
        var row = await MealAsync(client, new { name = "Orange juice", mealType = "LUNCH", volumeMl = 330, per100g = new { calories = 45, proteinGrams = 0.7, carbsGrams = 10.4, fatGrams = 0.2 } });

        var diary = await DiaryAsync(client);
        diary.Entries.Should().ContainSingle().Which.Should().Match<FoodDiaryEntryDto>(e => e.AmountGrams == 330 && e.Calories == 148.5m);
        diary.Totals.Calories.Should().Be(148.5m);
        var day = await DayAsync(client);
        day.TotalMl.Should().Be(330);
        day.Drinks.Should().ContainSingle().Which.DiaryEntryId.Should().Be(row);
    }

    [Fact]
    public async Task ACorrectedPortion_ChangesTheDrinkAndItsNutritionTogether_FromEitherSide()
    {
        var client = await ClientAsync();
        var row = await MealAsync(client, new { name = "Cola", mealType = "SNACK", volumeMl = 330, per100g = new { calories = 42, proteinGrams = 0, carbsGrams = 10.6, fatGrams = 0 } });

        // The meal log: half the can.
        (await client.PutAsJsonAsync($"/api/Meals/{row}", new { amountGrams = 165 })).EnsureSuccessStatusCode();
        var day = await DayAsync(client);
        day.TotalMl.Should().Be(165);

        // The hydration log: it was a bottle after all.
        var drink = day.Drinks.Single();
        var changed = await (await client.PutAsJsonAsync($"/api/Hydration/drinks/{drink.Id}", new { volumeMl = 500 })).Content.ReadFromJsonAsync<DrinkResult>();
        changed!.Day.TotalMl.Should().Be(500);
        var entry = (await DiaryAsync(client)).Entries.Single();
        entry.AmountGrams.Should().Be(500);
        entry.Calories.Should().BeApproximately(210m, 0.05m);

        // Moving the row moves the drink, and deleting the row removes both.
        var yesterday = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-1);
        (await client.PutAsJsonAsync($"/api/Meals/{row}", new { entryDate = yesterday })).EnsureSuccessStatusCode();
        (await DayAsync(client)).TotalMl.Should().Be(0);
        (await DayAsync(client, yesterday)).TotalMl.Should().Be(500);
        (await client.DeleteAsync($"/api/Meals/{row}")).EnsureSuccessStatusCode();
        (await DayAsync(client, yesterday)).Drinks.Should().BeEmpty();
    }

    [Fact]
    public async Task TakingADrinkOutOfHydration_LeavesItsMealRow()
    {
        var client = await ClientAsync();
        await MealAsync(client, new { name = "Lentil soup", mealType = "LUNCH", volumeMl = 300, calories = 180 });
        var drink = (await DayAsync(client)).Drinks.Single();

        var day = await (await client.DeleteAsync($"/api/Hydration/drinks/{drink.Id}")).Content.ReadFromJsonAsync<HydrationDayDto>();

        day!.TotalMl.Should().Be(0);
        (await DiaryAsync(client)).Entries.Should().ContainSingle();
    }

    [Fact]
    public async Task ARetriedWrite_IsSavedOnce_InBothLogs()
    {
        var client = await ClientAsync();
        var juice = new { name = "Juice", mealType = "LUNCH", volumeMl = 200, calories = 90 };

        for (var attempt = 0; attempt < 2; attempt++)
        {
            await SendAsync(client, "/api/Hydration/drinks", new { volumeMl = 250 }, key: "water-1");
            await SendAsync(client, "/api/Meals", juice, key: "juice-1");
        }

        (await DayAsync(client)).Drinks.Select(d => d.VolumeMl).Should().BeEquivalentTo([250, 200]);
        (await DiaryAsync(client)).Entries.Should().ContainSingle();
    }

    [Theory]
    [InlineData("""{"volumeMl":0}""")]
    [InlineData("""{"volumeMl":5001}""")]
    [InlineData("""{"volumeMl":250,"date":"2205-01-01"}""")]
    public async Task ADrinkThatCannotBe_IsRefused(string body)
    {
        var client = await ClientAsync();

        var response = await client.PostAsync("/api/Hydration/drinks", new StringContent(body, MediaTypeHeaderValue.Parse("application/json")));

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await DayAsync(client)).TotalMl.Should().Be(0);
    }

    [Fact]
    public async Task ThePersonSetsTheirOwnTarget_AndCanGoBackToTheDefault()
    {
        var client = await ClientAsync();
        await DrinkAsync(client, new { volumeMl = 1500 });

        var set = await (await client.PutAsJsonAsync("/api/Hydration/target", new { targetMl = 3000 })).Content.ReadFromJsonAsync<HydrationDayDto>();
        set.Should().Match<HydrationDayDto>(d => d.TargetMl == 3000 && d.Percent == 50);
        (await client.PutAsJsonAsync("/api/Hydration/target", new { targetMl = 100 })).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var back = await (await client.PutAsJsonAsync("/api/Hydration/target", new { targetMl = (int?)null })).Content.ReadFromJsonAsync<HydrationDayDto>();
        back!.TargetMl.Should().Be(2000);
    }

    [Fact]
    public async Task AnotherPersonsDrinks_AreNeitherSeenNorChanged()
    {
        var mine = await ClientAsync();
        var theirs = await UserAsync();
        var drink = (await DrinkAsync(mine, new { volumeMl = 250 })).Drink;

        (await DayAsync(theirs)).Drinks.Should().BeEmpty();
        (await theirs.PutAsJsonAsync($"/api/Hydration/drinks/{drink.Id}", new { volumeMl = 1 })).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await theirs.DeleteAsync($"/api/Hydration/drinks/{drink.Id}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await DayAsync(mine)).TotalMl.Should().Be(250);
    }

    [Fact]
    public async Task AMixedPhoto_TellsDrinksFromFood_AndInventsNoVolume()
    {
        await _fixture.ResetDatabaseAsync();
        _fixture.Ai.Reset();
        var client = await UserAsync(pro: true);
        _fixture.Ai.Reply("""
            {"foods":[
              {"name":"Chicken and rice","portionGrams":350,"calories":520,"protein":40,"carbs":60,"fat":12,"fiber":3,"isDrink":false,"volumeMl":200},
              {"name":"Water","portionGrams":0,"calories":0,"protein":0,"carbs":0,"fat":0,"fiber":null,"isDrink":true,"volumeMl":null},
              {"name":"Cola can","portionGrams":330,"calories":139,"protein":0,"carbs":35,"fat":0,"fiber":0,"isDrink":true,"volumeMl":330.0}],
             "totalCalories":659,"confidence":0.8,"note":"How much water is in the glass?"}
            """);

        using var photo = new MultipartFormDataContent { { new ByteArrayContent([0xFF, 0xD8, 0xFF, 0xE0, 0, 0x10, 0x4A, 0x46, 0x49, 0x46, 0, 1]), "image", "plate.jpg" } };
        var response = await client.PostAsync("/api/Nutrition/ai/analyze-image", photo);
        var foods = (await response.Content.ReadFromJsonAsync<FoodAnalysisResult>())!.Foods;

        foods.Select(f => (f.IsDrink, f.VolumeMl, f.HydrationOnly)).Should().Equal(
            (false, null, false), (true, null, true), (true, 330m, false));
        _fixture.Ai.LastCall.Messages.Should().Contain(m => m.Content.Contains("never estimate it"), "the rule on volumes is code's, not the editable prompt's");
        // A proposal, never a write.
        (await DayAsync(client)).TotalMl.Should().Be(0);
        (await DiaryAsync(client)).Entries.Should().BeEmpty();
    }

    [Fact]
    public async Task AnAgent_LogsReadsCorrectsAndRemovesDrinks_WithTheTaskTools()
    {
        var client = await ClientAsync();

        var receipt = await ToolAsync(client, "log_food", new
        {
            items = new object[]
            {
                new { name = "Eggs", calories = 180 },
                new { volumeMl = 400 },
                new { name = "Milk", volumeMl = 200, caloriesPer100g = 61, proteinPer100g = 3.2 },
            },
        });
        receipt.GetProperty("completed").EnumerateArray().Select(i => i.GetProperty("kind").GetString()).Should().Equal("manual", "drink", "manual");

        var day = await ToolAsync(client, "get_nutrition", new { include = new[] { "entries" } });
        day.GetProperty("totalCalories").GetDecimal().Should().Be(302m);
        var hydration = day.GetProperty("hydration");
        hydration.GetProperty("totalMl").GetInt32().Should().Be(600);
        var water = hydration.GetProperty("drinks").EnumerateArray().Single(d => d.GetProperty("name").GetString() == "Water").GetProperty("id").GetGuid();

        (await ToolAsync(client, "edit_food_log", new { kind = "drink", entryId = water, volumeMl = 500 })).GetProperty("day").GetProperty("totalMl").GetInt32().Should().Be(700);
        (await ToolAsync(client, "set_goal", new { action = "water", waterTargetMl = 2500 })).GetProperty("targetMl").GetInt32().Should().Be(2500);
        (await ToolAsync(client, "delete", new { kind = "drink", id = water })).GetProperty("totalMl").GetInt32().Should().Be(200);

        // A recipe or a plan entry takes no volume; the receipt says what to do instead, and nothing is saved.
        var refused = await client.PostAsJsonAsync("/api/tools/log_food/call", new { surface = "mcp", arguments = new { items = new[] { new { recipeId = Guid.NewGuid(), volumeMl = 300 } } } });
        (await refused.Content.ReadAsStringAsync()).Should().Contain("its volume as an item of its own");
    }

    [Fact]
    public async Task AUsualDrink_IsOfferedAsADrinkAgain()
    {
        var client = await ClientAsync();
        var created = await SendAsync(client, "/api/Foods", new { name = "Latte", servingSize = 100, servingUnit = "g", caloriesPer100g = 54, proteinPer100g = 3.2, carbsPer100g = 5, fatPer100g = 2 });
        var food = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        await SendAsync(client, "/api/Nutrition/log", new { foodId = food, amountGrams = 240, volumeMl = 240, mealType = "BREAKFAST" });

        var usual = await client.GetFromJsonAsync<JsonElement>("/api/Meals/suggestions?mealType=BREAKFAST");

        usual.GetProperty("quick")[0].GetProperty("volumeMl").GetInt32().Should().Be(240);
    }

    [Fact]
    public async Task APhoneThatSyncs_GetsNewDrinks_AndLearnsOfRemovedOnes_WithTheirMealRow()
    {
        var client = await ClientAsync();
        var row = await MealAsync(client, new { name = "Juice", mealType = "LUNCH", volumeMl = 200, calories = 90 });

        var first = await client.GetFromJsonAsync<JsonElement>("/api/Sync/changes");
        var drink = first.GetProperty("drinks").EnumerateArray().Single();
        drink.GetProperty("volumeMl").GetInt32().Should().Be(200);

        (await client.DeleteAsync($"/api/Meals/{row}")).EnsureSuccessStatusCode();
        var next = await client.GetFromJsonAsync<JsonElement>("/api/Sync/changes");
        next.GetProperty("deleted").EnumerateArray().Select(d => (d.GetProperty("type").GetString(), d.GetProperty("id").GetGuid()))
            .Should().BeEquivalentTo([("diary_entry", row), ("drink", drink.GetProperty("id").GetGuid())]);
    }

    private async Task<HttpClient> ClientAsync()
    {
        await _fixture.ResetDatabaseAsync();
        return await UserAsync();
    }

    private async Task<HttpClient> UserAsync(bool pro = false)
    {
        var id = Guid.NewGuid();
        var email = $"water-{id:N}@example.com";
        await _fixture.SeedUserAsync(id, email);
        if (pro) await _fixture.GrantProAsync(id);
        return _fixture.CreateAuthenticatedClient(id, email);
    }

    private static async Task<HydrationDayDto> DayAsync(HttpClient client, DateOnly? date = null) =>
        (await client.GetFromJsonAsync<HydrationDayDto>("/api/Hydration" + (date is { } d ? $"?date={d:yyyy-MM-dd}" : "")))!;

    private static async Task<FoodDiaryResult> DiaryAsync(HttpClient client) => (await client.GetFromJsonAsync<FoodDiaryResult>("/api/Meals"))!;

    private static async Task<DrinkResult> DrinkAsync(HttpClient client, object body) =>
        (await (await SendAsync(client, "/api/Hydration/drinks", body)).Content.ReadFromJsonAsync<DrinkResult>())!;

    private static async Task<Guid> MealAsync(HttpClient client, object body) =>
        (await (await SendAsync(client, "/api/Meals", body)).Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

    private static async Task<HttpResponseMessage> SendAsync(HttpClient client, string path, object body, string? key = null)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, path) { Content = JsonContent.Create(body) };
        if (key is not null) request.Headers.Add("Idempotency-Key", key);
        var response = await client.SendAsync(request);
        response.IsSuccessStatusCode.Should().BeTrue(await response.Content.ReadAsStringAsync());
        return response;
    }

    private static async Task<JsonElement> ToolAsync(HttpClient client, string tool, object arguments)
    {
        var response = await client.PostAsJsonAsync($"/api/tools/{tool}/call", new { surface = "mcp", arguments });
        var answer = await response.Content.ReadFromJsonAsync<JsonElement>();
        answer.GetProperty("isError").GetBoolean().Should().BeFalse(answer.ToString());
        return answer.GetProperty("data");
    }
}
