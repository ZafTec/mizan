using Mizan.Api.Routing;
using Mizan.Api.Authorization;
using MediatR;
using Mizan.Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Mizan.Application.Common;
using Mizan.Application.Planning;
using Mizan.Contracts.Planning;

namespace Mizan.Api.Controllers;

/// <summary>
/// Plans, templates and the entries and cook sessions inside them. Routes map
/// one to one onto commands; the rules live in Application and Domain
/// (docs/PLANNING.md). The templates routes are declared before the `{id}`
/// routes so "templates" is never read as an id.
/// </summary>
[ApiController]
[Route("api/[controller]")]
[Authorize(Policy = AuthPolicies.UserOrMcp)]
public class MealPlansController : ControllerBase
{
    private readonly IMediator _mediator;

    public MealPlansController(IMediator mediator) => _mediator = mediator;

    [HttpGet]
    public async Task<ActionResult<PagedResult<MealPlanSummaryDto>>> GetMealPlans([FromQuery] GetMealPlansQuery query)
        => Ok(await _mediator.Send(query));

    /// <summary>
    /// The viewer's active plan for a date (today by default), or 404 when none covers it. With
    /// <c>planId</c>, that plan's day instead, drafts included; the date defaults to its first day.
    /// </summary>
    [HttpGet("day")]
    public async Task<ActionResult<PlanDayViewDto>> GetPlanDay([FromQuery] DateOnly? date, [FromQuery] Guid? planId)
    {
        var result = await _mediator.Send(new GetPlanDayQuery(date, planId));
        if (result is null)
            return NotFound(planId is null
                ? new { errorCode = "no_active_plan", error = "No active plan covers that date." }
                : new { errorCode = "no_plan_day", error = "That plan has no such day." });
        return Ok(result);
    }

