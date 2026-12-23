using System.ComponentModel;
using Mizan.Contracts.Prices;
using Mizan.Mcp.Server.Services;
using ModelContextProtocol.Server;

namespace Mizan.Mcp.Server.Tools;

/// <summary>
/// Food prices: what a food costs in the user's region, reporting a wrong one,
/// and the administrator's price book (docs/PLANNING.md#prices). Every tool is
/// one API call; the API resolves the region, picks the price and checks roles.
/// </summary>
[McpServerToolType]
public sealed class PriceTools
{
    private readonly IBackendApiClient _api;

    public PriceTools(IBackendApiClient api) => _api = api;

    // ---- People -----------------------------------------------------------

    [McpServerTool(Name = "get_food_price", ReadOnly = true, Idempotent = true)]
    [Description(
        "The price of a food in the user's price region: price per kilogram, the price as quoted (price for quantity and unit), "
        + "currency, confidence (Observed, Reported or Estimated), source and date. priced is false when the region has no price.")]
    public Task<string> GetFoodPrice([Description("Food UUID")] string foodId, CancellationToken ct = default) =>
        _api.GetAsync($"/api/Foods/{ToolArguments.ParseId(foodId, "foodId")}/price", ct);

    [McpServerTool(Name = "report_food_price")]
    [Description(
        "Report that a food's shown price is wrong, with what the user paid: price for quantity of unit (g, kg, ml, l or piece). "
        + "An administrator reviews it; an accepted report becomes the region's price.")]
    public Task<string> ReportFoodPrice(
        [Description("Food UUID")] string foodId,
        [Description("What the user paid, in the region's currency")] decimal suggestedPrice,
        [Description("How much they bought for that price")] decimal quantity,
        [Description("g, kg, ml, l or piece")] string unit,
        [Description("Where and when, optional")] string? note = null,
        CancellationToken ct = default) =>
        _api.PostAsync($"/api/Foods/{ToolArguments.ParseId(foodId, "foodId")}/price-reports", new { suggestedPrice, quantity, unit, note }, ct);

    // ---- Administration ---------------------------------------------------

    [McpServerTool(Name = "admin_get_price_overview", ReadOnly = true, Idempotent = true)]
    [Description("Admin only. Whether prices are set up: the prices worker (ready, unreachable or not_configured), each region's foods in use with "
        + "how many have no price or only an estimate, products waiting for a match, open reports, and known sources nobody added (missingSources).")]
    public Task<string> Overview(CancellationToken ct = default) => _api.GetAsync("/api/admin/prices/overview", ct);

    [McpServerTool(Name = "admin_list_unpriced_foods", ReadOnly = true, Idempotent = true)]
    [Description("Admin only. Foods that plans and shopping lists in a region use without a price, or with only an estimate, the most used first. "
        + "Each lists what would fix it: products waiting for a match, what people paid (paidPerKg), or the price of a food like it (similarPerKg). "
        + "Fix one with admin_update_price_alias or admin_add_manual_price.")]
    public Task<string> UnpricedFoods(
        [Description("Region code such as ET-AA; the default region when left out")] string? regionCode = null,
        [Description("False leaves out foods that have an estimate")] bool includeEstimates = true,
        int page = 1, int pageSize = 25, CancellationToken ct = default) =>
        _api.GetAsync($"/api/admin/prices/unpriced{new QueryString().Add("regionCode", regionCode).Add("includeEstimates", includeEstimates ? "true" : "false").Add("page", page).Add("pageSize", pageSize)}", ct);

    [McpServerTool(Name = "admin_list_food_prices", ReadOnly = true, Idempotent = true)]
    [Description("Admin only. The stored prices, newest first, by region, food, source or part of a food's name. inForce marks the price people see now.")]
    public Task<string> ListPrices(
        string? regionCode = null, [Description("Food UUID, optional")] string? foodId = null, [Description("Price source UUID, optional")] string? sourceId = null,
        [Description("Part of the food's name, optional")] string? search = null, int page = 1, int pageSize = 50, CancellationToken ct = default) =>
        _api.GetAsync($"/api/admin/prices/prices{new QueryString().Add("regionCode", regionCode).Add("foodId", ToolArguments.ParseOptionalId(foodId, "foodId")?.ToString()).Add("sourceId", ToolArguments.ParseOptionalId(sourceId, "sourceId")?.ToString()).Add("search", search).Add("page", page).Add("pageSize", pageSize)}", ct);

