using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging;
using Mizan.Contracts.Prices;

namespace Mizan.Prices.Scraping;

/// <summary>
/// The US Bureau of Labor Statistics average retail food prices (the CPI
/// "AP" survey), read from its public API once a month. One series is one
/// food in one area, for example <c>APU0200708111</c>: eggs, grade A, large,
/// per dozen, in Midwest urban areas. The area comes from the source URL's
/// <c>area</c> query value (<c>0200</c>, Midwest urban, when absent), so one
/// scraper serves any US region. The figures are area averages in USD, not
/// shop prices; the source name says so (docs/PLANNING.md#prices). The survey
/// has stopped pricing many items in single areas, so the US city average
/// stands in for an item the area no longer prices.
/// </summary>
public sealed class BlsScraper : IPriceScraper
{
    public const string ScraperKey = "bls";

    /// <summary>Version 1 of the public API needs no key: 25 series a request and 25 requests a day.</summary>
    public const string DefaultEndpoint = "https://api.bls.gov/publicAPI/v1/timeseries/data/";

    /// <summary>Midwest urban: the BLS area for Springfield, Missouri.</summary>
    public const string DefaultArea = "0200";

    public const int SeriesPerRequest = 25;

    /// <summary>The area code of the US city average.</summary>
    public const string NationalArea = "0000";

    /// <summary>The area's figure stands while the national one is not newer than it by more than this.</summary>
    private static readonly TimeSpan AreaLag = TimeSpan.FromDays(120);

    /// <summary>
    /// One BLS item: its code, the name a person would search for, and the amount one price buys. <c>Pack</c> marks an
    /// item the survey prices as the container a shop sells (a dozen eggs, a gallon of milk), so a shopping list buys
    /// whole ones (#231); a price per pound is a rate.
    /// </summary>
    public sealed record Item(string Code, string Name, decimal Quantity, string Unit, bool Pack = false);

    /// <summary>
    /// The staples the survey prices, in the names Mizan's catalogue uses where one fits, so the
    /// review queue can suggest the food. A large egg is about 50 g without its shell, so a dozen
    /// is priced as 600 g; milk is priced by volume.
    /// </summary>
    public static readonly IReadOnlyList<Item> Items =
    [
        new("701111", "Wheat flour, white, all purpose", 1, "lb"),
        new("701312", "Rice, white, long grain, uncooked", 1, "lb"),
        new("701322", "Pasta, spaghetti and macaroni", 1, "lb"),
        new("702111", "Bread, white, pan", 1, "lb"),
        new("702212", "Bread, whole wheat, pan", 1, "lb"),
        new("703112", "Beef mince, 100% beef", 1, "lb"),
        new("703613", "Beef steak, sirloin, boneless", 1, "lb"),
        new("703213", "Beef chuck roast, boneless", 1, "lb"),
        new("704111", "Bacon, sliced", 1, "lb"),
        new("704212", "Pork chops, boneless", 1, "lb"),
        new("704312", "Ham, boneless", 1, "lb"),
        new("706111", "Chicken, whole, fresh", 1, "lb"),
        new("FF1101", "Chicken breast, boneless", 1, "lb"),
        new("706212", "Chicken legs, bone-in", 1, "lb"),
        new("708111", "Eggs, grade A, large, dozen", 600, "g", Pack: true),
        new("709112", "Whole milk, gallon", 1, "gal", Pack: true),
        new("FS1101", "Butter, stick", 1, "lb", Pack: true),
        new("710212", "Cheddar cheese", 1, "lb"),
        new("FJ4101", "Yoghurt", 8, "oz", Pack: true),
        new("710411", "Ice cream", 0.5m, "gal", Pack: true),
        new("711211", "Banana", 1, "lb"),
        new("711311", "Orange, navel", 1, "lb"),
        new("711412", "Lemon", 1, "lb"),
        new("711415", "Strawberries", 12, "oz", Pack: true),
        new("712112", "Potato, white", 1, "lb"),
        new("712211", "Lettuce, iceberg", 1, "lb"),
        new("712311", "Tomato, field grown", 1, "lb"),
        new("714233", "Beans, dried", 1, "lb"),
        new("715211", "Sugar, white", 1, "lb"),
        new("717311", "Coffee, ground roast", 1, "lb"),
        new("718311", "Potato chips", 16, "oz"),
    ];

