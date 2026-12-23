using Mizan.Api.Routing;
using Mizan.Api.Authorization;
using MediatR;
using Mizan.Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Mizan.Application.Commands;
using Mizan.Application.Queries;

namespace Mizan.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Policy = AuthPolicies.UserOrMcp)]
public class AchievementsController : ControllerBase
{
    private readonly IMediator _mediator;

    public AchievementsController(IMediator mediator)
    {
        _mediator = mediator;
    }

    [HttpGet]
    public async Task<ActionResult<GetAchievementsResult>> GetAchievements([FromQuery] GetAchievementsQuery query)
    {
        var result = await _mediator.Send(query);
        return Ok(result);
    }

    [HttpGet("streak")]
    public async Task<ActionResult<GetStreakResult>> GetStreak([FromQuery] string? streakType = "nutrition")
    {
        var result = await _mediator.Send(new GetStreakQuery { StreakType = streakType ?? "nutrition" });
        return Ok(result);
    }

    [HttpPost]
    [Authorize(Policy = AuthPolicies.RequireAdmin)]
    public async Task<ActionResult<CreateAchievementResult>> Create([FromBody] CreateAchievementCommand command)
    {
        var result = await _mediator.Send(command);
        return CreatedAtAction(nameof(GetById), new { key = result.Id }, result);
    }

    /// <summary>Takes the id or the slug (#286).</summary>
    [HttpGet("{key}")]
    [Authorize(Policy = AuthPolicies.RequireAdmin)]
    public async Task<ActionResult<AchievementDto>> GetById(string key, [FromServices] IRecordKeys keys)
    {
        var id = await keys.IdAsync<Mizan.Domain.Entities.Achievement>(key, HttpContext.RequestAborted);
        var match = await _mediator.Send(new Mizan.Application.Tools.Admin.GetAdminAchievementQuery(id));
        return match is null ? NotFound() : Ok(match);
    }

    [HttpPut("{id}")]
    [Authorize(Policy = AuthPolicies.RequireAdmin)]
    public async Task<IActionResult> Update([RecordKey<Mizan.Domain.Entities.Achievement>] Guid id, [FromBody] UpdateAchievementCommand command)
    {
        // The route may name the record by slug, so a body may leave its id out (#317).
        if (command.Id != Guid.Empty && id != command.Id)
            return BadRequest(new { errorCode = "id_mismatch", error = "Route and body IDs must match" });
        command = command with { Id = id };
        await _mediator.Send(command);
        return NoContent();
    }

    [HttpDelete("{id}")]
    [Authorize(Policy = AuthPolicies.RequireAdmin)]
    public async Task<IActionResult> Delete([RecordKey<Mizan.Domain.Entities.Achievement>] Guid id)
    {
        await _mediator.Send(new DeleteAchievementCommand(id));
        return NoContent();
    }

    [HttpGet("analytics")]
    [Authorize(Policy = AuthPolicies.RequireAdmin)]
    public async Task<ActionResult<GetAchievementAnalyticsResult>> Analytics([FromQuery] GetAchievementAnalyticsQuery query)
    {
        var result = await _mediator.Send(query);
        return Ok(result);
    }
}
