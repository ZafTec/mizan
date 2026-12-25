using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using Mizan.Contracts.Admin;
using Mizan.Contracts.Prices;
using Mizan.Domain.Entities;
using Xunit;
using static Mizan.Tests.Integration.PlanningWorld;

namespace Mizan.Tests.Integration;

/// <summary>An administrator sees why a source failed and acts on it, and finds the prices that went old (#345, #346).</summary>
[Collection("ApiIntegration")]
public class PriceFailureStoryTests
{
    private readonly ApiTestFixture _fixture;
    private readonly PlanningWorld _world;

    public PriceFailureStoryTests(ApiTestFixture fixture)
    {
        _fixture = fixture;
        _world = new PlanningWorld(fixture);
    }

    [Fact]
    public async Task ARefusedSourceSaysWhy_CanBeAllowedPastRobots_AndStaysDismissedUntilItFailsAgain()
    {
        await _fixture.ResetDatabaseAsync();
        var (_, admin) = await _world.PersonAsync("admin", role: "admin");
        var worker = _fixture.CreateClient();
        worker.DefaultRequestHeaders.Add("X-Api-Key", "test-api-key");
        var request = new SavePriceSourceRequest("Arada Mart", "Scraper", "ET-AA", "https://aradamart.net", "aradamart", "0 3 * * *");
        var created = await admin.PostAsJsonAsync("/api/admin/prices/sources", request);
        var id = (await created.Content.ReadFromJsonAsync<PriceSourceCreatedResult>())!.Id;
        var at = DateTime.UtcNow.AddMinutes(-10);

        await RanAsync(worker, id, at);

        var need = await NeedAsync(admin, $"price_run:{id}");
        need!.Should().Match<AdminNeedDto>(n => n.RobotsBlocked && n.SourceId == id && n.FailedAt != null && n.Detail.Contains("robots.txt forbids"));

        (await admin.PostAsJsonAsync("/api/admin/needs/dismiss", new DismissAdminNeedRequest(need.Key))).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await NeedAsync(admin, need.Key)).Should().BeNull();
        await RanAsync(worker, id, at.AddMinutes(5));
        (await NeedAsync(admin, need.Key)).Should().NotBeNull("it failed again");

        (await admin.PutAsJsonAsync($"/api/admin/prices/sources/{id}", request with { IgnoreRobots = true })).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await admin.PutAsJsonAsync($"/api/admin/prices/sources/{id}", request)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await worker.GetFromJsonAsync<List<PriceSourceDto>>("/api/internal/prices/sources"))!
            .Single(s => s.Id == id).IgnoreRobots.Should().BeTrue("a save that does not mention it keeps it");
        (await NeedAsync(admin, need.Key))!.RobotsBlocked.Should().BeFalse("the override is already on");
    }

    [Fact]
    public async Task APriceSeenLongAgoIsMarkedOutOfDate_AndItsFoodAsksForANewOne()
    {
        await _fixture.ResetDatabaseAsync();
        var (userId, person) = await _world.PersonAsync("cook");
        var (_, admin) = await _world.PersonAsync("admin", role: "admin");
        var teff = await _world.FoodAsync("Teff", 367, 13, 73, 2.4m);
        await _world.DbAsync(async db =>
        {
            db.ShoppingLists.Add(new ShoppingList
            {
                Id = Guid.NewGuid(),
                UserId = userId,
                Name = "Week",
                Items = [new ShoppingListItem { Id = Guid.NewGuid(), FoodId = teff.Id, ItemName = "Teff" }],
            });
            return await db.SaveChangesAsync();
        });
        var seen = DateTime.UtcNow.AddDays(-200);
        (await admin.PostAsJsonAsync("/api/admin/prices/prices", new CreateManualPriceRequest(teff.Id, "ET-AA", 180, 1, "kg", "Observed", seen)))
            .StatusCode.Should().Be(HttpStatusCode.Created);

        (await person.GetFromJsonAsync<FoodPriceQuoteDto>($"/api/Foods/{teff.Id}/price"))!.OutOfDate.Should().BeTrue();
        var unpriced = (await admin.GetFromJsonAsync<Paged<UnpricedFoodDto>>("/api/admin/prices/unpriced?regionCode=ET-AA"))!.Items.Single();
        unpriced.OutOfDatePerKg.Should().Be(180);
        unpriced.EstimatePerKg.Should().BeNull();
        (await admin.GetFromJsonAsync<PriceOverviewDto>("/api/admin/prices/overview"))!
            .Regions.Single(r => r.Code == "ET-AA").OutOfDate.Should().Be(1);
    }

    /// <summary>#138: a deployment, or a region people use, where no food has a price asks for prices to be set up.</summary>
    [Fact]
    public async Task ADeploymentWithNoPrice_AsksForPricesToBeSetUp()
    {
        await _fixture.ResetDatabaseAsync();
        var (_, admin) = await _world.PersonAsync("admin", role: "admin");
        var teff = await _world.FoodAsync("Teff", 367, 13, 73, 2.4m);

        (await NeedAsync(admin, "prices_setup")).Should().Match<AdminNeedDto>(n => n.Level == "setup" && n.Title == "Prices are not set up" && n.Link == "/admin/prices");

        (await admin.PostAsJsonAsync("/api/admin/prices/regions", new CreatePriceRegionRequest("US-SGF", "Springfield, Missouri", "USD"))).EnsureSuccessStatusCode();
        (await admin.PostAsJsonAsync("/api/admin/prices/prices", new CreateManualPriceRequest(teff.Id, "US-SGF", 9, 1, "kg", "Observed"))).EnsureSuccessStatusCode();
        (await NeedAsync(admin, "prices_setup")).Should().BeNull("one region has prices");
        (await NeedAsync(admin, "prices_setup:ET-AA"))!.Title.Should().StartWith("Prices are not set up in ");
    }

    private sealed record Paged<T>(List<T> Items, int TotalCount);

    private static async Task RanAsync(HttpClient worker, Guid sourceId, DateTime at) =>
        (await worker.PostAsJsonAsync($"/api/internal/prices/sources/{sourceId}/runs",
            new PriceSourceRunResult(PriceRunStatus.Failed, "robots.txt forbids the sitemap at https://aradamart.net/store-products-sitemap.xml", 0, at)))
        .StatusCode.Should().Be(HttpStatusCode.NoContent);

    private static async Task<AdminNeedDto?> NeedAsync(HttpClient admin, string key) =>
        (await admin.GetFromJsonAsync<AdminNeedsDto>("/api/admin/needs"))!.Items.SingleOrDefault(n => n.Key == key);
}
