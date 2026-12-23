using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Mizan.Contracts.Ai;
using Mizan.Contracts.Planning;
using Mizan.Contracts.Prices;
using Mizan.Domain.Entities;
using Xunit;
using static Mizan.Tests.Integration.PlanningWorld;

namespace Mizan.Tests.Integration;

/// <summary>A plan's optional budget, its people, its cheaper swaps, and the shopping list that carries both to the shop (#331 to #333).</summary>
[Collection("ApiIntegration")]
public class PlanBudgetTests
{
    private static readonly DateOnly Monday = new(2026, 11, 2);

    private readonly ApiTestFixture _fixture;
    private readonly PlanningWorld _world;

    public PlanBudgetTests(ApiTestFixture fixture)
    {
        _fixture = fixture;
        _world = new PlanningWorld(fixture);
    }

    [Fact]
    public async Task APlanNeedsNoBudget_ShowsItsCost_AndTakesOneLaterInTheRegionsCurrency()
    {
        var (teff, _, _) = await PricedFoodsAsync();
        var (_, client) = await _world.PersonAsync("cook");
        var id = await CreatePlanAsync(client, new CreateMealPlanRequest { StartDate = Monday, DurationDays = 7, People = 2, Entries = [FoodEntry(teff.Id, 500, 0)] });

        var plan = await PlanAsync(client, id);
        plan.Budget.Should().BeNull();
        plan.People.Should().Be(2);
        plan.TotalCost.Should().Be(120, "a kilogram for two at ETB 120");
        plan.Days[0].Totals.Calories.Should().Be(1835, "what one person eats");

        await PutAsync(client, $"/api/MealPlans/{id}", new UpdateMealPlanRequest { StartDate = Monday, DurationDays = 7, Rules = new() { WeeklyBudget = 100 } });
        plan = await PlanAsync(client, id);
        plan.People.Should().Be(2, "an edit that does not name the people leaves them");
        plan.Budget.Should().BeEquivalentTo(new PlanBudgetDto { Amount = 100, Weekly = 100, Currency = "ETB", Spent = 120, Left = -20, Share = 1.2m, Over = true });
        plan.OverBudget.Should().BeTrue();

        await PutAsync(client, $"/api/MealPlans/{id}", new UpdateMealPlanRequest { StartDate = Monday, DurationDays = 7, Rules = new() });
        (await PlanAsync(client, id)).Budget.Should().BeNull();
    }