    [McpServerTool(Name = "admin_delete_food_price", Destructive = true)]
    [Description("Admin only. Deletes one stored price from admin_list_food_prices; the next best price takes its place. "
        + "A scraped price comes back with the next run: correct its match with admin_update_price_alias instead.")]
    public Task<string> DeletePrice([Description("Price UUID")] string priceId, CancellationToken ct = default) =>
        _api.DeleteAsync($"/api/admin/prices/prices/{ToolArguments.ParseId(priceId, "priceId")}", ct);

    [McpServerTool(Name = "admin_list_price_sources", ReadOnly = true, Idempotent = true)]
    [Description("Admin only. Price sources with their last run, status and error, and how many products are mapped or waiting for review.")]
    public Task<string> ListSources([Description("Region code such as ET-AA, optional")] string? regionCode = null, CancellationToken ct = default) =>
        _api.GetAsync(
            string.IsNullOrWhiteSpace(regionCode) ? "/api/admin/prices/sources" : $"/api/admin/prices/sources?regionCode={Uri.EscapeDataString(regionCode)}",
            ct);

    [McpServerTool(Name = "admin_run_price_source")]
    [Description("Admin only. Asks the prices worker to run a scraper source now. The result shows on the source later as its last run.")]
    public Task<string> RunSource([Description("Price source UUID")] string sourceId, CancellationToken ct = default) =>
        _api.PostAsync($"/api/admin/prices/sources/{ToolArguments.ParseId(sourceId, "sourceId")}/run", null, ct);

    [McpServerTool(Name = "admin_list_price_review_queue", ReadOnly = true, Idempotent = true)]
    [Description("Admin only. Products the price sources showed that wait for a match, newest first, with the last price seen, "
        + "the suggested shared food (suggestedFoodId, suggestedFoodName), the foods it could be (candidates) and the package size (suggestedQuantity, suggestedUnit). "
        + "status reads other products: matched, auto (matched by Mizan) or ignored.")]
    public Task<string> ReviewQueue(
        [Description("Price source UUID, optional")] string? sourceId = null,
        [Description("Part of the product name, optional")] string? search = null,
        [Description("waiting (default), matched, auto or ignored")] string status = "waiting",
        int page = 1,
        int pageSize = 50,
        CancellationToken ct = default)
    {
        var query = new QueryString()
            .Add("status", status)
            .Add("sourceId", ToolArguments.ParseOptionalId(sourceId, "sourceId")?.ToString())
            .Add("search", search)
            .Add("page", page)
            .Add("pageSize", pageSize);
        return _api.GetAsync($"/api/admin/prices/aliases{query}", ct);
    }

    [McpServerTool(Name = "admin_update_price_alias", Destructive = true)]
    [Description(
        "Admin only. Maps a source's product to a catalogue food, with the quantity and unit one listing holds when its name does not say, "
        + "or marks it ignored. Every field is written as sent: leaving foodId out clears the mapping. The price last seen is stored at once, and prices stored under the old match are removed; "
        + "the answer's price is saved, or needs_size when quantity and unit are missing.")]
    public Task<string> UpdateAlias(
        [Description("Alias UUID from the review queue")] string aliasId,
        [Description("Catalogue food UUID")] string? foodId = null,
        [Description("Amount in one listing, with unit")] decimal? quantity = null,
        [Description("g, kg, ml, l or piece")] string? unit = null,
        [Description("True to stop pricing this product")] bool ignored = false,
        CancellationToken ct = default) =>
        _api.PutAsync(
            $"/api/admin/prices/aliases/{ToolArguments.ParseId(aliasId, "aliasId")}",
            new { foodId = ToolArguments.ParseOptionalId(foodId, "foodId"), quantity, unit, ignored },
            ct);

