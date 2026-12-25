using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Mizan.Application.Commands;
using Mizan.Application.Queries;
using Mizan.Infrastructure.Data;
using Mizan.Infrastructure.Migrations;
using Xunit;

namespace Mizan.Tests.Integration;

/// <summary>
/// #355, #356, #357: a recipe copied from a video keeps its amounts, says where it comes from, and never shows
/// "To taste" for what the recipe measures.
/// </summary>
[Collection("ApiIntegration")]
public class RecipeSourcesAndLinesStoryTests(ApiTestFixture fixture)
{
    [Fact]
    public async Task LinesWrittenAsText_KeepTheirAmounts_AndTheAnswerNamesTheOnesThatNeedAFood()
    {
        var (client, _) = await PersonAsync();
        var chickpeas = await fixture.SeedFoodAsync("Chickpeas, canned", 164m, 8.9m, 27.4m, 2.6m);

        var response = await client.PostAsJsonAsync("/api/Recipes", new
        {
            title = "Espinacas con garbanzos",
            servings = 4,
            ingredients = new object[]
            {
                new { foodId = chickpeas.Id, ingredientText = "500 g chickpeas" },
                new { ingredientText = "Sofrito: 3 tbsp olive oil" },
                new { ingredientText = "Sofrito: 1 tsp cumin" },
                new { ingredientText = "salt to taste" },
            },
        });
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var created = (await response.Content.ReadFromJsonAsync<CreateRecipeResult>())!;
        created.UnresolvedIngredients.Should().Equal("Sofrito: 3 tbsp olive oil");

        var detail = await DetailAsync(client, created.Id);
        detail.Nutrition.Should().BeNull("the oil has nutrition nobody has linked yet");
        detail.UnresolvedIngredients.Should().Equal("Sofrito: 3 tbsp olive oil");
        detail.UnmeasuredIngredients.Should().Equal("Sofrito: 1 tsp cumin", "salt to taste");
        detail.Ingredients.Select(i => (i.Section, i.Name, i.Amount, i.Unit, i.Note)).Should().Equal(
            (null, "Chickpeas, canned", 500m, "g", null),
            ("Sofrito", "Olive oil", 3m, "tbsp", null),
            ("Sofrito", "Cumin", 1m, "tsp", null),
            (null, "Salt", null, "", "To taste"));
        detail.Ingredients[0].Calories.Should().Be(820);

        // Linking the oil with its grams is all that was missing.
        var oil = await fixture.SeedFoodAsync("Olive oil", 884m, 0m, 0m, 100m);
        var linked = await client.PutAsJsonAsync($"/api/Recipes/{created.Id}", new
        {
            id = created.Id,
            title = "Espinacas con garbanzos",
            servings = 4,
            ingredients = new object[]
            {
                new { foodId = chickpeas.Id, ingredientText = "500 g chickpeas", amount = 500, unit = "g" },
                new { foodId = oil.Id, ingredientText = "Sofrito: 3 tbsp olive oil", amount = 40, unit = "g" },
                new { ingredientText = "Sofrito: 1 tsp cumin" },
                new { ingredientText = "salt to taste" },
            },
        });
        (await linked.Content.ReadFromJsonAsync<UpdateRecipeResult>())!.UnresolvedIngredients.Should().BeEmpty();
        detail = await DetailAsync(client, created.Id);
        detail.NutritionSource.Should().Be("calculated");
        detail.Nutrition!.CaloriesPerServing.Should().Be(293.4m); // (820 + 353.6) / 4
        detail.Ingredients[1].Detail.Should().Be("3 tbsp");
    }

    [Fact]
    public async Task ARecipeSaysWhereItComesFrom_AndAnEditKeepsItUntilThePersonChangesIt()
    {
        var (client, _) = await PersonAsync();
        var response = await client.PostAsJsonAsync("/api/Recipes", Body(new object[]
        {
            new { url = "youtu.be/abc?si=shared", label = " Cooking from Spain " },
            new { url = "https://www.onceuponachef.com/recipes/beans.html" },
            new { url = "https://youtu.be/abc" },
        }));
        response.StatusCode.Should().Be(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        var id = (await response.Content.ReadFromJsonAsync<CreateRecipeResult>())!.Id;

        (await SourcesAsync(client, id)).Should().Equal(
            ("https://youtu.be/abc", "Cooking from Spain", "youtube", "YouTube"),
            ("https://www.onceuponachef.com/recipes/beans.html", null, "web", "onceuponachef.com"));

        (await client.PutAsJsonAsync($"/api/Recipes/{id}", Body(null))).EnsureSuccessStatusCode();
        (await SourcesAsync(client, id)).Should().HaveCount(2, "an edit that says nothing about the sources keeps them");

        (await client.PutAsJsonAsync($"/api/Recipes/{id}", Body(new object[] { new { url = "https://www.instagram.com/reel/1/" } }))).EnsureSuccessStatusCode();
        (await SourcesAsync(client, id)).Should().Equal(("https://www.instagram.com/reel/1/", null, "instagram", "Instagram"));

        var export = await client.GetFromJsonAsync<JsonElement>("/api/Profile/export");
        export.GetProperty("data").GetProperty("recipes")[0].GetProperty("sources")[0].GetProperty("url").GetString().Should().Be("https://www.instagram.com/reel/1/");

        (await client.PutAsJsonAsync($"/api/Recipes/{id}", Body(Array.Empty<object>()))).EnsureSuccessStatusCode();
        (await SourcesAsync(client, id)).Should().BeEmpty();
    }

    [Theory]
    [InlineData("javascript:alert(document.cookie)")]
    [InlineData("my grandmother")]
    [InlineData("")]
    public async Task ASourceThatIsNoWebAddress_IsRefused(string url)
    {
        var (client, _) = await PersonAsync();
        var refused = await client.PostAsJsonAsync("/api/Recipes", Body(new object[] { new { url } }));
        refused.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await refused.Content.ReadAsStringAsync()).Should().Contain("web address");
    }

