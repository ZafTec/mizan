using Mizan.Api.Authorization;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Mizan.Application.Commands;
using Mizan.Application.Common;
using Mizan.Application.Interfaces;
using Mizan.Application.Queries;
using Mizan.Contracts.Measurements;

namespace Mizan.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Policy = AuthPolicies.UserOrMcp)]
public class BodyMeasurementsController : ControllerBase
{
    private readonly IMediator _mediator;
    private readonly ICurrentUserService _currentUser;

    public BodyMeasurementsController(IMediator mediator, ICurrentUserService currentUser)
    {
        _mediator = mediator;
        _currentUser = currentUser;
    }

    [HttpGet]
    public async Task<ActionResult<PagedResult<BodyMeasurementDto>>> GetMyMeasurements(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? sortBy = null,
        [FromQuery] string? sortOrder = null,
        [FromQuery] DateOnly? from = null,
        [FromQuery] DateOnly? to = null)
    {
        if (!_currentUser.UserId.HasValue)
        {
            return Unauthorized("User not authenticated");
        }

        var result = await _mediator.Send(new GetBodyMeasurementsQuery
        {
            UserId = _currentUser.UserId.Value,
            Page = page,
            PageSize = pageSize,
            SortBy = sortBy,
            SortOrder = sortOrder,
            From = from,
            To = to
        });
        return Ok(result);
    }

    [HttpDelete("{id:guid}")]
    public async Task<ActionResult<DeleteBodyMeasurementResult>> DeleteMeasurement(Guid id)
    {
        var result = await _mediator.Send(new DeleteBodyMeasurementCommand(id));
        if (!result.Success)
        {
            return NotFound(result);
        }
        return Ok(result);
    }

    [HttpPost]
    public async Task<ActionResult<LogBodyMeasurementResult>> LogMeasurement([FromBody] LogMeasurementRequest request)
    {
        if (!_currentUser.UserId.HasValue)
        {
            return Unauthorized("User not authenticated");
        }

        var command = new LogBodyMeasurementCommand(
            _currentUser.UserId.Value,
            request.Date ?? DateTime.UtcNow,
            request.WeightKg,
            request.BodyFatPercentage,
            request.MuscleMassKg,
            request.WaistCm,
            request.HipsCm,
            request.ChestCm,
            request.LeftArmCm,
            request.RightArmCm,
            request.LeftThighCm,
            request.RightThighCm,
            request.Notes
        );

        var result = await _mediator.Send(command);
        return Ok(result);
    }
}