    [McpServerTool(Name = "admin_accept_price_alias_suggestions")]
    [Description("Admin only. Maps up to 200 products from the review queue to their suggested food and package size, as the queue shows them, and stores their prices at once. "
        + "Products already mapped or ignored, or with no suggested food, are skipped and listed with the reason.")]
    public Task<string> AcceptAliasSuggestions(
        [Description("Alias UUIDs from the review queue")] string[] aliasIds,
        CancellationToken ct = default) =>
        _api.PostAsync(
            "/api/admin/prices/aliases/accept-suggestions",
            new { aliasIds = aliasIds.Select(id => ToolArguments.ParseId(id, "aliasIds")).ToList() },
            ct);

    [McpServerTool(Name = "admin_accept_clear_price_matches", Idempotent = true)]
    [Description("Admin only. Matches every waiting product that is plainly one food and stores its price. The rest stay in the review queue. Safe to repeat.")]
    public Task<string> AcceptClearMatches(CancellationToken ct = default) =>
        _api.PostAsync("/api/admin/prices/aliases/accept-clear", null, ct);

    [McpServerTool(Name = "admin_undo_price_match", Destructive = true)]
    [Description("Admin only. Takes a product's match back and removes the prices it stored. The product waits for review, and only a person matches it again.")]
    public Task<string> UndoMatch([Description("Alias UUID")] string aliasId, CancellationToken ct = default) =>
        _api.PostAsync($"/api/admin/prices/aliases/{ToolArguments.ParseId(aliasId, "aliasId")}/undo", null, ct);

    [McpServerTool(Name = "admin_import_starter_foods", Idempotent = true)]
    [Description("Admin only. Adds the starter foods to the shared catalogue: generic foods with USDA SR Legacy values per 100 g (verified) and "
        + "Ethiopian staples such as injera, shiro, berbere and niter kibbeh with estimated values (unverified). Safe to repeat; existing foods are left alone. "
        + "Seeding the staple prices afterwards (Admin, Prices) prices them in Addis Ababa.")]
    public Task<string> ImportStarterFoods(CancellationToken ct = default) =>
        _api.PostAsync("/api/admin/prices/import-starter-foods", null, ct);

    [McpServerTool(Name = "admin_add_manual_price")]
    [Description(
        "Admin only. Types a price in for a food in a region: price for quantity of unit (g, kg, ml, l or piece). "
        + "confidence is Estimated (default) or Observed when it was seen on a shelf.")]
    public Task<string> AddManualPrice(
        [Description("Food UUID")] string foodId,
        [Description("Region code such as ET-AA")] string regionCode,
        decimal price,
        decimal quantity,
        [Description("g, kg, ml, l or piece")] string unit,
        [Description("Estimated or Observed")] string? confidence = null,
        CancellationToken ct = default) =>
        _api.PostAsync(
            "/api/admin/prices/prices",
            new { foodId = ToolArguments.ParseId(foodId, "foodId"), regionCode, price, quantity, unit, confidence },
            ct);

    [McpServerTool(Name = "admin_list_price_reports", ReadOnly = true, Idempotent = true)]
    [Description("Admin only. Price reports from users, newest first, with the price they were shown and the one they paid. status is Open (default), Accepted, Rejected or all.")]
    public Task<string> ListReports(string status = "Open", int page = 1, CancellationToken ct = default) =>
        _api.GetAsync($"/api/admin/prices/reports?status={Uri.EscapeDataString(status)}&page={page}", ct);

    [McpServerTool(Name = "admin_resolve_price_report", Destructive = true)]
    [Description("Admin only. action is accept, which stores the reported price as a Reported price, or reject, which only closes the report. The user is notified.")]
    public Task<string> ResolveReport(
        [Description("Price report UUID")] string reportId,
        [Description("accept or reject")] string action,
        string? note = null,
        CancellationToken ct = default)
    {
        var verb = action.Trim().ToLowerInvariant() switch
        {
            "accept" => "accept",
            "reject" => "reject",
            _ => throw new ArgumentException("action is accept or reject."),
        };
        return _api.PostAsync($"/api/admin/prices/reports/{ToolArguments.ParseId(reportId, "reportId")}/{verb}", new { note }, ct);
    }

