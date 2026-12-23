using System.Net;
using System.Text.Json;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Mizan.Contracts.Prices;
using Mizan.Prices.Scraping;
using Mizan.Prices.Tests.Support;
using Xunit;

namespace Mizan.Prices.Tests;

/// <summary>
/// The fixture has the shape of a BLS public API v1 answer. Its figures are the
/// Midwest urban averages for November 2026 from the bls.gov average price table.
/// </summary>
public class BlsScraperTests
{
    private static readonly string Answer = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "bls_midwest.json"));

    private static readonly PriceSourceDto Source = new(
        Guid.Parse("22222222-2222-2222-2222-222222222222"),
        "BLS average prices, Midwest cities", "Scraper", BlsScraper.DefaultEndpoint + "?area=0200", BlsScraper.ScraperKey,
        "US-SGF", "USD", "0 15 20 * *", null);

    private static IReadOnlyDictionary<string, BlsScraper.Item> Midwest =>
        BlsScraper.Items.ToDictionary(i => BlsScraper.SeriesId("0200", i.Code));

    [Fact]
    public void AnAnswer_GivesTheNewestMonthOfEachSeries_InUsUnits()
    {
        var observations = new BlsScraper(NullLogger<BlsScraper>.Instance).Read(Answer, Midwest, "USD").ToList();

        observations.Should().ContainEquivalentOf(new PriceObservation(
            ProductName: "Beef mince, 100% beef",
            ProductKey: "APU0200703112",
            Price: 6.58m,
            Currency: "USD",
            Quantity: 1m,
            Unit: "lb",
            ObservedAt: new DateTime(2026, 11, 15, 0, 0, 0, DateTimeKind.Utc),
            Url: "https://data.bls.gov/timeseries/APU0200703112"));
        observations.Single(o => o.ProductKey == "APU0200FF1101").Price.Should().Be(3.85m);
        observations.Single(o => o.ProductKey == "APU0200FF1101").Pack.Should().BeFalse("a price per pound is a rate, not a pack");
    }

    [Fact]
    public void AMonthBlsCouldNotPrice_GivesNoObservation()
    {
        var observations = new BlsScraper(NullLogger<BlsScraper>.Instance).Read(Answer, Midwest, "USD").ToList();

        observations.Should().HaveCount(7);
        observations.Should().NotContain(o => o.ProductKey == "APU0200708111");
    }

    [Fact]
    public void ARefusedRequest_FailsTheRunWithTheApisMessage()
    {
        const string refused = """{"status":"REQUEST_NOT_PROCESSED","message":["Daily threshold for total number of requests allocated has been reached."],"Results":{}}""";

        var read = () => new BlsScraper(NullLogger<BlsScraper>.Instance).Read(refused, Midwest, "USD").ToList();

        read.Should().Throw<InvalidOperationException>().WithMessage("*Daily threshold*");
    }

    [Theory]
    [InlineData(null, "https://api.bls.gov/publicAPI/v1/timeseries/data/", "0200")]
    [InlineData("https://api.bls.gov/publicAPI/v1/timeseries/data/?area=0300", "https://api.bls.gov/publicAPI/v1/timeseries/data/", "0300")]
    [InlineData("https://api.bls.gov/publicAPI/v1/timeseries/data/?area=bad!", "https://api.bls.gov/publicAPI/v1/timeseries/data/", "0200")]
    public void TheSourceUrl_NamesTheEndpointAndTheArea(string? url, string endpoint, string area)
    {
        BlsScraper.EndpointFor(url).Should().Be((new Uri(endpoint), area));
    }

    [Fact]
    public async Task ARun_AsksForEverySeriesInRequestsOfTwentyFive()
    {
        var bodies = new List<string>();
        var http = new FakeHttpMessageHandler()
            .Map("https://api.bls.gov/robots.txt", string.Empty, "text/plain", HttpStatusCode.NotFound)
            .Map(BlsScraper.DefaultEndpoint, request =>
            {
                bodies.Add(request.Content!.ReadAsStringAsync().GetAwaiter().GetResult());
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(Answer, System.Text.Encoding.UTF8, "application/json") };
            });
        var clock = new FakeClock(new DateTimeOffset(2026, 12, 20, 15, 0, 0, TimeSpan.Zero));
        var ctx = new ScrapeContext(http.CreateClient(), "MizanPriceBot/1.0 (test)", TimeSpan.Zero, 100, clock, NullLogger.Instance);

        var observations = await new BlsScraper(NullLogger<BlsScraper>.Instance).ScrapeAsync(Source, ctx, CancellationToken.None).ToListAsync();

        bodies.Should().HaveCount(3);
        var asked = bodies.SelectMany(b => JsonDocument.Parse(b).RootElement.GetProperty("seriesid").EnumerateArray().Select(e => e.GetString())).ToList();
        asked.Should().HaveCount(BlsScraper.Items.Count * 2, "the area and the US city average").And.OnlyHaveUniqueItems();
        http.Requests.Where(r => r.Method == HttpMethod.Post).Should().OnlyContain(r => r.Content!.Headers.ContentType!.MediaType == "application/json");
        // The same fixture answers every request: each item still comes out once.
        observations.Should().HaveCount(7).And.OnlyContain(o => o.Currency == "USD");
    }

    [Theory]
    [InlineData("2026-11", "2026-11", "0200")]   // both current: the area's
    [InlineData("2026-09", "2026-11", "0200")]   // a short lag
    [InlineData("2025-09", "2026-11", "0000")]   // the area stopped pricing it
    [InlineData(null, "2026-11", "0000")]
    [InlineData("2025-09", null, "0200")]
    public void TheNationalAverage_StandsInForAnItemTheAreaNoLongerPrices(string? local, string? national, string area)
    {
        var read = new[] { ("0200", local), ("0000", national) }
            .Where(x => x.Item2 is not null)
            .Select(x => new PriceObservation("Eggs", $"APU{x.Item1}708111", 3, "USD", 600, "g",
                DateTime.Parse(x.Item2 + "-15", System.Globalization.CultureInfo.InvariantCulture), $"https://data.bls.gov/timeseries/APU{x.Item1}708111"));

        var chosen = BlsScraper.Choose(read, "0200").Single();

        chosen.ProductKey.Should().Be("APU0200708111", "the item stays one product");
        chosen.Url.Should().EndWith($"APU{area}708111");
    }
}
