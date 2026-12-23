using Mizan.Api.Authorization;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Mizan.Application.Common;
using Mizan.Application.Prices;
using Mizan.Contracts.Prices;

namespace Mizan.Api.Controllers;

/// <summary>
/// /admin/prices: the foods without a price, the product matches, the stored prices,
/// regions, sources and Run now, and the price reports people send (docs/PLANNING.md#prices).
/// </summary>
[ApiController]
[Route("api/admin/prices")]
[Authorize(Policy = AuthPolicies.RequireAdmin)]
public sealed class AdminPricesController : ControllerBase
{
    private readonly IMediator _mediator;

    public AdminPricesController(IMediator mediator) => _mediator = mediator;

    /// <summary>Whether prices are set up and what waits: the worker, each region's cover, products to match, and known sources to add.</summary>
    [HttpGet("overview")]
    public async Task<ActionResult<PriceOverviewDto>> Overview() => Ok(await _mediator.Send(new GetPriceOverviewQuery()));

    /// <summary>Foods in use without a price in the region, or with only an estimate, and what would fix each.</summary>
    [HttpGet("unpriced")]
    public async Task<ActionResult<PagedResult<UnpricedFoodDto>>> Unpriced(
        [FromQuery] string? regionCode = null, [FromQuery] bool includeEstimates = true, [FromQuery] int page = 1, [FromQuery] int pageSize = 25) =>
        Ok(await _mediator.Send(new GetUnpricedFoodsQuery(regionCode, includeEstimates, page, pageSize)));

    // ---- Regions ----------------------------------------------------------

    [HttpGet("regions")]
    public async Task<ActionResult<List<PriceRegionDto>>> Regions() =>
        Ok(await _mediator.Send(new GetPriceRegionsQuery(IncludeDisabled: true)));

    [HttpPost("regions")]
    public async Task<ActionResult<PriceRegionDto>> CreateRegion([FromBody] CreatePriceRegionRequest request)
    {
        var region = await _mediator.Send(new CreatePriceRegionCommand(request.Code?.Trim().ToUpperInvariant() ?? string.Empty, request.Name, request.Currency?.Trim().ToUpperInvariant() ?? string.Empty, request.Enabled));
        return StatusCode(StatusCodes.Status201Created, region);
    }

    [HttpPut("regions/{code}")]
    public async Task<ActionResult<PriceRegionDto>> UpdateRegion(string code, [FromBody] UpdatePriceRegionRequest request) =>
        Ok(await _mediator.Send(new UpdatePriceRegionCommand(code.Trim().ToUpperInvariant(), request.Name, request.Currency?.Trim().ToUpperInvariant() ?? string.Empty, request.Enabled)));

    // ---- Sources ----------------------------------------------------------

    [HttpGet("sources")]
    public async Task<ActionResult<List<PriceSourceAdminDto>>> Sources([FromQuery] string? regionCode = null) =>
        Ok(await _mediator.Send(new GetPriceSourcesQuery(regionCode)));

    [HttpPost("sources")]
    public async Task<ActionResult<PriceSourceCreatedResult>> CreateSource([FromBody] SavePriceSourceRequest request)
    {
        var id = await _mediator.Send(ToCommand(null, request));
        return StatusCode(StatusCodes.Status201Created, new PriceSourceCreatedResult(id));
    }

    [HttpPut("sources/{id:guid}")]
    public async Task<IActionResult> UpdateSource(Guid id, [FromBody] SavePriceSourceRequest request)
    {
        await _mediator.Send(ToCommand(id, request));
        return NoContent();
    }

    [HttpDelete("sources/{id:guid}")]
    public async Task<IActionResult> DeleteSource(Guid id)
    {
        await _mediator.Send(new DeletePriceSourceCommand(id));
        return NoContent();
    }

    /// <summary>Run now. 409 when the API has no <c>Prices:WorkerUrl</c>; 502 when the worker does not answer.</summary>
    [HttpPost("sources/{id:guid}/run")]
    public async Task<ActionResult<PriceSourceRunStartedDto>> RunSource(Guid id) =>
        StatusCode(StatusCodes.Status202Accepted, await _mediator.Send(new RunPriceSourceCommand(id)));

    // ---- Aliases and the review queue -------------------------------------

    /// <summary><c>status</c> is waiting, matched, auto or ignored; leave it out for all. <c>queue=true</c> is the same as waiting.</summary>
    [HttpGet("aliases")]
    public async Task<ActionResult<PagedResult<PriceSourceAliasDto>>> Aliases(
        [FromQuery] Guid? sourceId = null, [FromQuery] bool queue = false, [FromQuery] string? status = null, [FromQuery] string? search = null,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 50) =>
        Ok(await _mediator.Send(new GetPriceAliasesQuery(sourceId, queue ? PriceAliasReads.Waiting : status, search, page, pageSize)));