    [McpServerTool(Name = "list_price_regions", ReadOnly = true, Idempotent = true)]
    [Description("The markets Mizan has prices for, with each one's code and currency. The person's region is in get_my_profile.")]
    public Task<string> ListRegions(CancellationToken ct = default) => _api.GetAsync("/api/Prices/regions", ct);

    [McpServerTool(Name = "admin_list_price_regions", ReadOnly = true, Idempotent = true)]
    [Description("Admin only. Every price region, the disabled ones included.")]
    public Task<string> AdminListRegions(CancellationToken ct = default) => _api.GetAsync("/api/admin/prices/regions", ct);

    [McpServerTool(Name = "admin_create_price_region")]
    [Description("Admin only. Adds a price region: a code such as ET-AA, a name and an ISO currency such as ETB.")]
    public Task<string> AdminCreateRegion(string code, string name, string currency, bool enabled = true, CancellationToken ct = default) =>
        _api.PostAsync("/api/admin/prices/regions", new CreatePriceRegionRequest(code, name, currency, enabled), ct);

    [McpServerTool(Name = "admin_update_price_region", Idempotent = true)]
    [Description("Admin only. Renames a price region, changes its currency, or turns it off and on. Send every field.")]
    public Task<string> AdminUpdateRegion(string code, string name, string currency, bool enabled, CancellationToken ct = default) =>
        _api.PutAsync($"/api/admin/prices/regions/{Uri.EscapeDataString(code)}", new UpdatePriceRegionRequest(name, currency, enabled), ct);

    [McpServerTool(Name = "admin_create_price_source")]
    [Description("Admin only. Adds a price source. kind is Manual, Scraper or Report; a Scraper names its scraperKey and may have a cron schedule.")]
    public Task<string> AdminCreateSource(
        string name, string kind, [Description("Region code such as ET-AA")] string regionCode,
        string? url = null, string? scraperKey = null, string? schedule = null, bool enabled = true,
        [Description("Fetch without reading robots.txt")] bool? ignoreRobots = null, CancellationToken ct = default) =>
        _api.PostAsync("/api/admin/prices/sources", new SavePriceSourceRequest(name, kind, regionCode, url, scraperKey, schedule, enabled, ignoreRobots), ct);

    [McpServerTool(Name = "admin_update_price_source", Idempotent = true)]
    [Description("Admin only. Changes a price source. Send every field, as admin_list_price_sources shows them.")]
    public Task<string> AdminUpdateSource(
        [Description("Price source UUID")] string sourceId, string name, string kind, string regionCode,
        string? url = null, string? scraperKey = null, string? schedule = null, bool enabled = true,
        [Description("Fetch without reading robots.txt; leave out to keep")] bool? ignoreRobots = null, CancellationToken ct = default) =>
        _api.PutAsync($"/api/admin/prices/sources/{ToolArguments.ParseId(sourceId, nameof(sourceId))}",
            new SavePriceSourceRequest(name, kind, regionCode, url, scraperKey, schedule, enabled, ignoreRobots), ct);

    [McpServerTool(Name = "admin_delete_price_source", Destructive = true)]
    [Description("Admin only. Deletes a price source. Confirm first; admin_update_price_source with enabled false stops it without deleting it.")]
    public Task<string> AdminDeleteSource([Description("Price source UUID")] string sourceId, CancellationToken ct = default) =>
        _api.DeleteAsync($"/api/admin/prices/sources/{ToolArguments.ParseId(sourceId, nameof(sourceId))}", ct);

    [McpServerTool(Name = "admin_seed_staple_prices", Idempotent = true)]
    [Description("Admin only. Prices the starter staples in Addis Ababa (run admin_import_starter_foods first). Safe to repeat.")]
    public Task<string> AdminSeedStaples(CancellationToken ct = default) =>
        _api.PostAsync("/api/admin/prices/seed-staples", null, ct);
}
