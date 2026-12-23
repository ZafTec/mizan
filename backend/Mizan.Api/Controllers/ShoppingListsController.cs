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
/// Shopping lists and their items. Household members read a household list;
/// the owner and members allowed to edit lists write to it. Generation from a
/// plan lives under the plan: POST /api/MealPlans/{id}/shopping-list.
/// </summary>
[ApiController]
[Route("api/[controller]")]
[Authorize(Policy = AuthPolicies.UserOrMcp)]
public class ShoppingListsController : ControllerBase
{
    private readonly IMediator _mediator;

    public ShoppingListsController(IMediator mediator) => _mediator = mediator;

    [HttpGet]
    public async Task<ActionResult<PagedResult<ShoppingListSummaryDto>>> GetShoppingLists([FromQuery] GetShoppingListsQuery query)
        => Ok(await _mediator.Send(query));

    /// <summary>Takes the id or the slug (#283).</summary>
    [HttpGet("{key}")]
    public async Task<ActionResult<ShoppingListDetailDto>> GetShoppingList(string key, [FromServices] IRecordKeys keys)
    {
        var id = await keys.IdAsync<Mizan.Domain.Entities.ShoppingList>(key, HttpContext.RequestAborted);
        var result = await _mediator.Send(new GetShoppingListQuery(id));
        if (result is null) return NotFound();
        return Ok(result);
    }

    /// <summary>Answers with the new list's id, as before, so existing clients keep working.</summary>
    [HttpPost]
    public async Task<ActionResult<Guid>> CreateShoppingList([FromBody] CreateShoppingListRequest request)
    {
        var id = await _mediator.Send(new CreateShoppingListCommand(request.Name, request.HouseholdId));
        return CreatedAtAction(nameof(GetShoppingList), new { key = id }, id);
    }

    [HttpPut("{id}")]
    public async Task<IActionResult> UpdateShoppingList([RecordKey<Mizan.Domain.Entities.ShoppingList>] Guid id, [FromBody] UpdateShoppingListRequest request)
    {
        await _mediator.Send(new UpdateShoppingListCommand(id, request.Name, request.Budget));
        return NoContent();
    }

    [HttpDelete("{id}")]
    public async Task<IActionResult> DeleteShoppingList([RecordKey<Mizan.Domain.Entities.ShoppingList>] Guid id)
    {
        await _mediator.Send(new DeleteShoppingListCommand(id));
        return NoContent();
    }

    /// <summary>Answers with the new item's id.</summary>
    [HttpPost("{id}/items")]
    public async Task<ActionResult<Guid>> AddItem([RecordKey<Mizan.Domain.Entities.ShoppingList>] Guid id, [FromBody] AddShoppingListItemRequest request)
        => Ok(await _mediator.Send(new AddShoppingListItemCommand(id, request)));

    [HttpPut("items/{itemId:guid}")]
    public async Task<IActionResult> UpdateItem(Guid itemId, [FromBody] UpdateShoppingListItemRequest request)
    {
        await _mediator.Send(new UpdateShoppingListItemCommand(itemId, request));
        return NoContent();
    }

    [HttpDelete("items/{itemId:guid}")]
    public async Task<IActionResult> DeleteItem(Guid itemId)
    {
        await _mediator.Send(new DeleteShoppingListItemCommand(itemId));
        return NoContent();
    }

    [HttpPatch("items/{itemId:guid}/toggle")]
    public async Task<IActionResult> ToggleItem(Guid itemId, [FromBody] ToggleShoppingListItemRequest request)
    {
        await _mediator.Send(new ToggleShoppingListItemCommand(itemId, request.IsChecked));
        return NoContent();
    }

    /// <summary>What was paid for the line. It ticks the line, counts against the list's budget and prices the person's next plans.</summary>
    [HttpPut("items/{itemId:guid}/paid")]
    public async Task<ActionResult<ShoppingItemPaidResult>> PayItem(Guid itemId, [FromBody] PayShoppingListItemRequest request)
        => Ok(await _mediator.Send(new PayShoppingListItemCommand(itemId, request.Price, request.Quantity, request.Unit)));

    [HttpDelete("items/{itemId:guid}/paid")]
    public async Task<IActionResult> ClearPaid(Guid itemId)
    {
        await _mediator.Send(new ClearPaidShoppingListItemCommand(itemId));
        return NoContent();
    }

    /// <summary>Removes the ticked lines. A line with a paid price stays, because the budget is counted from it.</summary>
    [HttpPost("{id}/clear-checked")]
    public async Task<ActionResult<ClearCheckedResult>> ClearChecked([RecordKey<Mizan.Domain.Entities.ShoppingList>] Guid id)
        => Ok(await _mediator.Send(new ClearCheckedShoppingListItemsCommand(id)));
}
