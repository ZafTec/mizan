using Mizan.Api.Routing;
using Mizan.Api.Authorization;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Mizan.Application.Commands;
using Mizan.Application.Common;
using Mizan.Application.Interfaces;
using Mizan.Application.Queries;

namespace Mizan.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Policy = AuthPolicies.UserOrMcp)]
public class HouseholdsController : ControllerBase
{
    private readonly IMediator _mediator;
    private readonly ICurrentUserService _currentUser;

    public HouseholdsController(IMediator mediator, ICurrentUserService currentUser)
    {
        _mediator = mediator;
        _currentUser = currentUser;
    }

    // ---------- User endpoints ----------

    [HttpGet("mine")]
    public async Task<ActionResult<GetMyHouseholdsResult>> GetMine()
    {
        if (!_currentUser.UserId.HasValue) return Unauthorized();
        var result = await _mediator.Send(new GetMyHouseholdsQuery(_currentUser.UserId.Value));
        return Ok(result);
    }

    /// <summary>Takes the id or the slug (#285).</summary>
    [HttpGet("{key}")]
    public async Task<ActionResult<HouseholdDto>> GetHousehold(string key, [FromServices] IRecordKeys keys)
    {
        var id = await keys.IdAsync<Mizan.Domain.Entities.Household>(key, HttpContext.RequestAborted);
        var result = await _mediator.Send(new GetHouseholdQuery(id));
        if (result == null) return NotFound();
        return Ok(result);
    }

    [HttpPost]
    public async Task<ActionResult<Guid>> CreateHousehold([FromBody] CreateHouseholdRequest request)
    {
        if (!_currentUser.UserId.HasValue) return Unauthorized();
        var householdId = await _mediator.Send(new CreateHouseholdCommand(request.Name, _currentUser.UserId.Value));
        return CreatedAtAction(nameof(GetHousehold), new { key = householdId }, householdId);
    }

    // ---------- Active household ----------

    [HttpPut("active")]
    public async Task<ActionResult<SetActiveHouseholdResult>> SetActive([FromBody] SetActiveHouseholdRequest request)
    {
        if (!_currentUser.UserId.HasValue) return Unauthorized();
        var result = await _mediator.Send(new SetActiveHouseholdCommand(_currentUser.UserId.Value, request.HouseholdId));
        if (!result.Success) return BadRequest(result);
        return Ok(result);
    }

    // ---------- Invitations ----------

    [HttpGet("{id}/invitations")]
    public async Task<ActionResult<List<HouseholdInvitationAdminDto>>> GetInvitations([RecordKey<Mizan.Domain.Entities.Household>] Guid id)
    {
        if (!_currentUser.UserId.HasValue) return Unauthorized();
        var result = await _mediator.Send(new GetHouseholdInvitationsQuery(id, _currentUser.UserId.Value));
        if (result == null) return NotFound();
        return Ok(result);
    }

    [HttpPost("{id}/invitations")]
    public async Task<ActionResult<InviteHouseholdMemberResult>> Invite([RecordKey<Mizan.Domain.Entities.Household>] Guid id, [FromBody] InviteMemberRequest request)
    {
        if (!_currentUser.UserId.HasValue) return Unauthorized();
        var result = await _mediator.Send(new InviteHouseholdMemberCommand(
            id,
            request.Email,
            string.IsNullOrWhiteSpace(request.Role) ? "member" : request.Role,
            _currentUser.UserId.Value));
        if (!result.Success) return BadRequest(result);
        return Ok(result);
    }

    [HttpPost("invitations/{invitationId:guid}/respond")]
    public async Task<ActionResult<RespondToHouseholdInvitationResult>> Respond(Guid invitationId, [FromBody] RespondInvitationRequest request)
    {
        if (!_currentUser.UserId.HasValue) return Unauthorized();
        var result = await _mediator.Send(new RespondToHouseholdInvitationCommand(
            invitationId,
            _currentUser.UserId.Value,
            request.Action));
        if (!result.Success) return BadRequest(result);
        return Ok(result);
    }

    // ---------- Member management ----------

    [HttpDelete("{id}/members/{userId}")]
    public async Task<ActionResult<RemoveHouseholdMemberResult>> RemoveMember([RecordKey<Mizan.Domain.Entities.Household>] Guid id, [RecordKey<Mizan.Domain.Entities.User>] Guid userId)
    {
        if (!_currentUser.UserId.HasValue) return Unauthorized();
        var result = await _mediator.Send(new RemoveHouseholdMemberCommand(id, userId, _currentUser.UserId.Value));
        if (!result.Success) return BadRequest(result);
        return Ok(result);
    }