    private static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };

    private readonly ILogger<BlsScraper> _logger;

    public BlsScraper(ILogger<BlsScraper> logger)
    {
        _logger = logger;
    }

    public string Key => ScraperKey;

    public async IAsyncEnumerable<PriceObservation> ScrapeAsync(
        PriceSourceDto source,
        ScrapeContext ctx,
        [EnumeratorCancellation] CancellationToken ct)
    {
        var (endpoint, area) = EndpointFor(source.Url);
        var byId = new[] { area, NationalArea }.Distinct()
            .SelectMany(a => Items.Select(i => (Id: SeriesId(a, i.Code), Item: i)))
            .ToDictionary(x => x.Id, x => x.Item, StringComparer.OrdinalIgnoreCase);
        var read = new List<PriceObservation>();
        var thisYear = DateTime.UtcNow.Year;

        foreach (var chunk in byId.Keys.Chunk(SeriesPerRequest))
        {
            // Two years, so January still sees last December's figure.
            var body = JsonSerializer.Serialize(new
            {
                seriesid = chunk,
                startyear = (thisYear - 1).ToString(CultureInfo.InvariantCulture),
                endyear = thisYear.ToString(CultureInfo.InvariantCulture),
            });
            var answer = await ctx.PostJsonAsync(endpoint, body, ct)
                ?? throw new InvalidOperationException($"robots.txt forbids {endpoint}");

            read.AddRange(Read(answer, byId, source.Currency));
        }

        foreach (var observation in Choose(read, area))
        {
            yield return observation;
        }
    }

    /// <summary>
    /// One observation per item: the area's, unless it has none or the national average is much newer.
    /// A national figure keeps the area's product key, so the item stays one product with one match.
    /// </summary>
    public static IEnumerable<PriceObservation> Choose(IEnumerable<PriceObservation> read, string area)
    {
        foreach (var item in read.GroupBy(o => o.ProductName))
        {
            var key = SeriesId(area, item.First().ProductKey![7..]);
            var local = item.FirstOrDefault(o => string.Equals(o.ProductKey, key, StringComparison.OrdinalIgnoreCase));
            var national = item.FirstOrDefault(o => o.ProductKey!.StartsWith("APU" + NationalArea, StringComparison.OrdinalIgnoreCase));
            var chosen = local is not null && (national is null || national.ObservedAt - local.ObservedAt <= AreaLag)
                ? local
                : national ?? local;
            if (chosen is not null) yield return chosen with { ProductKey = key };
        }
    }

    /// <summary><c>APU</c>, the area, the item: APU0200708111.</summary>
    public static string SeriesId(string area, string itemCode) => $"APU{area}{itemCode}";

    /// <summary>The API endpoint without its query, and the area code from <c>?area=</c>.</summary>
    public static (Uri Endpoint, string Area) EndpointFor(string? url)
    {
        if (string.IsNullOrWhiteSpace(url) || !Uri.TryCreate(url.Trim(), UriKind.Absolute, out var parsed))
        {
            return (new Uri(DefaultEndpoint), DefaultArea);
        }

        var area = DefaultArea;
        foreach (var pair in parsed.Query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var parts = pair.Split('=', 2);
            if (parts.Length == 2 && parts[0].Equals("area", StringComparison.OrdinalIgnoreCase)
                && parts[1].Length == 4 && parts[1].All(char.IsAsciiLetterOrDigit))
            {
                area = parts[1].ToUpperInvariant();
            }
        }

        return (new Uri(parsed.GetLeftPart(UriPartial.Path)), area);
    }

    /// <summary>
    /// The newest monthly value of each series in one answer. A series with no value (BLS writes
    /// "-" for a month it could not price) yields nothing. A refused request throws, so the run
    /// is recorded as failed with the API's own message.
    /// </summary>
    public IEnumerable<PriceObservation> Read(string json, IReadOnlyDictionary<string, Item> byId, string currency)
    {
        var answer = JsonSerializer.Deserialize<BlsAnswer>(json, Json)
            ?? throw new InvalidOperationException("The BLS API answered with no body.");
        if (!string.Equals(answer.Status, "REQUEST_SUCCEEDED", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException($"The BLS API refused the request: {string.Join(" ", answer.Message ?? [])}".Trim());
        }

        foreach (var series in answer.Results?.Series ?? [])
        {
            if (series.SeriesId is null || !byId.TryGetValue(series.SeriesId, out var item)) continue;

            var newest = (series.Data ?? [])
                .Where(d => d.Period is { Length: 3 } p && p[0] == 'M' && p != "M13")
                .Select(d => (Point: d, Value: decimal.TryParse(d.Value, NumberStyles.Number, CultureInfo.InvariantCulture, out var v) ? v : (decimal?)null))
                .Where(x => x.Value is > 0)
                .OrderByDescending(x => x.Point.Year)
                .ThenByDescending(x => x.Point.Period)
                .FirstOrDefault();
            if (newest.Point is null)
            {
                _logger.LogInformation("{Series}: no priced month in the answer", series.SeriesId);
                continue;
            }

            if (!int.TryParse(newest.Point.Year, CultureInfo.InvariantCulture, out var year)
                || !int.TryParse(newest.Point.Period![1..], CultureInfo.InvariantCulture, out var month)
                || month is < 1 or > 12)
            {
                continue;
            }

            yield return new PriceObservation(
                ProductName: item.Name,
                ProductKey: series.SeriesId,
                Price: Math.Round(newest.Value!.Value, 2),
                Currency: currency,
                Quantity: item.Quantity,
                Unit: item.Unit,
                // The survey prices the whole month; the middle of it is the honest date.
                ObservedAt: new DateTime(year, month, 15, 0, 0, 0, DateTimeKind.Utc),
                Url: $"https://data.bls.gov/timeseries/{series.SeriesId}",
                Pack: item.Pack);
        }
    }

    private sealed record BlsAnswer(string? Status, List<string>? Message, BlsResults? Results);

    private sealed record BlsResults(List<BlsSeries>? Series);

    private sealed record BlsSeries([property: JsonPropertyName("seriesID")] string? SeriesId, List<BlsPoint>? Data);

    private sealed record BlsPoint(string? Year, string? Period, string? Value);
}
