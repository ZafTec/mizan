using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Mizan.Application.Commands;
using Mizan.Application.Queries;
using Mizan.Contracts.Meals;
using Mizan.Contracts.Planning;
using Mizan.Contracts.Prices;
using Mizan.Domain.Entities;
using Mizan.Domain.Pricing;
using Xunit;
using static Mizan.Tests.Integration.PlanningWorld;

namespace Mizan.Tests.Integration;

/// <summary>
/// A person shops from a plan, edits what they buy, adds their own items and keeps going when
/// the plan changes; a person in Springfield, Missouri sees pounds and dollars; a person fixes
/// a logged meal. Epic #218.
/// </summary>
[Collection("ApiIntegration")]
public class ShoppingAndLoggingTests
{
    private readonly ApiTestFixture _fixture;
    private readonly PlanningWorld _world;

    public ShoppingAndLoggingTests(ApiTestFixture fixture)
    {
        _fixture = fixture;
        _world = new PlanningWorld(fixture);
    }

    [Fact]
    public async Task APersonEditsTheListInKilos_AddsTheirOwnItem_AndUpdatesFromTheChangedPlanWithoutLosingEither()
    {
        await _fixture.ResetDatabaseAsync();
        var (_, admin) = await _world.PersonAsync("admin", role: "admin");
        var (_, client) = await _world.PersonAsync("shopper");
        var chicken = await _world.FoodAsync("Chicken", 165, 31, 0, 3.6m);
        var rice = await _world.FoodAsync("Rice", 130, 2.7m, 28, 0.3m);
        await PriceAsync(admin, chicken.Id, PriceRegionDefaults.Code, 650, 1, "kg");
        await PriceAsync(admin, rice.Id, PriceRegionDefaults.Code, 160, 1, "kg");

        var planId = await CreatePlanAsync(client, new CreateMealPlanRequest
        {
            Name = "Week",
            StartDate = new DateOnly(2026, 10, 12),
            DurationDays = 7,
            Entries = [FoodEntry(chicken.Id, 1400, day: 0), TextEntry("Injera from the shop", day: 1)],
        });
        var listId = await GenerateAsync(client, planId, replace: null);

        // The plan points at its list, so the plan page opens it instead of making a second one (#222).
        (await PlanAsync(client, planId)).ShoppingListId.Should().Be(listId);

        var list = await ListAsync(client, listId);
        list.PlanChangedSince.Should().BeFalse();
        list.Items.Single(i => i.FoodId == chicken.Id).Should().Match<ShoppingListItemDto>(i =>
            i.AmountText == "1.4 kg" && i.Cost == 910 && i.ReviewReason == null);
        list.Items.Single(i => i.ItemName == "Injera from the shop").ReviewReason
            .Should().Be("No amount. Add one or remove the item.", "the list says why a line needs a check (#230)");

        // An edit to 2 kg is stored as 2000 g, so it is weighed and priced again (#224).
        var chickenItem = list.Items.Single(i => i.FoodId == chicken.Id);
        (await client.PutAsJsonAsync($"/api/ShoppingLists/items/{chickenItem.Id}", new UpdateShoppingListItemRequest { Amount = 2, Unit = "kg" }))
            .StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await ListAsync(client, listId)).Items.Single(i => i.Id == chickenItem.Id).Should().Match<ShoppingListItemDto>(i =>
            i.Grams == 2000 && i.Amount == null && i.AmountText == "2 kg" && i.Cost == 1300);

        // An item typed by hand is matched to the catalogue food of that name and priced (#225).
        (await client.PostAsJsonAsync($"/api/ShoppingLists/{listId}/items", new AddShoppingListItemRequest("rice", 1, "kg")))
            .StatusCode.Should().Be(HttpStatusCode.OK);
        list = await ListAsync(client, listId);
        list.Items.Single(i => i.ItemName == "rice").Should().Match<ShoppingListItemDto>(i =>
            i.FoodId == rice.Id && i.Grams == 1000 && i.Cost == 160);

        // A ticked item leaves what is still to spend (#229).
        (await client.PatchAsJsonAsync($"/api/ShoppingLists/items/{chickenItem.Id}/toggle", new ToggleShoppingListItemRequest(true)))
            .StatusCode.Should().Be(HttpStatusCode.NoContent);
        list = await ListAsync(client, listId);
        list.TotalCost.Should().Be(1460);
        list.RemainingCost.Should().Be(160, "the chicken is in the basket and the injera has no price");