    [HttpPost("{id}/leave")]
    public async Task<ActionResult<LeaveHouseholdResult>> Leave([RecordKey<Mizan.Domain.Entities.Household>] Guid id)
    {
        if (!_currentUser.UserId.HasValue) return Unauthorized();
        var result = await _mediator.Send(new LeaveHouseholdCommand(id, _currentUser.UserId.Value));
        if (!result.Success) return BadRequest(result);
        return Ok(result);
    }

    // ---------- Owner deletion ----------

    [HttpGet("{id}/deletion")]
    public async Task<ActionResult<HouseholdDeletionResult>> GetDeletionPreview([RecordKey<Mizan.Domain.Entities.Household>] Guid id)
    {
        if (!_currentUser.UserId.HasValue) return Unauthorized();
        return DeletionResponse(await _mediator.Send(new GetHouseholdDeletionPreviewQuery(id, _currentUser.UserId.Value)));
    }

    [HttpDelete("{id}")]
    public async Task<ActionResult<HouseholdDeletionResult>> Delete([RecordKey<Mizan.Domain.Entities.Household>] Guid id, [FromBody] DeleteHouseholdRequest request)
    {
        if (!_currentUser.UserId.HasValue) return Unauthorized();
        return DeletionResponse(await _mediator.Send(
            new DeleteHouseholdCommand(id, _currentUser.UserId.Value, request.Version, request.DeletePlans)));
    }

    private ActionResult<HouseholdDeletionResult> DeletionResponse(HouseholdDeletionResult result) => result.Status switch
    {
        HouseholdDeletionStatus.NotFound => NotFound(result),
        HouseholdDeletionStatus.NotOwner => StatusCode(StatusCodes.Status403Forbidden, result),
        HouseholdDeletionStatus.Ready or HouseholdDeletionStatus.Deleted => Ok(result),
        // A preview of a household with other members is informative, not an error.
        HouseholdDeletionStatus.HasOtherMembers when HttpContext.Request.Method == HttpMethods.Get => Ok(result),
        _ => Conflict(result)
    };

    // ---------- Admin endpoints ----------

    [HttpGet("admin/all")]
    [Authorize(Policy = AuthPolicies.RequireAdmin)]
    public async Task<ActionResult<PagedResult<AdminHouseholdSummary>>> AdminListAll([FromQuery] GetAllHouseholdsQuery query)
    {
        var result = await _mediator.Send(query);
        return Ok(result);
    }

    /// <summary>One household for support: members with roles and join dates, the owner, invitations, plan and list counts.</summary>
    [HttpGet("admin/{key}")]
    [Authorize(Policy = AuthPolicies.RequireAdmin)]
    public async Task<ActionResult<Mizan.Contracts.Admin.AdminHouseholdDetailDto>> AdminGet(string key, [FromServices] IRecordKeys keys)
    {
        var id = await keys.IdAsync<Mizan.Domain.Entities.Household>(key, HttpContext.RequestAborted);
        return Ok(await _mediator.Send(new GetAdminHouseholdQuery(id)));
    }

    [HttpDelete("admin/{id}")]
    [Authorize(Policy = AuthPolicies.RequireAdmin)]
    public async Task<ActionResult<AdminDeleteHouseholdResult>> AdminDelete([RecordKey<Mizan.Domain.Entities.Household>] Guid id)
    {
        var result = await _mediator.Send(new AdminDeleteHouseholdCommand(id));
        if (!result.Success) return NotFound(result);
        return Ok(result);
    }

    [HttpDelete("admin/{id}/members/{userId}")]
    [Authorize(Policy = AuthPolicies.RequireAdmin)]
    public async Task<ActionResult<RemoveHouseholdMemberResult>> AdminRemoveMember([RecordKey<Mizan.Domain.Entities.Household>] Guid id, [RecordKey<Mizan.Domain.Entities.User>] Guid userId)
    {
        if (!_currentUser.UserId.HasValue) return Unauthorized();
        // Admins implicitly have remove rights even when not a household member;
        // RemoveHouseholdMemberCommand gates on household role, so we fake
        // admin-level membership at the controller by invoking a dedicated
        // flow, simpler: just require an explicit admin-only path that
        // bypasses the household-role check.
        var result = await _mediator.Send(new AdminRemoveHouseholdMemberCommand(id, userId));
        if (!result.Success) return BadRequest(result);
        return Ok(result);
    }
}

public record CreateHouseholdRequest(string Name);
public record SetActiveHouseholdRequest(Guid? HouseholdId);
public record InviteMemberRequest(string Email, string? Role);
public record RespondInvitationRequest(string Action);
public record DeleteHouseholdRequest(string Version, bool DeletePlans);
