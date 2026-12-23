using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Mizan.Contracts.Admin;
using Mizan.Contracts.Planning;
using Mizan.Contracts.Prices;
using Mizan.Domain.Entities;
using Xunit;
using static Mizan.Tests.Integration.PlanningWorld;

namespace Mizan.Tests.Integration;

/// <summary>Matches save prices, clear products match themselves, and the console names the foods with no price (#329, #330, #334).</summary>
[Collection("ApiIntegration")]
public class PriceMatchingTests
{
    private static readonly DateTime Seen = DateTime.UtcNow.Date.AddDays(-3).AddHours(8);

    private readonly ApiTestFixture _fixture;
    private readonly PlanningWorld _world;

    public PriceMatchingTests(ApiTestFixture fixture)
    {
        _fixture = fixture;
        _world = new PlanningWorld(fixture);
    }

    [Fact]
    public async Task AClearProductIsMatchedAndPricedByItself_AnUndoTakesBothBack_AndItIsNotMatchedAgain()
    {
        await _fixture.ResetDatabaseAsync();
        var (_, admin) = await _world.PersonAsync("admin", role: "admin");
        var rice = await _world.FoodAsync("Rice", 365, 7.1m, 80, 0.7m);
        await _world.FoodAsync("Chicken breast", 120, 22.5m, 0, 2.6m);
        await _world.FoodAsync("Chicken breast (cooked)", 165, 31, 0, 3.6m);
        var butter = await _world.FoodAsync("Butter", 717, 0.9m, 0.1m, 81);
        var bls = await SpringfieldAsync(admin);
        await PriceAsync(admin, butter.Id, "US-SGF", 9, 1, "kg", "Estimated");
        PriceObservation[] seen =
        [
            new("Rice, white, long grain, uncooked", "rice", 1.05m, "USD", 1, "lb", Seen, null),
            new("Chicken breast, boneless", "chicken", 4.2m, "USD", 1, "lb", Seen, null),
            new("Butter, stick", "butter", 45, "USD", 1, "lb", Seen, null, Pack: true),
        ];

        (await PostAsync(bls, seen)).Should().Be(new PriceObservationReceipt(1, 2, 0));

        var rows = await AliasesAsync(admin, "");
        rows["Rice, white, long grain, uncooked"].Should().Match<PriceSourceAliasDto>(a => a.Status == "auto" && a.FoodId == rice.Id && a.PriceSaved);
        rows["Chicken breast, boneless"].Should().Match<PriceSourceAliasDto>(a => a.Status == "waiting" && a.Candidates.Count == 2, "raw or cooked is for a person to say");
        rows["Butter, stick"].Status.Should().Be("waiting", "eleven times the price in force is not taken on trust");
        (await PricesOf(rice.Id)).Should().ContainSingle().Which.AliasId.Should().Be(rows["Rice, white, long grain, uncooked"].Id);
        (await PostAsync(bls, seen)).Stored.Should().Be(1);
        (await PricesOf(rice.Id)).Should().ContainSingle("the same monthly figure read twice is one price");

        (await admin.PostAsync($"/api/admin/prices/aliases/{rows["Rice, white, long grain, uncooked"].Id}/undo", null)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await PricesOf(rice.Id)).Should().BeEmpty();
        (await PostAsync(bls, seen)).Stored.Should().Be(0);
        (await (await admin.PostAsync("/api/admin/prices/aliases/accept-clear", null)).Content.ReadFromJsonAsync<AcceptClearPriceMatchesResult>())
            .Should().Be(new AcceptClearPriceMatchesResult(0, 0, 3), "what an administrator undid stays undone");
    }

