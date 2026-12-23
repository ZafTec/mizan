using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Mizan.Application.Common;
using Mizan.Application.Queries;
using Mizan.Infrastructure.Data;
using Xunit;

namespace Mizan.Tests.Integration;

[Collection("ApiIntegration")]
public class RecipesControllerTests(ApiTestFixture fixture)
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task UserCanPromoteUpdateAndDeleteRecipe_ThroughBrowserOrMcp(bool service)
    {
        await fixture.ResetDatabaseAsync();
        var userId = Guid.NewGuid();
        var email = $"chef-{userId:N}@example.com";
        await fixture.SeedUserAsync(userId, email);
        var food = await fixture.SeedFoodAsync("Chicken Breast", 165m, 31m, 0m, 3.6m);
        using var client = Client(userId, email, service);
        var day = DateOnly.FromDateTime(DateTime.UtcNow);
        for (var i = 0; i < 2; i++)
        {
            var logged = await client.PostAsJsonAsync("/api/Nutrition/log", new { foodId = food.Id, entryDate = day, mealType = "LUNCH", servings = 1 });
            logged.EnsureSuccessStatusCode();
        }
        var promoted = await client.PostAsJsonAsync("/api/Recipes/promote", new { entryDate = day, mealType = "lunch", title = "Chicken Bowl" });
        promoted.StatusCode.Should().Be(HttpStatusCode.Created);
        var id = (await promoted.Content.ReadFromJsonAsync<PromotionResponse>())!.RecipeId;

        var detail = await client.GetFromJsonAsync<RecipeDetailDto>($"/api/Recipes/{id}");
        detail!.Title.Should().Be("Chicken Bowl");
        detail.Nutrition!.CaloriesPerServing.Should().Be(330);
        detail.Ingredients.Should().HaveCount(2).And.OnlyContain(i => i.Unit == "g" && i.Amount == 100);

        var updated = await client.PutAsJsonAsync($"/api/Recipes/{id}", new
        {
            id,
            title = "Updated Bowl",
            servings = 3,
            isPublic = true,
            instructions = "Cook, then serve",
            ingredients = new[] { new { foodId = food.Id, ingredientText = "Chicken Breast", amount = 300, unit = "g" } }
        });
        updated.StatusCode.Should().Be(HttpStatusCode.OK);
        var search = await client.GetFromJsonAsync<PagedResult<RecipeDto>>("/api/Recipes?searchTerm=updated");
        search!.Items.Should().Contain(r => r.Id == id);

        using var anonymous = fixture.CreateClient();
        (await anonymous.GetAsync($"/api/Recipes/{id}")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await client.DeleteAsync($"/api/Recipes/{id}")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await client.GetAsync($"/api/Recipes/{id}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task UnmeasuredNotesAreExcludedFromNutritionAndLogging_WhileUnlinkedMeasuredLinesBlock()
    {
        await fixture.ResetDatabaseAsync();
        var userId = Guid.NewGuid();
        var email = $"import-{userId:N}@example.com";
        await fixture.SeedUserAsync(userId, email);
        var food = await fixture.SeedFoodAsync("Chicken Breast", 165m, 31m, 0m, 3.6m);
        using var client = fixture.CreateAuthenticatedClient(userId, email);
        var day = DateOnly.FromDateTime(DateTime.UtcNow);
        for (var i = 0; i < 2; i++)
            (await client.PostAsJsonAsync("/api/Nutrition/log", new { foodId = food.Id, entryDate = day, mealType = "LUNCH", servings = 1 })).EnsureSuccessStatusCode();
        var promoted = await client.PostAsJsonAsync("/api/Recipes/promote", new { entryDate = day, mealType = "lunch", title = "Imported Bowl" });
        promoted.StatusCode.Should().Be(HttpStatusCode.Created);
        var id = (await promoted.Content.ReadFromJsonAsync<PromotionResponse>())!.RecipeId;

        (await client.PutAsJsonAsync($"/api/Recipes/{id}", new
        {
            id,
            title = "Imported Bowl",
            servings = 2,
            isPublic = false,
            ingredients = new object[]
            {
                new { foodId = food.Id, ingredientText = "400g chicken", amount = 400, unit = "g" },
                new { ingredientText = "salt, pepper, paprika" }
            }
        })).EnsureSuccessStatusCode();

        var detail = await client.GetFromJsonAsync<RecipeDetailDto>($"/api/Recipes/{id}");
        detail!.Nutrition!.CaloriesPerServing.Should().Be(330);
        detail.UnmeasuredIngredients.Should().Equal("salt, pepper, paprika");
        detail.UnresolvedIngredients.Should().BeEmpty();
        // Each measured line says what it adds, so the page can show it beside the grams (#306).
        detail.Ingredients[0].Grams.Should().Be(400);
        detail.Ingredients[0].Calories.Should().Be(660);
        detail.Ingredients[0].ProteinGrams.Should().Be(124);
        detail.Ingredients[1].Calories.Should().BeNull();

        var logDay = day.AddDays(-1);
        (await client.PostAsJsonAsync("/api/Nutrition/log", new { recipeId = id, entryDate = logDay, mealType = "DINNER", servings = 1 }))
            .StatusCode.Should().BeOneOf(HttpStatusCode.OK, HttpStatusCode.Created);
        var daily = await client.GetFromJsonAsync<DailyNutritionResult>($"/api/Nutrition/daily?date={logDay:yyyy-MM-dd}");
        daily!.TotalCalories.Should().Be(detail.Nutrition.CaloriesPerServing);

        (await client.PutAsJsonAsync($"/api/Recipes/{id}", new
        {
            id,
            title = "Imported Bowl",
            servings = 2,
            isPublic = false,
            ingredients = new object[]
            {
                new { foodId = food.Id, ingredientText = "400g chicken", amount = 400, unit = "g" },
                new { ingredientText = "1 lemon (50g)", amount = 50, unit = "g" }
            }
        })).EnsureSuccessStatusCode();

        detail = await client.GetFromJsonAsync<RecipeDetailDto>($"/api/Recipes/{id}");
        detail!.Nutrition.Should().BeNull();
        detail.UnresolvedIngredients.Should().Equal("1 lemon (50g)");
        var refused = await client.PostAsJsonAsync("/api/Nutrition/log", new { recipeId = id, entryDate = logDay, mealType = "DINNER", servings = 1 });
        refused.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await refused.Content.ReadAsStringAsync()).Should().Contain("1 lemon (50g)");
    }

    /// <summary>
    /// #215: a recipe copied from a video has stated nutrition and ingredients with no foods yet. The
    /// stated values stand in, labelled retained, until every measured line is linked; then the sum
    /// replaces them.
    /// </summary>
    [Fact]
    public async Task ARecipeWithStatedNutrition_ShowsItUntilItsIngredientsCanBeSummed()
    {
        await fixture.ResetDatabaseAsync();
        var userId = Guid.NewGuid();
        var email = $"stated-{userId:N}@example.com";
        await fixture.SeedUserAsync(userId, email);
        var steak = await fixture.SeedFoodAsync("Top round steak", 150m, 26m, 0m, 4.5m);
        using var client = fixture.CreateAuthenticatedClient(userId, email);

        var created = await client.PostAsJsonAsync("/api/Recipes", new
        {
            title = "Chipotle Steak Alfredo",
            servings = 10,
            ingredients = new object[]
            {
                new { ingredientText = "1700 g lean top round", amount = 1700, unit = "g" },
                new { ingredientText = "garlic salt to taste" },
            },
            statedNutritionPerServing = new { calories = 500, proteinGrams = 50, carbsGrams = 40, fatGrams = 16 },
        });

        created.StatusCode.Should().Be(HttpStatusCode.Created);
        var id = (await created.Content.ReadFromJsonAsync<Mizan.Application.Commands.CreateRecipeResult>())!.Id;
        var detail = await client.GetFromJsonAsync<RecipeDetailDto>($"/api/Recipes/{id}");
        detail!.NutritionSource.Should().Be("retained");
        detail.Nutrition!.CaloriesPerServing.Should().Be(500);
        detail.Nutrition.ProteinGrams.Should().Be(50);
        detail.UnresolvedIngredients.Should().Equal("1700 g lean top round");

        (await client.PutAsJsonAsync($"/api/Recipes/{id}", new
        {
            id,
            title = "Chipotle Steak Alfredo",
            servings = 10,
            isPublic = false,
            ingredients = new object[]
            {
                new { foodId = steak.Id, ingredientText = "1700 g lean top round", amount = 1700, unit = "g" },
                new { ingredientText = "garlic salt to taste" },
            },
        })).EnsureSuccessStatusCode();

        detail = await client.GetFromJsonAsync<RecipeDetailDto>($"/api/Recipes/{id}");
        detail!.NutritionSource.Should().Be("calculated");
        detail.Nutrition!.CaloriesPerServing.Should().Be(255);
    }

    /// <summary>
    /// #239: the stated nutrition is the creator's word for a serving, so an edit to the ingredient
    /// text or the servings keeps it. Only new values or a clear change it.
    /// </summary>
    [Fact]
    public async Task AnIngredientEdit_KeepsTheStatedNutrition_UntilThePersonChangesOrClearsIt()
    {
        await fixture.ResetDatabaseAsync();
        var userId = Guid.NewGuid();
        var email = $"stated-edit-{userId:N}@example.com";
        await fixture.SeedUserAsync(userId, email);
        using var client = fixture.CreateAuthenticatedClient(userId, email);

        var created = await client.PostAsJsonAsync("/api/Recipes", new
        {
            title = "Chipotle Steak Alfredo",
            servings = 10,
            ingredients = new object[] { new { ingredientText = "1700 g lean top round", amount = 1700, unit = "g" } },
            statedNutritionPerServing = new { calories = 500, proteinGrams = 50, carbsGrams = 40, fatGrams = 16 },
        });
        created.StatusCode.Should().Be(HttpStatusCode.Created);
        var id = (await created.Content.ReadFromJsonAsync<Mizan.Application.Commands.CreateRecipeResult>())!.Id;

        object Edit(string text, int servings, object? stated = null, bool clear = false) => new
        {
            id,
            title = "Chipotle Steak Alfredo",
            servings,
            isPublic = false,
            ingredients = new object[] { new { ingredientText = text, amount = 1700, unit = "g" }, new { ingredientText = "garlic salt to taste" } },
            statedNutritionPerServing = stated,
            clearStatedNutrition = clear,
        };

        (await client.PutAsJsonAsync($"/api/Recipes/{id}", Edit("1.7 kg lean top round, sliced", 8))).EnsureSuccessStatusCode();
        var detail = await client.GetFromJsonAsync<RecipeDetailDto>($"/api/Recipes/{id}");
        detail!.NutritionSource.Should().Be("retained");
        detail.Nutrition!.CaloriesPerServing.Should().Be(500, "an edit to the lines or the servings keeps what the creator stated");

        (await client.PutAsJsonAsync($"/api/Recipes/{id}", Edit("1.7 kg lean top round, sliced", 8, new { calories = 520, proteinGrams = 52, carbsGrams = 40, fatGrams = 17 })))
            .EnsureSuccessStatusCode();
        (await client.GetFromJsonAsync<RecipeDetailDto>($"/api/Recipes/{id}"))!.Nutrition!.CaloriesPerServing.Should().Be(520);

        var both = await client.PutAsJsonAsync($"/api/Recipes/{id}", Edit("x", 8, new { calories = 1, proteinGrams = 0, carbsGrams = 0, fatGrams = 0 }, clear: true));
        both.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        (await client.PutAsJsonAsync($"/api/Recipes/{id}", Edit("1.7 kg lean top round, sliced", 8, clear: true))).EnsureSuccessStatusCode();
        detail = await client.GetFromJsonAsync<RecipeDetailDto>($"/api/Recipes/{id}");
        detail!.Nutrition.Should().BeNull("the person cleared it and the lines cannot be summed");
    }

    /// <summary>
    /// #242: recipes are found by ingredient, filtered by macros, protein per calorie and time, and
    /// sorted by any of them over every match. A recipe with stated nutrition counts like one whose
    /// nutrition is summed; one with no nutrition never passes a nutrition filter and sorts last.
    /// </summary>
    [Fact]
    public async Task RecipesAreFilteredAndSortedByMacrosProteinPerCalorieAndTime_StatedNutritionIncluded()
    {
        await fixture.ResetDatabaseAsync();
        var userId = Guid.NewGuid();
        var email = $"sorter-{userId:N}@example.com";
        await fixture.SeedUserAsync(userId, email);
        var chicken = await fixture.SeedFoodAsync("Chicken breast", 165m, 31m, 0m, 3.6m);
        var rice = await fixture.SeedFoodAsync("White rice", 130m, 2.7m, 28m, 0.3m);
        using var client = fixture.CreateAuthenticatedClient(userId, email);

        async Task<Guid> Create(object body)
        {
            var response = await client.PostAsJsonAsync("/api/Recipes", body);
            response.StatusCode.Should().Be(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
            return (await response.Content.ReadFromJsonAsync<Mizan.Application.Commands.CreateRecipeResult>())!.Id;
        }

        // Summed: 200 g chicken a serving, 330 kcal and 62 g protein, 75% of calories from protein. 25 minutes.
        var grilled = await Create(new
        {
            title = "Grilled chicken",
            servings = 1,
            prepTimeMinutes = 10,
            cookTimeMinutes = 15,
            ingredients = new object[] { new { foodId = chicken.Id, ingredientText = "200 g chicken breast", amount = 200, unit = "g" } },
        });
        // Summed: 300 g rice a serving, 390 kcal and 8.1 g protein. 20 minutes.
        var plainRice = await Create(new
        {
            title = "Plain rice",
            servings = 1,
            cookTimeMinutes = 20,
            ingredients = new object[] { new { foodId = rice.Id, ingredientText = "300 g white rice", amount = 300, unit = "g" } },
        });
        // Stated by its creator: 500 kcal and 50 g protein, 40% from protein. 45 minutes.
        var alfredo = await Create(new
        {
            title = "Chipotle steak alfredo",
            servings = 10,
            prepTimeMinutes = 15,
            cookTimeMinutes = 30,
            ingredients = new object[] { new { ingredientText = "1700 g lean top round", amount = 1700, unit = "g" } },
            statedNutritionPerServing = new { calories = 500, proteinGrams = 50, carbsGrams = 40, fatGrams = 16 },
        });
        // No nutrition and no time.
        var mystery = await Create(new { title = "Grandma's stew", servings = 4, ingredients = new object[] { new { ingredientText = "a bit of everything" } } });

        async Task<List<Guid>> Ids(string query) =>
            (await client.GetFromJsonAsync<PagedResult<RecipeDto>>($"/api/Recipes?includePublic=false&{query}"))!.Items.Select(r => r.Id).ToList();

        (await Ids("searchTerm=top%20round")).Should().Equal(new[] { alfredo }, "search reads the ingredient lines too");
        (await Ids("minProtein=40")).Should().BeEquivalentTo([grilled, alfredo]);
        (await Ids("maxCalories=450")).Should().BeEquivalentTo([grilled, plainRice], "the stew has no nutrition, so it never passes");
        (await Ids("minProteinCalorieRatio=40")).Should().BeEquivalentTo([grilled, alfredo]);
        (await Ids("minCarbs=30&maxFat=20")).Should().BeEquivalentTo([plainRice, alfredo]);
        (await Ids("sortBy=protein")).Should().Equal(grilled, alfredo, plainRice, mystery);
        (await Ids("sortBy=calories")).Should().Equal(grilled, plainRice, alfredo, mystery);
        (await Ids("sortBy=calories&sortOrder=desc")).Should().Equal(alfredo, plainRice, grilled, mystery);
        (await Ids("sortBy=proteinCalorieRatio&maxTotalMinutes=30")).Should().Equal(grilled, plainRice);
        (await Ids("sortBy=totalTime")).Should().Equal(plainRice, grilled, alfredo, mystery);

        // Paging counts every match, not the page.
        var page = (await client.GetFromJsonAsync<PagedResult<RecipeDto>>("/api/Recipes?includePublic=false&sortBy=protein&pageSize=2&page=2"))!;
        page.TotalCount.Should().Be(4);
        page.Items.Select(r => r.Id).Should().Equal(plainRice, mystery);
        page.Items[0].Nutrition!.ProteinGrams.Should().Be(8.1m);

        // #243: the date added and the date edited show on the recipe, and sort and filter the list.
        using (var scope = fixture.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<MizanDbContext>();
            foreach (var (id, added, edited) in new[]
            {
                (grilled, new DateTime(2026, 9, 1, 12, 0, 0, DateTimeKind.Utc), new DateTime(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc)),
                (plainRice, new DateTime(2026, 10, 1, 12, 0, 0, DateTimeKind.Utc), new DateTime(2026, 10, 1, 12, 0, 0, DateTimeKind.Utc)),
                (alfredo, new DateTime(2026, 11, 1, 12, 0, 0, DateTimeKind.Utc), new DateTime(2026, 11, 2, 12, 0, 0, DateTimeKind.Utc)),
                (mystery, new DateTime(2026, 11, 15, 12, 0, 0, DateTimeKind.Utc), new DateTime(2026, 11, 15, 12, 0, 0, DateTimeKind.Utc)),
            })
            {
                var recipe = await db.Recipes.FindAsync(id);
                recipe!.CreatedAt = added;
                recipe.UpdatedAt = edited;
            }
            await db.SaveChangesAsync();
            // Written behind the API's back, so the cached lists are cleared as an edit would clear them.
            await scope.ServiceProvider.GetRequiredService<Microsoft.Extensions.Caching.Hybrid.HybridCache>().RemoveByTagAsync(CacheTags.Recipes);
        }

        (await Ids("addedFrom=2026-10-01&addedTo=2026-11-01")).Should().BeEquivalentTo([plainRice, alfredo], "both ends are whole days");
        (await Ids("editedFrom=2026-11-02")).Should().BeEquivalentTo([grilled, alfredo, mystery]);
        (await Ids("sortBy=updatedAt&sortOrder=desc")).Should().Equal(grilled, mystery, alfredo, plainRice);
        (await Ids("sortBy=createdAt&sortOrder=asc&minProtein=40")).Should().Equal(grilled, alfredo);
        var detail = await client.GetFromJsonAsync<RecipeDetailDto>($"/api/Recipes/{grilled}");
        (detail!.CreatedAt, detail.UpdatedAt).Should().Be((new DateTime(2026, 9, 1, 12, 0, 0, DateTimeKind.Utc), new DateTime(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc)));
    }

    [Fact]
    public async Task StatedNutritionWhoseMacrosOutweighItsCalories_IsRefused()
    {
        await fixture.ResetDatabaseAsync();
        var userId = Guid.NewGuid();
        var email = $"stated-bad-{userId:N}@example.com";
        await fixture.SeedUserAsync(userId, email);
        using var client = fixture.CreateAuthenticatedClient(userId, email);

        var refused = await client.PostAsJsonAsync("/api/Recipes", new
        {
            title = "Swapped numbers",
            servings = 2,
            ingredients = new object[] { new { ingredientText = "pasta" } },
            statedNutritionPerServing = new { calories = 50, proteinGrams = 500, carbsGrams = 40, fatGrams = 16 },
        });

        refused.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await refused.Content.ReadAsStringAsync()).Should().Contain("more energy than the calories");
    }

    [Fact]
    public async Task APersonWritesOutARecipe_AndItsNutritionIsSummedFromTheIngredients()
    {
        await fixture.ResetDatabaseAsync();
        var id = Guid.NewGuid();
        var email = $"writer-{id:N}@example.com";
        await fixture.SeedUserAsync(id, email);
        var rice = await fixture.SeedFoodAsync("Rice", 130m, 2.7m, 28m, 0.3m);
        var chicken = await fixture.SeedFoodAsync("Chicken Breast", 165m, 31m, 0m, 3.6m);
        using var client = fixture.CreateAuthenticatedClient(id, email);

        var response = await client.PostAsJsonAsync("/api/Recipes", new
        {
            title = "Chicken and rice",
            servings = 2,
            ingredients = new object[]
            {
                new { ingredientText = "200 g chicken breast", foodId = chicken.Id, amount = 200, unit = "g" },
                new { ingredientText = "300 g cooked rice", foodId = rice.Id, amount = 300, unit = "g" },
                new { ingredientText = "salt to taste" },
            },
        });

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var created = (await response.Content.ReadFromJsonAsync<CreatedRecipe>())!;
        var detail = await client.GetFromJsonAsync<RecipeDetailDto>($"/api/Recipes/{created.Id}");
        detail!.Title.Should().Be("Chicken and rice");
        detail.IsOwner.Should().BeTrue();
        detail.NutritionSource.Should().Be("calculated");
        detail.Nutrition!.CaloriesPerServing.Should().Be(360); // (330 + 390) / 2
        detail.UnmeasuredIngredients.Should().Equal("salt to taste");

        var noIngredients = await client.PostAsJsonAsync("/api/Recipes", new { title = "Empty", servings = 1 });
        noIngredients.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task ARecipeCannotBeWrittenWithAnotherPersonsPrivateFood()
    {
        await fixture.ResetDatabaseAsync();
        var owner = Guid.NewGuid();
        var other = Guid.NewGuid();
        await fixture.SeedUserAsync(owner, $"owner-{owner:N}@example.com");
        await fixture.SeedUserAsync(other, $"other-{other:N}@example.com");
        var privateFood = await fixture.SeedFoodAsync("Secret sauce", 100m, 1m, 10m, 5m);
        using (var scope = fixture.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<MizanDbContext>();
            (await db.Foods.FindAsync(privateFood.Id))!.UserId = owner;
            await db.SaveChangesAsync();
        }
        using var client = fixture.CreateAuthenticatedClient(other, "other@example.com");

        var response = await client.PostAsJsonAsync("/api/Recipes", new
        {
            title = "Borrowed",
            servings = 1,
            ingredients = new[] { new { ingredientText = "50 g sauce", foodId = privateFood.Id, amount = 50, unit = "g" } },
        });

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await fixture.GetRecipesByUserId(other)).Should().BeEmpty();
    }

    [Fact]
    public async Task PrivateRecipeCannotBeReadFavoritedLoggedOrEditedByAnotherUser()
    {
        await fixture.ResetDatabaseAsync();
        var ownerId = Guid.NewGuid();
        var otherId = Guid.NewGuid();
        await fixture.SeedUserAsync(ownerId, $"owner-{ownerId}@example.com");
        await fixture.SeedUserAsync(otherId, $"other-{otherId}@example.com");
        var recipe = await fixture.SeedRecipeAsync(ownerId, "Private meal", "Mine", 1, 0);
        var food = await fixture.SeedFoodAsync("Rice", 130, 3, 28, 0);
        using var client = fixture.CreateAuthenticatedClient(otherId, $"other-{otherId}@example.com");

        (await client.GetAsync($"/api/Recipes/{recipe.Id}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await client.PostAsJsonAsync($"/api/Recipes/{recipe.Id}/favorite", new { })).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await client.PostAsJsonAsync("/api/Nutrition/log", new { recipeId = recipe.Id, entryDate = "2026-09-02" })).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await client.GetFromJsonAsync<PagedResult<RecipeDto>>("/api/Recipes?favoritesOnly=true"))!.Items.Should().BeEmpty();
        var updated = await client.PutAsJsonAsync($"/api/Recipes/{recipe.Id}", new
        {
            id = recipe.Id,
            title = "Hack",
            servings = 1,
            ingredients = new[] { new { foodId = food.Id, ingredientText = "Rice", amount = 100, unit = "g" } }
        });
        updated.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    private HttpClient Client(Guid id, string email, bool service)
    {
        if (!service) return fixture.CreateAuthenticatedClient(id, email);
        var client = fixture.CreateClient();
        client.DefaultRequestHeaders.Add("X-Api-Key", "test-api-key");
        client.DefaultRequestHeaders.Add("X-Impersonate-User", id.ToString());
        return client;
    }

    private sealed record PromotionResponse(Guid RecipeId);
    private sealed record CreatedRecipe(Guid Id, string Title);
}
