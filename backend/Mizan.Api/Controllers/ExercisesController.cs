using Mizan.Api.Authorization;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Mizan.Application.Commands;
using Mizan.Application.Queries;

namespace Mizan.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class ExercisesController : ControllerBase
{
    private readonly IMediator _mediator;

    public ExercisesController(IMediator mediator)
    {
        _mediator = mediator;
    }

    [HttpGet]
    [Authorize(Policy = AuthPolicies.OptionalUserOrMcp)]
    public async Task<ActionResult<GetExercisesResult>> GetExercises([FromQuery] GetExercisesQuery query)
    {
        var result = await _mediator.Send(query);
        return Ok(result);
    }

    /// <summary>The caller's last sets and records in each exercise given; one never done is left out.</summary>
    [HttpGet("performance")]
    [Authorize(Policy = AuthPolicies.UserOrMcp)]
    public async Task<ActionResult<IReadOnlyList<ExercisePerformanceDto>>> Performance([FromQuery] List<Guid> ids) =>
        Ok(await _mediator.Send(new GetExercisePerformanceQuery(ids)));

    /// <summary>One exercise with how it is done, and the caller's records and sessions in it.</summary>
    [HttpGet("{id:guid}/history")]
    [Authorize(Policy = AuthPolicies.UserOrMcp)]
    public async Task<ActionResult<ExerciseHistoryDto>> History(Guid id, [FromQuery] int page = 1, [FromQuery] int pageSize = 20) =>
        await _mediator.Send(new GetExerciseHistoryQuery(id, page, pageSize)) is { } history ? Ok(history) : NotFound();

    [HttpPost]
    [Authorize(Policy = AuthPolicies.UserOrMcp)]
    public async Task<ActionResult<CreateExerciseResult>> CreateExercise([FromBody] CreateExerciseCommand command)
    {
        var result = await _mediator.Send(command);
        return CreatedAtAction(nameof(GetExercises), result);
    }

    [HttpPut("{id:guid}")]
    [Authorize(Policy = AuthPolicies.UserOrMcp)]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpdateExerciseCommand command)
    {
        if (id != command.Id) return BadRequest(new { errorCode = "id_mismatch", error = "Route and body IDs must match" });
        await _mediator.Send(command); return NoContent();
    }

    [HttpDelete("{id:guid}")]
    [Authorize(Policy = AuthPolicies.UserOrMcp)]
    public async Task<IActionResult> Delete(Guid id) { await _mediator.Send(new DeleteExerciseCommand(id)); return NoContent(); }

    [HttpPut("{id:guid}/model")]
    [Authorize(Policy = AuthPolicies.RequireAdmin)]
    public async Task<IActionResult> SetModel(Guid id, [FromBody] SetModelRequest body)
    {
        await _mediator.Send(new SetExerciseModelCommand(id, body.ModelUrl));
        return NoContent();
    }

    public record SetModelRequest(string? ModelUrl);

    [HttpPost("{id:guid}/promote")]
    [Authorize(Policy = AuthPolicies.RequireAdmin)]
    public async Task<IActionResult> Promote(Guid id) { await _mediator.Send(new PromoteExerciseCommand(id)); return NoContent(); }
}