    /// <summary>
    /// The assistant drafts a plan: one draft per budget ceiling, each saved as Draft with its
    /// violations and cost. Metered on the planning allowance line; 429 when it is spent.
    /// </summary>
    [HttpPost("generate")]
    [ProducesResponseType(typeof(GenerateMealPlanResult), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(PlanNeedsFoodsError), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<GenerateMealPlanResult>> Generate([FromBody] GenerateMealPlanCommand command)
        => Ok(await _mediator.Send(command));

    /// <summary>
    /// The targets a macro mode gives the signed-in person, with any values already typed:
    /// a typed value wins, Keto caps carbs, HighProtein derives protein from calories.
    /// </summary>
    [HttpGet("rules/defaults")]
    public async Task<ActionResult<PlanTargetsDto>> GetRuleDefaults([FromQuery] GetPlanTargetsQuery query)
        => Ok(await _mediator.Send(query));

    /// <summary>
    /// Whether a budget can reach the daily targets with the foods and recipes that have a price, and the least a week
    /// costs. Nothing is saved and no model is asked, so a form can call it as the person types.
    /// </summary>
    [HttpGet("budget-check")]
    public async Task<ActionResult<BudgetCheckDto>> CheckBudget([FromQuery] GetBudgetCheckQuery query)
        => Ok(await _mediator.Send(query));

    [HttpGet("templates")]
    public async Task<ActionResult<List<TemplateDto>>> GetTemplates()
        => Ok(await _mediator.Send(new GetTemplatesQuery()));

    [HttpPost("templates")]
    public async Task<ActionResult<MealPlanCreatedResult>> CreateTemplate([FromBody] CreateTemplateCommand command)
    {
        var result = await _mediator.Send(command);
        return CreatedAtAction(nameof(GetMealPlanById), new { key = result.Id }, result);
    }

    [HttpPut("templates/{id:guid}")]
    public async Task<IActionResult> UpdateTemplate(Guid id, [FromBody] UpdateTemplateRequest request)
    {
        await _mediator.Send(new UpdateTemplateCommand(id, request));
        return NoContent();
    }

    [HttpDelete("templates/{id:guid}")]
    public async Task<IActionResult> DeleteTemplate(Guid id)
    {
        await _mediator.Send(new DeleteTemplateCommand(id));
        return NoContent();
    }

    [HttpPost("templates/{id:guid}/apply")]
    public async Task<ActionResult<MealPlanCreatedResult>> ApplyTemplate(Guid id, [FromBody] ApplyTemplateRequest request)
    {
        var result = await _mediator.Send(new ApplyTemplateCommand(
            id, request.StartDate, request.HouseholdId, request.Name, request.People, request.Budget, request.MakeShoppingList));
        return CreatedAtAction(nameof(GetMealPlanById), new { key = result.Id }, result);
    }

    /// <summary>Takes the id or the slug (#282).</summary>
    [HttpGet("{key}")]
    public async Task<ActionResult<MealPlanDetailDto>> GetMealPlanById(string key, [FromServices] IRecordKeys keys)
    {
        var id = await keys.IdAsync<Mizan.Domain.Entities.MealPlan>(key, HttpContext.RequestAborted);
        var result = await _mediator.Send(new GetMealPlanByIdQuery(id));
        if (result is null) return NotFound();
        return Ok(result);
    }

    [HttpPost]
    public async Task<ActionResult<MealPlanCreatedResult>> CreateMealPlan([FromBody] CreateMealPlanCommand command)
    {
        var result = await _mediator.Send(command);
        return CreatedAtAction(nameof(GetMealPlanById), new { key = result.Id }, result);
    }

    [HttpPut("{id}")]
    public async Task<IActionResult> UpdateMealPlan([RecordKey<Mizan.Domain.Entities.MealPlan>] Guid id, [FromBody] UpdateMealPlanRequest request)
    {
        await _mediator.Send(new UpdateMealPlanCommand(id, request));
        return NoContent();
    }

    [HttpDelete("{id}")]
    public async Task<IActionResult> DeleteMealPlan([RecordKey<Mizan.Domain.Entities.MealPlan>] Guid id)
    {
        await _mediator.Send(new DeleteMealPlanCommand(id));
        return NoContent();
    }

    [HttpPost("{id}/status")]
    public async Task<IActionResult> SetStatus([RecordKey<Mizan.Domain.Entities.MealPlan>] Guid id, [FromBody] SetMealPlanStatusRequest request)
    {
        await _mediator.Send(new SetMealPlanStatusCommand(id, request.Status));
        return NoContent();
    }

    [HttpPost("{id}/accept")]
    public async Task<IActionResult> Accept([RecordKey<Mizan.Domain.Entities.MealPlan>] Guid id)
    {
        await _mediator.Send(new AcceptPlanCommand(id));
        return NoContent();
    }

    [HttpPost("{id}/decline")]
    public async Task<IActionResult> Decline([RecordKey<Mizan.Domain.Entities.MealPlan>] Guid id)
    {
        await _mediator.Send(new DeclinePlanCommand(id));
        return NoContent();
    }

    [HttpPost("{id}/entries")]
    public async Task<ActionResult<PlanEntryCreatedResult>> AddEntry([RecordKey<Mizan.Domain.Entities.MealPlan>] Guid id, [FromBody] PlanEntryRequest request)
    {
        var result = await _mediator.Send(new AddPlanEntryCommand(id, request));
        return CreatedAtAction(nameof(GetMealPlanById), new { key = id }, result);
    }

    [HttpPut("{id}/entries/{entryId:guid}")]
    public async Task<IActionResult> UpdateEntry([RecordKey<Mizan.Domain.Entities.MealPlan>] Guid id, Guid entryId, [FromBody] PlanEntryRequest request)
    {
        await _mediator.Send(new UpdatePlanEntryCommand(id, entryId, request));
        return NoContent();
    }

    [HttpDelete("{id}/entries/{entryId:guid}")]
    public async Task<IActionResult> RemoveEntry([RecordKey<Mizan.Domain.Entities.MealPlan>] Guid id, Guid entryId)
    {
        await _mediator.Send(new RemovePlanEntryCommand(id, entryId));
        return NoContent();
    }

    /// <summary>The entries that could cost less, each with a cheaper swap that keeps the day's targets and what it saves.</summary>
    [HttpGet("{id}/swaps")]
    public async Task<ActionResult<PlanSwapsDto>> GetSwaps([RecordKey<Mizan.Domain.Entities.MealPlan>] Guid id, [FromQuery] int? dayIndex)
        => Ok(await _mediator.Send(new GetPlanSwapsQuery(id, dayIndex)));

    /// <summary>Writes the entry to the diary on its date and slot unless the body says otherwise.</summary>
    [HttpPost("{id}/entries/{entryId:guid}/log")]
    public async Task<ActionResult<LogPlanEntryResult>> LogEntry([RecordKey<Mizan.Domain.Entities.MealPlan>] Guid id, Guid entryId, [FromBody] LogPlanEntryRequest? request)
        => Ok(await _mediator.Send(new LogPlanEntryCommand(id, entryId, request?.Date, request?.MealType)));

    [HttpPost("{id}/prep-sessions")]
    public async Task<ActionResult<PrepSessionCreatedResult>> AddPrepSession([RecordKey<Mizan.Domain.Entities.MealPlan>] Guid id, [FromBody] PrepSessionRequest request)
    {
        var result = await _mediator.Send(new AddPrepSessionCommand(id, request));
        return CreatedAtAction(nameof(GetMealPlanById), new { key = id }, result);
    }

    [HttpPut("{id}/prep-sessions/{sessionId:guid}")]
    public async Task<IActionResult> UpdatePrepSession([RecordKey<Mizan.Domain.Entities.MealPlan>] Guid id, Guid sessionId, [FromBody] PrepSessionRequest request)
    {
        await _mediator.Send(new UpdatePrepSessionCommand(id, sessionId, request));
        return NoContent();
    }

    [HttpDelete("{id}/prep-sessions/{sessionId:guid}")]
    public async Task<IActionResult> RemovePrepSession([RecordKey<Mizan.Domain.Entities.MealPlan>] Guid id, Guid sessionId)
    {
        await _mediator.Send(new RemovePrepSessionCommand(id, sessionId));
        return NoContent();
    }

    /// <summary>Aggregates the plan into a shopping list: a new one, or the items of an existing one replaced.</summary>
    [HttpPost("{id}/shopping-list")]
    public async Task<ActionResult<GenerateShoppingListResult>> GenerateShoppingList([RecordKey<Mizan.Domain.Entities.MealPlan>] Guid id, [FromBody] GenerateShoppingListRequest? request)
    {
        var result = await _mediator.Send(new GenerateShoppingListCommand(id, request?.Name, request?.ReplaceListId));
        return Created($"/api/ShoppingLists/{result.ListId}", result);
    }
}