    [Fact]
    public async Task ABudgetIsCheckedBeforeAnythingIsPlanned_AgainstTheCheapestFoodsThatReachTheGoal()
    {
        await PricedFoodsAsync();
        var (_, client) = await _world.PersonAsync("cook");

        (await CheckAsync(client, "weeklyBudget=500")).Should().Match<BudgetCheckDto>(c => c.Level == "unknown" && c.Message.Contains("target"));

        await client.PostAsJsonAsync("/api/Goals", new { TargetCalories = 1000, TargetProteinGrams = 30 });
        var least = (await CheckAsync(client, "")).LeastWeekly!.Value;
        least.Should().BeInRange(100, 210, "teff alone at ETB 0.12 a gram is about ETB 206 a week, and soy is cheaper by the calorie");
        (await CheckAsync(client, "people=3")).LeastWeekly.Should().BeApproximately(least * 3, 0.05m);

        (await CheckAsync(client, "weeklyBudget=50")).Should().Match<BudgetCheckDto>(c => c.Level == "short" && c.Message.StartsWith("ETB 50.00 a week is not enough"));
        (await CheckAsync(client, "dailyBudget=200")).Level.Should().Be("enough");
        (await CheckAsync(client, "weeklyBudget=5000&currency=USD")).Level.Should().Be("unknown", "dollars are not compared with birr");
        (await client.GetAsync("/api/MealPlans/budget-check?weeklyBudget=-1")).StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task APlanOverItsBudgetOffersCheaperSwaps_AndMakingOneBringsItDownByWhatItSaid()
    {
        var (teff, tilapia, soy) = await PricedFoodsAsync();
        var (_, client) = await _world.PersonAsync("cook");
        var id = await CreatePlanAsync(client, new CreateMealPlanRequest
        {
            StartDate = Monday,
            DurationDays = 2,
            People = 2,
            Rules = new() { WeeklyBudget = 1000, TargetCalories = 1000 },
            Entries = [FoodEntry(tilapia.Id, 200, 0), FoodEntry(teff.Id, 220, 0), FoodEntry(teff.Id, 270, 1)],
        });
        var before = await PlanAsync(client, id);
        before.Budget!.Over.Should().BeTrue();

        var swaps = (await client.GetFromJsonAsync<PlanSwapsDto>($"/api/MealPlans/{id}/swaps"))!;
        swaps.OverBy.Should().Be(-before.Budget.Left);
        var swap = swaps.Swaps.First();
        swap.Should().Match<PlanSwapDto>(s => s.FromName == tilapia.Name && s.Entry.FoodId == soy.Id && s.Saving > 0);
        await PutAsync(client, $"/api/MealPlans/{id}/entries/{swap.EntryId}", swap.Entry);

        var after = await PlanAsync(client, id);
        (before.TotalCost - after.TotalCost).Should().BeApproximately(swap.Saving, 0.02m);
        after.Budget!.Over.Should().BeFalse();
        after.Violations.Select(v => v.Rule).Should().BeSubsetOf(before.Violations.Select(v => v.Rule));
        (await client.GetFromJsonAsync<PlanSwapsDto>($"/api/MealPlans/{id}/swaps"))!.Swaps.Should().NotContain(s => s.EntryId == swap.EntryId);
    }

    [Fact]
    public async Task ATemplateCarriesItsPeopleAndBudget_AndThePlanMadeFromItCanChangeBoth()
    {
        var (teff, _, _) = await PricedFoodsAsync();
        var (_, admin) = await _world.PersonAsync("admin", role: "admin");
        var (_, client) = await _world.PersonAsync("cook");
        var made = await admin.PostAsJsonAsync("/api/MealPlans/templates", new CreateTemplateRequest
        {
            Name = "Family week",
            Global = true,
            DurationDays = 7,
            People = 2,
            Rules = new() { WeeklyBudget = 1000 },
            Entries = [FoodEntry(teff.Id, 500, 0)],
        });
        var template = (await made.Content.ReadFromJsonAsync<MealPlanCreatedResult>())!.Id;
        (await client.GetFromJsonAsync<List<TemplateDto>>("/api/MealPlans/templates"))!.Single().Should().Match<TemplateDto>(t => t.People == 2 && t.Rules.Currency == "ETB");

        async Task<MealPlanDetailDto> ApplyAsync(ApplyTemplateRequest request)
        {
            var response = await client.PostAsJsonAsync($"/api/MealPlans/templates/{template}/apply", request with { StartDate = Monday });
            response.StatusCode.Should().Be(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
            return await PlanAsync(client, (await response.Content.ReadFromJsonAsync<MealPlanCreatedResult>())!.Id);
        }

        (await ApplyAsync(new())).Should().Match<MealPlanDetailDto>(p => p.People == 2 && p.Budget!.Amount == 1000 && p.ShoppingListId != null);
        (await ApplyAsync(new() { People = 4 })).Budget!.Amount.Should().Be(2000, "twice the people, twice the template's budget");
        (await ApplyAsync(new() { People = 1, Budget = new(300) })).Budget!.Amount.Should().Be(300);
        (await ApplyAsync(new() { Budget = new() })).Budget.Should().BeNull("a budget with no amounts means none");
        (await ApplyAsync(new() { MakeShoppingList = false })).ShoppingListId.Should().BeNull();
    }

    [Fact]
    public async Task TheListComesWithThePlan_KeepsItsBudget_AndWhatIsPaidPricesTheNextPlan()
    {
        var (teff, tilapia, soy) = await PricedFoodsAsync();
        var (_, client) = await _world.PersonAsync("cook");
        var (_, neighbour) = await _world.PersonAsync("neighbour");
        var request = new CreateMealPlanRequest
        {
            StartDate = Monday,
            DurationDays = 7,
            Rules = new() { WeeklyBudget = 400 },
            Entries = [FoodEntry(teff.Id, 1000, 0), FoodEntry(tilapia.Id, 200, 1), FoodEntry(soy.Id, 500, 2)],
        };
        var created = (await (await client.PostAsJsonAsync("/api/MealPlans", request)).Content.ReadFromJsonAsync<MealPlanCreatedResult>())!;
        var listId = created.ShoppingListId!.Value;

        // Teff 120 + tilapia 180 + soy 30.
        var list = await ListAsync(client, listId);
        list.Should().Match<ShoppingListDetailDto>(l => l.Budget == 400 && l.BudgetFromPlan && l.ExpectedTotal == 330 && l.BudgetLeft == 70 && !l.OverBudget);
        Guid Item(Food food) => list.Items.Single(i => i.FoodId == food.Id).Id;

        await PutAsync(client, $"/api/ShoppingLists/items/{Item(soy)}", new UpdateShoppingListItemRequest { HaveAtHome = true });
        var paid = await client.PutAsJsonAsync($"/api/ShoppingLists/items/{Item(teff)}/paid", new PayShoppingListItemRequest(150));
        (await paid.Content.ReadFromJsonAsync<ShoppingItemPaidResult>()).Should().Be(new ShoppingItemPaidResult(150, "ETB", 150));

        list = await ListAsync(client, listId);
        list.Should().Match<ShoppingListDetailDto>(l => l.PaidTotal == 150 && l.ExpectedTotal == 330 && l.RemainingCostToBuy == 180 && l.AtHomeItems == 1);
        list.Items.Single(i => i.FoodId == teff.Id).IsChecked.Should().BeTrue();
        (await PlanAsync(client, created.Id)).TotalCost.Should().Be(360, "the plan now costs teff at what this person pays");
        (await PlanAsync(neighbour, await CreatePlanAsync(neighbour, request))).TotalCost.Should().Be(330, "what one person paid is theirs alone");

        // The plan's budget moves the list's until the list has its own.
        await PutAsync(client, $"/api/MealPlans/{created.Id}", new UpdateMealPlanRequest { StartDate = Monday, DurationDays = 7, Rules = new() { WeeklyBudget = 300 } });
        (await ListAsync(client, listId)).Should().Match<ShoppingListDetailDto>(l => l.Budget == 300 && l.OverBudget && l.BudgetLeft == -30);
        await PutAsync(client, $"/api/ShoppingLists/{listId}", new UpdateShoppingListRequest(Budget: new(500)));

        // Updating the list from the plan keeps what is at home, what was paid, and the list's own budget.
        (await client.PostAsJsonAsync($"/api/MealPlans/{created.Id}/shopping-list", new GenerateShoppingListRequest { ReplaceListId = listId })).EnsureSuccessStatusCode();
        list = await ListAsync(client, listId);
        list.Should().Match<ShoppingListDetailDto>(l => l.Budget == 500 && !l.BudgetFromPlan && l.PaidTotal == 150 && l.AtHomeItems == 1);
        (await client.PostAsync($"/api/ShoppingLists/{listId}/clear-checked", null)).EnsureSuccessStatusCode();
        (await ListAsync(client, listId)).PaidTotal.Should().Be(150, "a line that was paid for stays, so the total stays right");

        // Entering it again replaces it; taking it back forgets the price.
        await client.PutAsJsonAsync($"/api/ShoppingLists/items/{Item(teff)}/paid", new PayShoppingListItemRequest(100, 1, "kg"));
        (await _world.DbAsync(db => db.FoodPurchases.ToListAsync())).Should().ContainSingle().Which.PricePerKg.Should().Be(100);
        (await client.DeleteAsync($"/api/ShoppingLists/items/{Item(teff)}/paid")).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await PlanAsync(client, created.Id)).TotalCost.Should().Be(330);

        await PutAsync(client, $"/api/ShoppingLists/{listId}", new UpdateShoppingListRequest(Budget: new()));
        (await ListAsync(client, listId)).Budget.Should().BeNull();
        await PutAsync(client, $"/api/ShoppingLists/{listId}", new UpdateShoppingListRequest(Budget: new(FromPlan: true)));
        (await ListAsync(client, listId)).Budget.Should().Be(300);

        (await neighbour.PutAsJsonAsync($"/api/ShoppingLists/items/{Item(teff)}/paid", new PayShoppingListItemRequest(1))).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task ALineThatIsNoFood_KeepsItsPriceOnTheListAndSaysSo_AndAPackPricesByThePack()
    {
        var (teff, _, _) = await PricedFoodsAsync();
        var (_, client) = await _world.PersonAsync("cook");
        var pasta = await _world.FoodAsync("Pasta", 371, 13, 75, 1.5m);
        await _world.DbAsync(db =>
        {
            db.FoodPrices.Add(new FoodPrice
            {
                Id = Guid.NewGuid(),
                FoodId = pasta.Id,
                RegionCode = "ET-AA",
                Price = 60,
                Quantity = 500,
                Unit = "g",
                IsPack = true,
                Confidence = Domain.Pricing.PriceConfidence.Observed,
                ObservedAt = DateTime.UtcNow,
                CreatedAt = DateTime.UtcNow,
            });
            return db.SaveChangesAsync();
        });
        var listId = await (await client.PostAsJsonAsync("/api/ShoppingLists", new CreateShoppingListRequest("Errands"))).Content.ReadFromJsonAsync<Guid>();
        var foil = await (await client.PostAsJsonAsync($"/api/ShoppingLists/{listId}/items", new AddShoppingListItemRequest("Foil"))).Content.ReadFromJsonAsync<Guid>();
        var line = await (await client.PostAsJsonAsync($"/api/ShoppingLists/{listId}/items", new AddShoppingListItemRequest("Pasta", Grams: 700, FoodId: pasta.Id))).Content.ReadFromJsonAsync<Guid>();

        var noted = await (await client.PutAsJsonAsync($"/api/ShoppingLists/items/{foil}/paid", new PayShoppingListItemRequest(45))).Content.ReadFromJsonAsync<ShoppingItemPaidResult>();
        noted.Should().Match<ShoppingItemPaidResult>(r => r.PricePerKg == null && r.Message!.Contains("not linked to a food"));
        var packs = await (await client.PutAsJsonAsync($"/api/ShoppingLists/items/{line}/paid", new PayShoppingListItemRequest(130))).Content.ReadFromJsonAsync<ShoppingItemPaidResult>();
        packs!.PricePerKg.Should().Be(130, "700 g is two packs of 500 g, so a kilogram was bought");
        (await ListAsync(client, listId)).Should().Match<ShoppingListDetailDto>(l => l.PaidTotal == 175 && l.ExpectedTotal == 175);

        // The next list still buys whole packs, at what this person paid for one.
        var next = await CreatePlanAsync(client, new CreateMealPlanRequest { StartDate = Monday, DurationDays = 1, Entries = [FoodEntry(pasta.Id, 100, 0)] });
        var item = (await ListAsync(client, (await PlanAsync(client, next)).ShoppingListId!.Value)).Items.Single();
        item.Should().Match<ShoppingListItemDto>(i => i.Packs == 1 && i.CostToBuy == 65);

        var refused = await client.DeleteAsync($"/api/Foods/{teff.Id}");
        refused.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        var (owner, mine) = await _world.PersonAsync("owner");
        var custom = await _world.DbAsync(async db =>
        {
            var food = new Food { Id = Guid.NewGuid(), Name = "My granola", UserId = owner, CaloriesPer100g = 450, CreatedAt = DateTime.UtcNow, UpdatedAt = DateTime.UtcNow };
            db.Foods.Add(food);
            await db.SaveChangesAsync();
            return food.Id;
        });
        await CreatePlanAsync(mine, new CreateMealPlanRequest { StartDate = Monday, DurationDays = 1, Entries = [FoodEntry(custom, 50, 0)] });
        var inUse = await mine.DeleteAsync($"/api/Foods/{custom}");
        inUse.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await inUse.Content.ReadAsStringAsync()).Should().Contain("in 1 meal plan");
    }

    /// <summary>All of it again by an agent: nothing a person can set or see here is out of its reach (#331 to #333, #182, #183).</summary>
    [Fact]
    public async Task AnAgentPlansToABudget_SwapsWhatIsDear_AndRunsTheShoppingListToTheTill()
    {
        var (teff, tilapia, soy) = await PricedFoodsAsync();
        var (_, client) = await _world.PersonAsync("cook");
        async Task<JsonElement> CallAsync(string tool, object arguments)
        {
            var result = await (await client.PostAsJsonAsync($"/api/tools/{tool}/call", new { surface = "mcp", arguments })).Content.ReadFromJsonAsync<JsonElement>();
            result.GetProperty("isError").GetBoolean().Should().BeFalse(result.ToString());
            return result.GetProperty("data");
        }

        var check = await CallAsync("get_meal_plan", new { view = "budget_check", weeklyBudget = 50, people = 2, targetCalories = 1000 });
        check.GetProperty("level").GetString().Should().Be("short");

        var made = await CallAsync("plan_meals", new
        {
            action = "create",
            name = "Agent week",
            startDate = "2026-11-02",
            durationDays = 2,
            people = 2,
            weeklyBudget = 1000,
            rules = new { targetCalories = 1000 },
            entries = new object[]
            {
                new { dayIndex = 0, slot = "LUNCH", kind = "Food", foodId = tilapia.Id, grams = 200 },
                new { dayIndex = 0, slot = "DINNER", kind = "Food", foodId = teff.Id, grams = 220 },
            },
        });
        var (planId, listId) = (made.GetProperty("id").GetGuid(), made.GetProperty("shoppingListId").GetGuid());
        (await CallAsync("get_meal_plan", new { view = "plan", planId })).GetProperty("budget").GetProperty("over").GetBoolean().Should().BeTrue();

        var swap = (await CallAsync("get_meal_plan", new { view = "swaps", planId })).GetProperty("swaps")[0];
        await CallAsync("edit_meal_plan", new
        {
            planId,
            changes = new object[]
            {
                new { action = "update_entry", entryId = swap.GetProperty("entryId").GetGuid(), foodId = swap.GetProperty("entry").GetProperty("foodId").GetGuid(), grams = 55 },
                new { action = "add_entry", dayIndex = 1, slot = "LUNCH", foodId = teff.Id, grams = 100 },
            },
        });
        var plan = await PlanAsync(client, planId);
        var swapped = Entries(plan.Days[0]).Single(e => e.Slot == "LUNCH");
        swapped.Should().Match<PlanEntryDto>(e => e.FoodId == soy.Id && e.Grams == 55, "only what was given changed, so it stayed at lunch");
        await CallAsync("edit_meal_plan", new { planId, changes = new object[] { new { action = "update_entry", entryId = swapped.Id, grams = 60 } } });
        Entries((await PlanAsync(client, planId)).Days[0]).Single(e => e.Slot == "LUNCH").Should().Match<PlanEntryDto>(e => e.FoodId == soy.Id && e.Grams == 60);

        await CallAsync("plan_meals", new { action = "update", planId, people = 3, weeklyBudget = 700 });
        (await PlanAsync(client, planId)).Should().Match<MealPlanDetailDto>(p => p.People == 3 && p.Budget!.Amount == 200 && p.Name == "Agent week" && p.Rules.TargetCalories == 1000);
        await CallAsync("update_shopping_list", new { action = "from_plan", planId, replaceListId = listId });

        var list = await ListAsync(client, listId);
        list.Budget.Should().Be(200);
        await CallAsync("update_shopping_list", new { action = "update_item", itemId = list.Items.Single(i => i.FoodId == soy.Id).Id, haveAtHome = true });
        var paid = await CallAsync("update_shopping_list", new { action = "paid", itemId = list.Items.Single(i => i.FoodId == teff.Id).Id, price = 96, quantity = 960, unit = "g" });
        paid.GetProperty("pricePerKg").GetDecimal().Should().Be(100);
        await CallAsync("update_shopping_list", new { action = "set_budget", listId, budget = 150 });
        var read = await CallAsync("get_shopping_list", new { view = "list", listId });
        read.GetProperty("budgetLeft").GetDecimal().Should().Be(54);
        await CallAsync("update_shopping_list", new { action = "paid", itemId = list.Items.Single(i => i.FoodId == teff.Id).Id, price = 0 });
        await CallAsync("plan_meals", new { action = "update", planId, weeklyBudget = 0 });
        (await PlanAsync(client, planId)).Budget.Should().BeNull();
        (await ListAsync(client, listId)).Should().Match<ShoppingListDetailDto>(l => l.PaidTotal == 0 && l.Budget == 150);

        // The in-app assistant reads and changes the same things; when the plan runs stays the person's.
        await _fixture.GrantAiConsentAsync(plan.UserId!.Value);
        _fixture.Ai.CallTools(
            ("plan_meals", $$"""{"action":"update","planId":"{{planId}}","people":1,"weeklyBudget":350,"startDate":"2027-01-01"}"""),
            ("get_meal_plan", $$"""{"view":"swaps","planId":"{{planId}}"}"""),
            ("get_shopping_list", $$"""{"view":"list","listId":"{{listId}}"}"""),
            ("update_shopping_list", $$"""{"action":"check","itemId":"{{list.Items[0].Id}}"}"""));
        _fixture.Ai.Reply("Done.");
        var turn = (await (await client.PostAsJsonAsync("/api/Ai/chat", new { message = "It is only me now, for 350 birr." })).Content.ReadFromJsonAsync<AiChatTurnDto>())!;
        turn.Performed.Should().OnlyContain(p => p.Succeeded);
        (await PlanAsync(client, planId)).Should().Match<MealPlanDetailDto>(p => p.People == 1 && p.Budget!.Amount == 100 && p.StartDate == Monday);
        (await ListAsync(client, listId)).CheckedItems.Should().BeGreaterThan(0);
    }

    /// <summary>In Addis Ababa, per gram: teff ETB 0.12, tilapia 0.90 and soy chunks 0.06.</summary>
    private async Task<(Food Teff, Food Tilapia, Food Soy)> PricedFoodsAsync()
    {
        await _fixture.ResetDatabaseAsync();
        var (_, admin) = await _world.PersonAsync("pricing", role: "admin");
        var teff = await _world.FoodAsync("Teff", 367, 13, 73, 2.4m);
        var tilapia = await _world.FoodAsync("Tilapia", 96, 20, 0, 1.7m);
        var soy = await _world.FoodAsync("Soy chunks", 345, 52, 33, 0.5m);
        foreach (var (food, perKg) in new[] { (teff, 120m), (tilapia, 900m), (soy, 60m) })
            (await admin.PostAsJsonAsync("/api/admin/prices/prices", new { FoodId = food.Id, RegionCode = "ET-AA", Price = perKg, Quantity = 1, Unit = "kg", Confidence = "Observed" })).EnsureSuccessStatusCode();
        return (teff, tilapia, soy);
    }

    private static async Task<BudgetCheckDto> CheckAsync(HttpClient client, string query) =>
        (await client.GetFromJsonAsync<BudgetCheckDto>($"/api/MealPlans/budget-check?{query}"))!;

    private static async Task PutAsync<T>(HttpClient client, string path, T body)
    {
        var response = await client.PutAsJsonAsync(path, body);
        response.IsSuccessStatusCode.Should().BeTrue(await response.Content.ReadAsStringAsync());
    }
}
