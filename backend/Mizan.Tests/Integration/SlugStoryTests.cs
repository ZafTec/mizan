using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Mizan.Application.Commands;
using Mizan.Application.Queries;
using Mizan.Infrastructure.Data;
using Xunit;

namespace Mizan.Tests.Integration;

/// <summary>#278: pages name records by slug, never by id, and a link made before slugs keeps working.</summary>
[Collection("ApiIntegration")]
public class SlugStoryTests(ApiTestFixture fixture)
{
    [Fact]
    public async Task ARecipeIsOpenedByItsSlug_AnOldIdLinkStillWorks_AndRenamingKeepsTheAddress()
    {
        await fixture.ResetDatabaseAsync();
        var userId = Guid.NewGuid();
        var email = $"slug-{userId:N}@example.com";
        await fixture.SeedUserAsync(userId, email);
        using var client = fixture.CreateAuthenticatedClient(userId, email);

        var first = await CreateRecipeAsync(client, "Chipotle Steak Alfredo");
        var second = await CreateRecipeAsync(client, "Chipotle Steak Alfredo");

        first.Slug.Should().Be("chipotle-steak-alfredo");
        second.Slug.Should().MatchRegex("^chipotle-steak-alfredo-[a-z0-9]{6}$", "two recipes never share an address");

        var bySlug = await client.GetFromJsonAsync<RecipeDetailDto>($"/api/Recipes/{first.Slug}");
        bySlug!.Id.Should().Be(first.Id);
        var byId = await client.GetFromJsonAsync<RecipeDetailDto>($"/api/Recipes/{first.Id}");
        byId!.Slug.Should().Be(first.Slug, "an old link by id finds the slug to move to");
        (await client.GetFromJsonAsync<RecipeDetailDto>("/api/Recipes/CHIPOTLE-STEAK-ALFREDO"))!.Id.Should().Be(first.Id);

        (await client.PutAsJsonAsync($"/api/Recipes/{first.Id}", new
        {
            id = first.Id,
            title = "Smoky steak pasta",
            servings = 10,
            isPublic = false,
            ingredients = new object[] { new { ingredientText = "1700 g lean top round" } },
        })).EnsureSuccessStatusCode();
        var renamed = await client.GetFromJsonAsync<RecipeDetailDto>($"/api/Recipes/{first.Slug}");
        renamed!.Title.Should().Be("Smoky steak pasta");
        renamed.Slug.Should().Be(first.Slug, "a shared link keeps working after a rename");

        (await client.GetAsync("/api/Recipes/no-such-recipe")).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task ASlugGrantsNothing_SomeoneElsesPrivateRecipeStaysClosed()
    {
        await fixture.ResetDatabaseAsync();
        var ownerId = Guid.NewGuid();
        var ownerEmail = $"owner-{ownerId:N}@example.com";
        await fixture.SeedUserAsync(ownerId, ownerEmail);
        using var owner = fixture.CreateAuthenticatedClient(ownerId, ownerEmail);
        var strangerId = Guid.NewGuid();
        var strangerEmail = $"stranger-{strangerId:N}@example.com";
        await fixture.SeedUserAsync(strangerId, strangerEmail);
        using var stranger = fixture.CreateAuthenticatedClient(strangerId, strangerEmail);

        var recipe = await CreateRecipeAsync(owner, "Grandma's secret stew");

        (await stranger.GetAsync($"/api/Recipes/{recipe.Slug}")).StatusCode.Should().NotBe(HttpStatusCode.OK);
        (await stranger.GetAsync($"/api/Recipes/{recipe.Id}")).StatusCode.Should().NotBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task APlanAndItsListAreNamedBySlug_AndTheAdminOpensAPersonByTheirs()
    {
        await fixture.ResetDatabaseAsync();
        var adminId = Guid.NewGuid();
        var adminEmail = $"admin-{adminId:N}@example.com";
        await fixture.SeedUserAsync(adminId, adminEmail, role: "admin");
        using var admin = fixture.CreateAuthenticatedClient(adminId, adminEmail, "admin");

        var plan = await (await admin.PostAsJsonAsync("/api/MealPlans", new
        {
            name = "Week of Dec 14",
            startDate = DateOnly.FromDateTime(DateTime.UtcNow).ToString("yyyy-MM-dd"),
            durationDays = 7,
            entries = Array.Empty<object>(),
            prepSessions = Array.Empty<object>(),
        })).Content.ReadFromJsonAsync<JsonElement>();
        var planSlug = plan.GetProperty("slug").GetString();
        planSlug.Should().Be("week-of-dec-14");
        var detail = await admin.GetFromJsonAsync<JsonElement>($"/api/MealPlans/{planSlug}");
        detail.GetProperty("id").GetGuid().Should().Be(plan.GetProperty("id").GetGuid());

        var listId = await (await admin.PostAsJsonAsync("/api/ShoppingLists", new { name = "Saturday market" }))
            .Content.ReadFromJsonAsync<Guid>();
        var list = await admin.GetFromJsonAsync<JsonElement>($"/api/ShoppingLists/{listId}");
        var listSlug = list.GetProperty("slug").GetString();
        listSlug.Should().Be("saturday-market");
        (await admin.GetFromJsonAsync<JsonElement>($"/api/ShoppingLists/{listSlug}")).GetProperty("id").GetGuid().Should().Be(listId);

        var me = await admin.GetFromJsonAsync<JsonElement>($"/api/admin/users/{adminId}");
        var userSlug = me.GetProperty("user").GetProperty("slug").GetString();
        userSlug.Should().NotBeNullOrEmpty();
        (await admin.GetFromJsonAsync<JsonElement>($"/api/admin/users/{userSlug}"))
            .GetProperty("user").GetProperty("id").GetGuid().Should().Be(adminId);
    }

    [Fact]
    public async Task RecordsFromBeforeSlugsGetOneAfterTheMigration_WithoutLookingEdited()
    {
        await fixture.ResetDatabaseAsync();
        var userId = Guid.NewGuid();
        var email = $"backfill-{userId:N}@example.com";
        await fixture.SeedUserAsync(userId, email);
        using var client = fixture.CreateAuthenticatedClient(userId, email);
        var recipe = await CreateRecipeAsync(client, "Shiro wat");

        using var scope = fixture.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<MizanDbContext>();
        await db.Database.ExecuteSqlRawAsync("UPDATE recipes SET slug = '', updated_at = '2026-01-02T03:04:05Z' WHERE id = {0}", recipe.Id);

        (await SlugBackfill.FillAsync(db)).Should().BeGreaterThan(0);
        (await SlugBackfill.FillAsync(db)).Should().Be(0, "a later deploy finds nothing to do");

        var row = await db.Recipes.AsNoTracking().SingleAsync(r => r.Id == recipe.Id);
        row.Slug.Should().Be("shiro-wat");
        row.UpdatedAt.Should().Be(new DateTime(2026, 1, 2, 3, 4, 5, DateTimeKind.Utc), "filling a slug is not an edit");
    }

    private static async Task<CreateRecipeResult> CreateRecipeAsync(HttpClient client, string title)
    {
        var response = await client.PostAsJsonAsync("/api/Recipes", new
        {
            title,
            servings = 2,
            ingredients = new object[] { new { ingredientText = "salt to taste" } },
        });
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        return (await response.Content.ReadFromJsonAsync<CreateRecipeResult>())!;
    }
}