    [Fact]
    public async Task CorrectingAMatchMovesItsPrice_AndAnUnknownSizeAsksForOne()
    {
        await _fixture.ResetDatabaseAsync();
        var (_, admin) = await _world.PersonAsync("admin", role: "admin");
        var teff = await _world.FoodAsync("Teff", 367, 13, 73, 2.4m);
        var flour = await _world.FoodAsync("Wheat flour", 364, 10, 76, 1);
        var source = await SourceAsync(admin);
        await PostAsync(source, [new("House blend", "blend", 240, "ETB", null, null, Seen, "https://aradamart.net/blend")]);
        var alias = (await AliasesAsync(admin, "?status=waiting")).Values.Single();

        (await MatchAsync(admin, alias.Id, new(teff.Id, null, null))).Should().Be("needs_size");
        (await AliasesAsync(admin, "?status=waiting")).Should().ContainKey("House blend", "a match that saves no price is not finished");
        (await MatchAsync(admin, alias.Id, new(teff.Id, 2, "kg"))).Should().Be("saved");
        (await AliasesAsync(admin, "?status=waiting")).Should().BeEmpty();

        (await MatchAsync(admin, alias.Id, new(flour.Id, 1, "kg"))).Should().Be("saved");
        (await PricesOf(teff.Id)).Should().BeEmpty("the price was never teff's");
        (await PricesOf(flour.Id)).Should().ContainSingle().Which.Should().Match<FoodPrice>(p => p.Price == 240 && p.Quantity == 1);

        var listed = (await admin.GetFromJsonAsync<Paged<FoodPriceDto>>("/api/admin/prices/prices?search=flour"))!.Items.Single();
        listed.Should().Match<FoodPriceDto>(p => p.InForce && p.PricePerKg == 240 && p.SourceName == "Arada Mart");
        (await admin.DeleteAsync($"/api/admin/prices/prices/{listed.Id}")).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await PricesOf(flour.Id)).Should().BeEmpty();
    }

    /// <summary>The state production was in: products accepted under 4.1, and not one price.</summary>
    [Fact]
    public async Task ADeployStoresThePricesOfMatchesAcceptedBefore_AndMatchesTheClearOnesThatWait()
    {
        await _fixture.ResetDatabaseAsync();
        var (_, admin) = await _world.PersonAsync("admin", role: "admin");
        var teff = await _world.FoodAsync("Teff", 367, 13, 73, 2.4m);
        var eggs = await _world.FoodAsync("Eggs", 143, 12.6m, 0.7m, 9.5m);
        var source = await SourceAsync(admin);
        var springfield = await SpringfieldAsync(admin);
        await _world.DbAsync(async db =>
        {
            db.PriceSourceAliases.AddRange(
                new PriceSourceAlias { SourceId = source, ProductName = "Teff Magna 1kg", FoodId = teff.Id, LastSeenPrice = 185, LastSeenAt = Seen },
                new PriceSourceAlias { SourceId = springfield, ProductName = "Eggs, grade A, large, dozen", LastSeenPrice = 3.6m, LastSeenAt = Seen });
            return await db.SaveChangesAsync();
        });

        (await Mizan.Api.DatabaseMigrations.ApplyAsync(_fixture.Services)).Should().Be(0);

        (await PricesOf(teff.Id)).Should().ContainSingle().Which.Should().Match<FoodPrice>(p => p.Price == 185 && p.Quantity == 1 && p.Unit == "kg");
        (await PricesOf(eggs.Id)).Should().ContainSingle().Which.Should().Match<FoodPrice>(p => p.Quantity == 600 && p.IsPack);
    }

    [Fact]
    public async Task TheConsoleNamesTheFoodsInUseWithoutAPrice_WhatWouldFixEach_AndWhatNeedsAnAdministrator()
    {
        await _fixture.ResetDatabaseAsync();
        var (_, admin) = await _world.PersonAsync("admin", role: "admin");
        var (cook, client) = await _world.PersonAsync("cook");
        var teff = await _world.FoodAsync("Teff", 367, 13, 73, 2.4m);
        var onion = await _world.FoodAsync("Onion", 40, 1.1m, 9, 0.1m);
        var chicken = await _world.FoodAsync("Chicken breast", 120, 22, 0, 3);
        var raw = await _world.FoodAsync("Chicken breast (raw)", 120, 22, 0, 3);
        await _world.FoodAsync("Kale", 49, 4, 9, 1);
        await PriceAsync(admin, onion.Id, "ET-AA", 70, 1, "kg", "Estimated");
        await PriceAsync(admin, chicken.Id, "ET-AA", 650, 1, "kg", "Observed");
        var stew = await _world.RecipeAsync(cook, "Stew", 2, false, (onion, 200, "g", null), (raw, 300, "g", null));
        await CreatePlanAsync(client, new CreateMealPlanRequest
        {
            Name = "Week",
            StartDate = DateOnly.FromDateTime(DateTime.UtcNow),
            DurationDays = 7,
            Entries = [FoodEntry(teff.Id, 200, 0), FoodEntry(teff.Id, 200, 1), RecipeEntry(stew.Id, 1, 0)],
        });
        var source = await SourceAsync(admin);
        await PostAsync(source, [new("Teff Magna 1kg", "teff", 185, "ETB", 1, "kg", Seen, null)]);
        await Worker().PostAsJsonAsync($"/api/internal/prices/sources/{source}/runs",
            new PriceSourceRunResult(PriceRunStatus.Succeeded, null, 1, DateTime.UtcNow, 0, 1, 0));

        var gaps = (await admin.GetFromJsonAsync<Paged<UnpricedFoodDto>>("/api/admin/prices/unpriced?regionCode=ET-AA"))!;
        gaps.Items.Select(f => f.FoodName).Should().Equal("Teff", "Chicken breast (raw)", "Onion");
        gaps.Items[0].Should().Match<UnpricedFoodDto>(f => f.PlanUses == 2 && f.EstimatePerKg == null && f.Products.Single().ProductName == "Teff Magna 1kg");
        gaps.Items[1].Should().Match<UnpricedFoodDto>(f => f.SimilarFoodName == "Chicken breast" && f.SimilarPerKg == 650);
        gaps.Items[2].EstimatePerKg.Should().Be(70);
        (await admin.GetFromJsonAsync<Paged<UnpricedFoodDto>>("/api/admin/prices/unpriced?includeEstimates=false"))!.TotalCount.Should().Be(2);

        var overview = (await admin.GetFromJsonAsync<PriceOverviewDto>("/api/admin/prices/overview"))!;
        overview.Should().Match<PriceOverviewDto>(o => o.Worker == "not_configured" && o.WaitingProducts == 1);
        overview.MissingSources.Should().ContainSingle().Which.ScraperKey.Should().Be("bls", "Arada Mart is set up already");
        overview.Regions.Single(r => r.Code == "ET-AA").Should().Match<PriceRegionOverviewDto>(r => r.FoodsInUse == 3 && r.Unpriced == 2 && r.EstimateOnly == 1);

        var needs = (await admin.GetFromJsonAsync<AdminNeedsDto>("/api/admin/needs"))!.Items.ToDictionary(n => n.Key);
        needs[$"price_empty:{source}"].Detail.Should().Be("Read 1 product: 0 prices saved, 1 to match.");
        needs["price_products"].Action!.Id.Should().Be("admin_list_price_review_queue");
        needs["unpriced:ET-AA"].Should().Match<AdminNeedDto>(n => n.Count == 2 && n.Area == "food" && n.Level == "waiting");
        needs["prices_worker"].Level.Should().Be("setup");
        needs["service:email"].LinkText.Should().Be("Set up email");
        needs.Values.Select(n => n.Action?.Id).OfType<string>().Should().OnlyContain(id => Mizan.Application.Tools.Admin.AdminActionRegistry.Find(id) != null);
        (await client.GetAsync("/api/admin/needs")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    private async Task<Guid> SourceAsync(HttpClient admin) =>
        (await (await admin.PostAsJsonAsync("/api/admin/prices/sources",
            new SavePriceSourceRequest("Arada Mart", "Scraper", "ET-AA", "https://aradamart.net", "aradamart", "0 3 * * *")))
            .Content.ReadFromJsonAsync<PriceSourceCreatedResult>())!.Id;

    /// <summary>The Springfield region and its source, as the migration seeds them; a reset removes both.</summary>
    private static async Task<Guid> SpringfieldAsync(HttpClient admin)
    {
        (await admin.PostAsJsonAsync("/api/admin/prices/regions", new CreatePriceRegionRequest("US-SGF", "Springfield, Missouri", "USD"))).StatusCode.Should().Be(HttpStatusCode.Created);
        var created = await admin.PostAsJsonAsync("/api/admin/prices/sources", new SavePriceSourceRequest("BLS", "Scraper", "US-SGF", "https://api.bls.gov", "bls", "0 15 20 * *"));
        return (await created.Content.ReadFromJsonAsync<PriceSourceCreatedResult>())!.Id;
    }

    private async Task<PriceObservationReceipt> PostAsync(Guid sourceId, IReadOnlyList<PriceObservation> observations)
    {
        var response = await Worker().PostAsJsonAsync("/api/internal/prices/observations", new PriceObservationBatch(sourceId, observations));
        response.StatusCode.Should().Be(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<PriceObservationReceipt>())!;
    }

    private static async Task<Dictionary<string, PriceSourceAliasDto>> AliasesAsync(HttpClient admin, string query) =>
        (await admin.GetFromJsonAsync<Paged<PriceSourceAliasDto>>($"/api/admin/prices/aliases{query}"))!.Items.ToDictionary(a => a.ProductName);

    private static async Task<string> MatchAsync(HttpClient admin, Guid aliasId, UpdatePriceAliasRequest request)
    {
        var response = await admin.PutAsJsonAsync($"/api/admin/prices/aliases/{aliasId}", request);
        response.StatusCode.Should().Be(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<PriceMatchResultDto>())!.Price;
    }

    private static async Task PriceAsync(HttpClient admin, Guid foodId, string region, decimal price, decimal quantity, string unit, string confidence) =>
        (await admin.PostAsJsonAsync("/api/admin/prices/prices", new CreateManualPriceRequest(foodId, region, price, quantity, unit, confidence)))
            .StatusCode.Should().Be(HttpStatusCode.Created);

    private Task<List<FoodPrice>> PricesOf(Guid foodId) =>
        _world.DbAsync(db => db.FoodPrices.AsNoTracking().Where(p => p.FoodId == foodId && p.Confidence == Mizan.Domain.Pricing.PriceConfidence.Observed).ToListAsync());

    private HttpClient Worker()
    {
        var client = _fixture.CreateClient();
        client.DefaultRequestHeaders.Add("X-Api-Key", "test-api-key");
        return client;
    }

    private sealed record Paged<T>(List<T> Items, int TotalCount);
}