    /// <summary>Matches a product to a food, or ignores it. The price last seen is stored at once; the answer says whether it was.</summary>
    [HttpPut("aliases/{id:guid}")]
    public async Task<ActionResult<PriceMatchResultDto>> UpdateAlias(Guid id, [FromBody] UpdatePriceAliasRequest request) =>
        Ok(await _mediator.Send(new UpdatePriceAliasCommand(id, request.FoodId, request.Quantity, request.Unit, request.Ignored)));

    /// <summary>Takes a match back with the prices it stored. Only a person matches the product again.</summary>
    [HttpPost("aliases/{id:guid}/undo")]
    public async Task<IActionResult> UndoAlias(Guid id)
    {
        await _mediator.Send(new UndoPriceMatchCommand(id));
        return NoContent();
    }

    /// <summary>Matches every waiting product that is plainly one food and stores its price. Safe to repeat.</summary>
    [HttpPost("aliases/accept-clear")]
    public async Task<ActionResult<AcceptClearPriceMatchesResult>> AcceptClear() =>
        Ok(await _mediator.Send(new AcceptClearPriceMatchesCommand()));

    /// <summary>Maps each product to its suggested food and package size, and stores its price. Skipped products come back with a reason.</summary>
    [HttpPost("aliases/accept-suggestions")]
    public async Task<ActionResult<AcceptPriceAliasSuggestionsResult>> AcceptSuggestions([FromBody] AcceptPriceAliasSuggestionsRequest request) =>
        Ok(await _mediator.Send(new AcceptPriceAliasSuggestionsCommand(request.AliasIds ?? [])));

    // ---- The price book ---------------------------------------------------

    /// <summary>The stored prices, newest first, by region, food, source or part of a food's name.</summary>
    [HttpGet("prices")]
    public async Task<ActionResult<PagedResult<FoodPriceDto>>> Prices(
        [FromQuery] string? regionCode = null, [FromQuery] Guid? foodId = null, [FromQuery] Guid? sourceId = null,
        [FromQuery] string? search = null, [FromQuery] int page = 1, [FromQuery] int pageSize = 50) =>
        Ok(await _mediator.Send(new GetFoodPricesQuery(regionCode, foodId, sourceId, search, page, pageSize)));

    [HttpDelete("prices/{id:guid}")]
    public async Task<IActionResult> DeletePrice(Guid id)
    {
        await _mediator.Send(new DeleteFoodPriceCommand(id));
        return NoContent();
    }

    [HttpPost("prices")]
    public async Task<ActionResult<FoodPriceCreatedResult>> CreatePrice([FromBody] CreateManualPriceRequest request)
    {
        var id = await _mediator.Send(new CreateManualPriceCommand(
            request.FoodId, request.RegionCode, request.Price, request.Quantity, request.Unit, request.Confidence, request.ObservedAt));
        return StatusCode(StatusCodes.Status201Created, new FoodPriceCreatedResult(id));
    }

    /// <summary>Adds the starter foods (USDA SR Legacy generics and estimated Ethiopian staples) to the shared catalogue. Safe to repeat.</summary>
    [HttpPost("import-starter-foods")]
    public async Task<ActionResult<ImportStarterFoodsResult>> ImportStarterFoods() =>
        Ok(await _mediator.Send(new ImportStarterFoodsCommand()));

    /// <summary>Writes the Addis Ababa staples as Estimated prices for the catalogue foods that match. Safe to repeat.</summary>
    [HttpPost("seed-staples")]
    public async Task<ActionResult<SeedStaplePricesResult>> SeedStaples() =>
        Ok(await _mediator.Send(new SeedStaplePricesCommand()));

    // ---- Reports ----------------------------------------------------------

    [HttpGet("reports")]
    public async Task<ActionResult<PagedResult<PriceReportDto>>> Reports(
        [FromQuery] string? status = "Open", [FromQuery] int page = 1, [FromQuery] int pageSize = 50) =>
        Ok(await _mediator.Send(new GetPriceReportsQuery(status, page, pageSize)));

    [HttpPost("reports/{id:guid}/accept")]
    public async Task<IActionResult> Accept(Guid id, [FromBody] ResolvePriceReportRequest? request)
    {
        await _mediator.Send(new ResolvePriceReportCommand(id, Accept: true, request?.Note));
        return NoContent();
    }

    [HttpPost("reports/{id:guid}/reject")]
    public async Task<IActionResult> Reject(Guid id, [FromBody] ResolvePriceReportRequest? request)
    {
        await _mediator.Send(new ResolvePriceReportCommand(id, Accept: false, request?.Note));
        return NoContent();
    }

    private static SavePriceSourceCommand ToCommand(Guid? id, SavePriceSourceRequest request) => new(
        id, request.Name ?? string.Empty, request.Kind ?? string.Empty, request.RegionCode ?? string.Empty,
        request.Url, request.ScraperKey, request.Schedule, request.Enabled, request.IgnoreRobots);
}
