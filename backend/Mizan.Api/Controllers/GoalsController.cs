using Mizan.Api.Authorization;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Mizan.Application.Commands;
using Mizan.Application.Queries;

namespace Mizan.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Policy = AuthPolicies.UserOrMcp)]
public class GoalsController : ControllerBase
{
    private readonly IMediator _mediator;

    public GoalsController(IMediator mediator)
    {
        _mediator = mediator;
    }

    [HttpGet]
    public async Task<ActionResult<UserGoalDto?>> GetCurrentGoal()
    {
        var result = await _mediator.Send(new GetUserGoalQuery());
        return Ok(result);
    }

    // Not Pro-gated: consumed by the (free) meals and body-measurements pages
    // to draw goal-target reference lines, not just the Pro trends dashboard.
    /// <summary>
    /// The share of the calories each macro target takes, for the goal form's split bar while the person types.
    /// Nothing is read or written.
    /// </summary>
    [HttpGet("split")]
    public ActionResult<Mizan.Domain.Goals.MacroSplit> GetSplit(
        [FromQuery] int? calories, [FromQuery] decimal? protein, [FromQuery] decimal? carbs, [FromQuery] decimal? fat) =>
        Ok(Mizan.Domain.Goals.GoalHints.Split(calories, protein, carbs, fat));

    /// <summary>
    /// The calories a person uses in a day, for the goal form while the person types. It is a POST so that age,
    /// weight and height stay out of the address; nothing is read or written.
    /// </summary>
    [HttpPost("estimate")]
    public ActionResult<Mizan.Domain.Goals.EnergyEstimateResult> Estimate(
        [FromBody] Mizan.Domain.Goals.EnergyEstimateInput input) =>
        Ok(Mizan.Domain.Goals.EnergyEstimate.For(input));

    [HttpGet("history")]
    public async Task<ActionResult<List<UserGoalDto>>> GetGoalHistory()
    {
        var result = await _mediator.Send(new GetUserGoalHistoryQuery());
        return Ok(result);
    }

    [HttpPost]
    public async Task<ActionResult<CreateUserGoalResult>> CreateGoal([FromBody] CreateUserGoalCommand command)
    {
        var result = await _mediator.Send(command);
        if (!result.Success)
            return BadRequest(result.Message);
        return CreatedAtAction(nameof(GetCurrentGoal), new { id = result.Id }, result);
    }

    [HttpPost("progress")]
    public async Task<ActionResult<RecordGoalProgressResult>> RecordProgress([FromBody] RecordGoalProgressCommand command)
    {
        var result = await _mediator.Send(command);
        if (!result.Success)
            return BadRequest(result.Message);
        return Ok(result);
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> DeleteGoal(Guid id)
    {
        var deleted = await _mediator.Send(new DeleteUserGoalCommand(id));
        return deleted ? NoContent() : NotFound();
    }

    [HttpDelete("progress/{id:guid}")]
    public async Task<IActionResult> DeleteProgress(Guid id)
    {
        var deleted = await _mediator.Send(new DeleteGoalProgressCommand(id));
        return deleted ? NoContent() : NotFound();
    }

    // Not Pro-gated: /goal/dashboard is a spine nav destination (Progress),
    // not a secondary feature - paywalling it would paywall the nav itself.
    [HttpGet("progress")]
    public async Task<ActionResult<GoalProgressHistoryDto>> GetProgressHistory([FromQuery] int days = 30)
    {
        var result = await _mediator.Send(new GetGoalProgressHistoryQuery { Days = days });
        return Ok(result);
    }
}