    /// <summary>The descriptions imports wrote before there was a field: the link and its maker move out, the words stay.</summary>
    [Fact]
    public async Task LinksInSavedDescriptions_MoveToSources()
    {
        var (client, userId) = await PersonAsync();
        (string Before, string? After, (string Url, string? Label)[] Sources)[] saved =
        [
            ("From Cooking from Spain (@cookingfromspain), an iconic tapa from Sevilla. For four. Source: https://youtube.com/shorts/d-RPec0cA2g",
                "From Cooking from Spain (@cookingfromspain), an iconic tapa from Sevilla. For four.",
                [("https://youtube.com/shorts/d-RPec0cA2g", "Cooking from Spain (@cookingfromspain)")]),
            ("From dr.joeymunoz. Makes 4 servings. Source: https://www.instagram.com/reel/DhFyWjciok_/",
                "Makes 4 servings.", [("https://www.instagram.com/reel/DhFyWjciok_/", "dr.joeymunoz")]),
            ("Freezer-meal prep recipe. Source: https://docs.google.com/document/d/1Sf", "Freezer-meal prep recipe.",
                [("https://docs.google.com/document/d/1Sf", null)]),
            ("From Noah. Serves 2. Source: https://www.instagram.com/reel/Dcs7/ (same video also on YouTube as noah: https://youtube.com/shorts/fqc)",
                "Serves 2.", [("https://www.instagram.com/reel/Dcs7/", "Noah"), ("https://youtube.com/shorts/fqc", "Noah")]),
            ("From Dr. Amna. Source: https://youtu.be/x", "From Dr. Amna.", [("https://youtu.be/x", null)]),
            ("Source: https://youtu.be/y", null, [("https://youtu.be/y", null)]),
            ("My own soup. The source: my garden.", "My own soup. The source: my garden.", []),
        ];
        var ids = new List<Guid>();
        foreach (var recipe in saved)
        {
            var response = await client.PostAsJsonAsync("/api/Recipes", Body(null, recipe.Before));
            ids.Add((await response.Content.ReadFromJsonAsync<CreateRecipeResult>())!.Id);
        }

        using (var scope = fixture.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<MizanDbContext>();
            await using var transaction = await db.Database.BeginTransactionAsync();
#pragma warning disable EF1002
            await db.Database.ExecuteSqlRawAsync("CREATE TABLE _legacy_recipe_source_urls (id uuid, source_url text)");
            await db.Database.ExecuteSqlAsync($"INSERT INTO _legacy_recipe_source_urls VALUES ({ids[^1]}, 'https://example.com/kept')");
            await db.Database.ExecuteSqlRawAsync(RecipeSourceMotion.MoveSql.Replace("{", "{{").Replace("}", "}}"));
#pragma warning restore EF1002
            await transaction.CommitAsync();
        }

        using (var scope = fixture.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<MizanDbContext>();
            var moved = await db.Recipes.AsNoTracking().Include(r => r.Sources).Where(r => r.UserId == userId).ToDictionaryAsync(r => r.Id);
            for (var i = 0; i < saved.Length; i++)
            {
                moved[ids[i]].Description.Should().Be(saved[i].After);
                var expected = i == saved.Length - 1 ? [("https://example.com/kept", null)] : saved[i].Sources;
                moved[ids[i]].Sources.OrderBy(s => s.SortOrder).Select(s => (s.Url, s.Label)).Should().Equal(expected);
            }
        }
    }

    private static object Body(object[]? sources, string? description = null) => new
    {
        title = "Beans",
        description,
        servings = 2,
        ingredients = new[] { new { ingredientText = "salt" } },
        sources,
    };

    private static async Task<RecipeDetailDto> DetailAsync(HttpClient client, Guid id) =>
        (await client.GetFromJsonAsync<RecipeDetailDto>($"/api/Recipes/{id}"))!;

    private static async Task<List<(string, string?, string?, string?)>> SourcesAsync(HttpClient client, Guid id) =>
        (await DetailAsync(client, id)).Sources.Select(s => (s.Url, s.Label, s.Site, s.SiteName)).ToList();

    private async Task<(HttpClient Client, Guid UserId)> PersonAsync()
    {
        await fixture.ResetDatabaseAsync();
        var userId = Guid.NewGuid();
        var email = $"cook-{userId:N}@example.com";
        await fixture.SeedUserAsync(userId, email);
        return (fixture.CreateAuthenticatedClient(userId, email), userId);
    }
}
