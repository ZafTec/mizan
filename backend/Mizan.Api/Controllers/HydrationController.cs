using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Mizan.Api.Authorization;
using Mizan.Application.Drinks;
using Mizan.Contracts.Nutrition;

namespace Mizan.Api.Controllers;

/// <summary>What the person drinks, against a daily target (docs/ARCHITECTURE.md#hydration).</summary>
[ApiController]
[Route("api/[controller]")]
[Authorize(Policy = AuthPolicies.UserOrMcp)]
public class HydrationController : ControllerBase
{
    private readonly IMediator _mediator;

    public HydrationController(IMediator mediator) => _mediator = mediator;

    /// <summary>A day's drinks and total; today in the person's time zone without a date.</summary>
    [HttpGet]
    public async Task<ActionResult<HydrationDayDto>> GetDay([FromQuery] DateOnly? date = null) =>
        Ok(await _mediator.Send(new GetHydrationDayQuery(date)));

    [HttpPost("drinks")]
    public async Task<ActionResult<DrinkResult>> LogDrink([FromBody] LogDrinkCommand command) =>
        Ok(await _mediator.Send(command));

    /// <summary>Changes a drink's amount, name or day. 404 for one that is not the person's.</summary>
    [HttpPut("drinks/{id:guid}")]
    public async Task<ActionResult<DrinkResult>> UpdateDrink(Guid id, [FromBody] UpdateDrinkRequest change) =>
        Ok(await _mediator.Send(new UpdateDrinkCommand(id, change)));

    /// <summary>Removes a drink and answers with its day as it is now.</summary>
    [HttpDelete("drinks/{id:guid}")]
    public async Task<ActionResult<HydrationDayDto>> DeleteDrink(Guid id) =>
        Ok(await _mediator.Send(new DeleteDrinkCommand(id)));

    [HttpPut("target")]
    public async Task<ActionResult<HydrationDayDto>> SetTarget([FromBody] SetHydrationTargetRequest body) =>
        Ok(await _mediator.Send(new SetHydrationTargetCommand(body.TargetMl)));
}