        // The plan changes after the list was made, and the list says so (#223).
        var entry = Entries((await PlanAsync(client, planId)).Days[0]).Single();
        (await client.PutAsJsonAsync($"/api/MealPlans/{planId}/entries/{entry.Id}", FoodEntry(chicken.Id, 1000, day: 0)))
            .StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await ListAsync(client, listId)).PlanChangedSince.Should().BeTrue();

        // Updating from the plan takes the new amounts, keeps the tick and keeps the hand-added item (#222).
        (await GenerateAsync(client, planId, replace: listId)).Should().Be(listId);
        list = await ListAsync(client, listId);
        list.PlanChangedSince.Should().BeFalse();
        list.Items.Single(i => i.FoodId == chicken.Id).Should().Match<ShoppingListItemDto>(i => i.Grams == 1000 && i.IsChecked);
        list.Items.Single(i => i.FoodId == rice.Id).ItemName.Should().Be("rice");
        list.Items.Should().ContainSingle(i => i.ItemName == "Injera from the shop");
        list.Items.Should().HaveCount(3);
    }

    [Fact]
    public async Task APersonInSpringfield_SeesTheListInPoundsAndDollars_FromAPricePerPound()
    {
        await _fixture.ResetDatabaseAsync();
        var (_, admin) = await _world.PersonAsync("admin", role: "admin");
        var (_, client) = await _world.PersonAsync("missourian");
        var chicken = await _world.FoodAsync("Chicken breast", 165, 31, 0, 3.6m);

        // The migration seeds the region and the BLS source; the test database is reset to the default region only.
        (await admin.PostAsJsonAsync("/api/admin/prices/regions", new CreatePriceRegionRequest(PriceRegionDefaults.Springfield, "Springfield, Missouri", "USD")))
            .StatusCode.Should().Be(HttpStatusCode.Created);
        await PriceAsync(admin, chicken.Id, PriceRegionDefaults.Springfield, 3.85m, 1, "lb");
        (await client.PutAsJsonAsync("/api/Users/me", new { priceRegionCode = PriceRegionDefaults.Springfield }))
            .StatusCode.Should().Be(HttpStatusCode.NoContent);

        var planId = await CreatePlanAsync(client, new CreateMealPlanRequest
        {
            Name = "Week",
            StartDate = new DateOnly(2026, 10, 12),
            DurationDays = 7,
            Entries = [FoodEntry(chicken.Id, 1400, day: 0)],
        });
        var list = await ListAsync(client, await GenerateAsync(client, planId, replace: null));

        list.Currency.Should().Be("USD");
        list.Items.Single().Should().Match<ShoppingListItemDto>(i => i.AmountText == "3.09 lb" && i.Cost == 11.88m);

        // A pound typed by hand is stored as grams.
        (await client.PostAsJsonAsync($"/api/ShoppingLists/{list.Id}/items", new AddShoppingListItemRequest("Chicken breast", 2, "lb")))
            .StatusCode.Should().Be(HttpStatusCode.OK);
        (await ListAsync(client, list.Id)).Items.Should().Contain(i => i.Grams == 907.2m && i.FoodId == chicken.Id);
    }

    [Fact]
    public void TheMigrationSeedsSpringfieldAndItsBlsSource()
    {
        using var scope = _fixture.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<Mizan.Infrastructure.Data.MizanDbContext>();
        var model = db.GetService<Microsoft.EntityFrameworkCore.Metadata.IDesignTimeModel>().Model;

        model.FindEntityType(typeof(PriceRegion))!.GetSeedData()
            .Should().Contain(r => (string)r[nameof(PriceRegion.Code)]! == "US-SGF" && (string)r[nameof(PriceRegion.Currency)]! == "USD");
        model.FindEntityType(typeof(PriceSource))!.GetSeedData()
            .Should().Contain(s => (Guid)s[nameof(PriceSource.Id)]! == PriceRegionDefaults.SpringfieldBlsSourceId
                && (string)s[nameof(PriceSource.ScraperKey)]! == "bls"
                && (string)s[nameof(PriceSource.RegionCode)]! == "US-SGF");
    }

    [Fact]
    public async Task APersonResizesALoggedFood_AndMovesALoggedRecipeToAnotherMeal()
    {
        await _fixture.ResetDatabaseAsync();
        var (me, client) = await _world.PersonAsync("logger");
        var (_, stranger) = await _world.PersonAsync("stranger");
        var rice = await _world.FoodAsync("Rice", 130, 2.7m, 28, 0.3m);
        var chicken = await _world.FoodAsync("Chicken", 165, 31, 0, 3.6m);
        var chickenRice = await _world.RecipeAsync(me, "Chicken rice", 2, false, (rice, 200, "g", null), (chicken, 300, "g", null));

        (await client.PostAsJsonAsync("/api/Nutrition/log", new LogFoodRequest { FoodId = rice.Id, MealType = "LUNCH", AmountGrams = 150 }))
            .StatusCode.Should().Be(HttpStatusCode.OK);
        var riceRow = await _world.DbAsync(db => db.FoodDiaryEntries.Where(e => e.UserId == me && e.FoodId == rice.Id).Select(e => e.Id).SingleAsync());

        // Twice the grams is twice the nutrition, and the row can move to another meal (#234).
        var resized = await client.PutAsJsonAsync($"/api/Meals/{riceRow}", new UpdateMealEntryRequest { AmountGrams = 300, MealType = "DINNER" });
        resized.StatusCode.Should().Be(HttpStatusCode.OK, await resized.Content.ReadAsStringAsync());
        (await resized.Content.ReadFromJsonAsync<UpdateMealEntryResult>()).Should().Match<UpdateMealEntryResult>(r =>
            r.AmountGrams == 300 && r.Calories == 390 && r.MealType == "DINNER" && r.RowsMoved == 1);

        var wrongUnit = await client.PutAsJsonAsync($"/api/Meals/{riceRow}", new UpdateMealEntryRequest { Servings = 2 });
        wrongUnit.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await wrongUnit.Content.ReadAsStringAsync()).Should().Contain("logged in grams");
        (await stranger.PutAsJsonAsync($"/api/Meals/{riceRow}", new UpdateMealEntryRequest { AmountGrams = 50 }))
            .StatusCode.Should().Be(HttpStatusCode.NotFound, "another person's row is not found");

        // A recipe's rows move together.
        var logged = await client.PostAsJsonAsync("/api/Meals", new { recipeId = chickenRice.Id, mealType = "LUNCH", servings = 1 });
        logged.StatusCode.Should().Be(HttpStatusCode.Created, await logged.Content.ReadAsStringAsync());
        var recipe = (await logged.Content.ReadFromJsonAsync<CreateFoodDiaryEntryResult>())!;
        recipe.EntryIds.Should().HaveCount(2);
        var moved = await client.PutAsJsonAsync($"/api/Meals/{recipe.EntryIds[0]}", new UpdateMealEntryRequest { MealType = "BREAKFAST" });
        (await moved.Content.ReadFromJsonAsync<UpdateMealEntryResult>())!.RowsMoved.Should().Be(2);

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var diary = (await client.GetFromJsonAsync<FoodDiaryResult>($"/api/Meals?date={today:yyyy-MM-dd}"))!;
        diary.Entries.Where(e => e.GroupId == recipe.GroupId).Should().HaveCount(2).And.OnlyContain(e => e.MealType == "BREAKFAST");
        diary.Entries.Single(e => e.Id == riceRow).Should().Match<FoodDiaryEntryDto>(e => e.MealType == "DINNER" && e.Calories == 390);
    }

    private static async Task<Guid> GenerateAsync(HttpClient client, Guid planId, Guid? replace)
    {
        var response = await client.PostAsJsonAsync($"/api/MealPlans/{planId}/shopping-list", new GenerateShoppingListRequest { ReplaceListId = replace });
        response.StatusCode.Should().Be(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<GenerateShoppingListResult>())!.ListId;
    }

    private static async Task PriceAsync(HttpClient admin, Guid foodId, string region, decimal price, decimal quantity, string unit)
    {
        var response = await admin.PostAsJsonAsync("/api/admin/prices/prices", new CreateManualPriceRequest(foodId, region, price, quantity, unit, "Observed"));
        response.StatusCode.Should().Be(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
    }
}
