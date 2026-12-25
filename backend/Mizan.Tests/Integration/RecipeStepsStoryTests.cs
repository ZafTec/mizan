using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using Mizan.Application.Commands;
using Mizan.Application.Queries;
using Xunit;

namespace Mizan.Tests.Integration;

/// <summary>#360, #361: a recipe's method is steps a person can cook from and change on their own.</summary>
[Collection("ApiIntegration")]
public class RecipeStepsStoryTests(ApiTestFixture fixture)
{
    [Fact]
    public async Task ACopiedMethod_ShowsAsNumberedSteps_WithTheirPartsAmountsAndTimes()
    {
        var client = await PersonAsync();
        var id = await CreateAsync(client, new
        {
            instructions = "1. Boil the chickpeas for 10 to 12 minutes.\n2. Season with salt.\nsauce: Fry the garlic in the oil. (est.)\nStorage: keeps 3 days in the fridge",
        });

        var detail = await DetailAsync(client, id);
        detail.Steps.Select(s => (s.Section, s.Text, s.Estimated)).Should().Equal(
            (null, "Boil the chickpeas for 10 to 12 minutes.", false),
            (null, "Season with salt.", false),
            ("Sauce", "Fry the garlic in the oil.", true));
        detail.Steps[0].Timers.Should().Equal(new RecipeStepTimerDto(600, "10 to 12 minutes"));
        detail.Steps[0].Ingredients.Should().Equal(new RecipeStepIngredientDto("Chickpeas", "500 g"));
        detail.Steps[1].Ingredients.Should().BeEmpty("salt is to taste");
        detail.Steps[2].Ingredients.Should().Equal(new RecipeStepIngredientDto("Olive oil", "3 tbsp"), new RecipeStepIngredientDto("Garlic", "2 cloves"));
        detail.Notes.Should().Equal("Storage: keeps 3 days in the fridge");
    }

    [Fact]
    public async Task TheOwnerChangesTheSteps_AndNothingElseAboutTheRecipeChanges()
    {
        var client = await PersonAsync();
        var id = await CreateAsync(client, new
        {
            steps = new object[] { new { text = "Boil the chickpeas." }, new { text = "Fry the garlic.", section = "Sauce" } },
            notes = new[] { "Keeps 3 days." },
        });
        var before = await DetailAsync(client, id);
        before.Steps.Should().HaveCount(2);

        // By its slug, as the page knows it.
        var saved = await client.PutAsJsonAsync($"/api/Recipes/{before.Slug}/steps", new
        {
            steps = new object[]
            {
                new { text = "Fry the garlic.", section = "Sauce" },
                new { text = "Add the chickpeas.", section = "Assembly", estimated = true },
            },
        });
        saved.StatusCode.Should().Be(HttpStatusCode.OK, await saved.Content.ReadAsStringAsync());
        (await saved.Content.ReadFromJsonAsync<SetRecipeStepsResult>())!.StepCount.Should().Be(2);

        var after = await DetailAsync(client, id);
        after.Steps.Select(s => (s.Section, s.Text, s.Estimated)).Should().Equal(("Sauce", "Fry the garlic.", false), ("Assembly", "Add the chickpeas.", true));
        after.Notes.Should().Equal("Keeps 3 days.");
        after.Should().BeEquivalentTo(before, options => options.Excluding(r => r.Steps).Excluding(r => r.Instructions).Excluding(r => r.UpdatedAt));

        // A change to the rest of the recipe that says nothing about the method keeps it; an empty one removes it.
        (await client.PutAsJsonAsync($"/api/Recipes/{id}", Body(new { }))).EnsureSuccessStatusCode();
        (await DetailAsync(client, id)).Instructions.Should().Be(after.Instructions);
        (await client.PutAsJsonAsync($"/api/Recipes/{id}/steps", new { steps = Array.Empty<object>(), notes = Array.Empty<string>() })).EnsureSuccessStatusCode();
        (await DetailAsync(client, id)).Instructions.Should().BeNull();
    }

    [Fact]
    public async Task OnlyTheOwnerChangesTheSteps()
    {
        var owner = await PersonAsync();
        var id = await CreateAsync(owner, new { isPublic = true, steps = new object[] { new { text = "Boil." } } });

        var refused = await (await PersonAsync()).PutAsJsonAsync($"/api/Recipes/{id}/steps", new { steps = new object[] { new { text = "Burn." } } });
        refused.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await DetailAsync(owner, id)).Steps.Should().ContainSingle(s => s.Text == "Boil.");
        (await owner.PutAsJsonAsync($"/api/Recipes/{Guid.NewGuid()}/steps", new { steps = Array.Empty<object>() })).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Theory]
    [InlineData("", null)]
    [InlineData("Sauce:", null)]
    [InlineData("Mix.", "Notes")]
    public async Task AStepThatIsNoStep_IsRefused(string text, string? section)
    {
        var client = await PersonAsync();
        var id = await CreateAsync(client, new { });
        (await client.PutAsJsonAsync($"/api/Recipes/{id}/steps", new { steps = new[] { new { text, section } } })).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await client.PutAsJsonAsync($"/api/Recipes/{id}/steps", new { })).StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    private async Task<HttpClient> PersonAsync()
    {
        var userId = Guid.NewGuid();
        var email = $"steps-{userId:N}@example.com";
        await fixture.SeedUserAsync(userId, email);
        return fixture.CreateAuthenticatedClient(userId, email);
    }

    private static Dictionary<string, object?> Body(object method)
    {
        var body = new Dictionary<string, object?>
        {
            ["title"] = "Garbanzos",
            ["servings"] = 4,
            ["ingredients"] = new object[]
            {
                new { ingredientText = "500 g chickpeas" },
                new { ingredientText = "salt to taste" },
                new { ingredientText = "Sauce: 3 tbsp olive oil" },
                new { ingredientText = "Sauce: 2 cloves garlic" },
            },
        };
        foreach (var property in method.GetType().GetProperties()) body[property.Name] = property.GetValue(method);
        return body;
    }

    private static async Task<Guid> CreateAsync(HttpClient client, object method)
    {
        var response = await client.PostAsJsonAsync("/api/Recipes", Body(method));
        response.StatusCode.Should().Be(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<CreateRecipeResult>())!.Id;
    }

    private static async Task<RecipeDetailDto> DetailAsync(HttpClient client, Guid id) =>
        (await client.GetFromJsonAsync<RecipeDetailDto>($"/api/Recipes/{id}"))!;
}
