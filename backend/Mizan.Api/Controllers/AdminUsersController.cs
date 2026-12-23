using Mizan.Api.Routing;
using Mizan.Api.Authorization;
using MediatR;
using Mizan.Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Mizan.Application.Admin;
using Mizan.Application.Common;

namespace Mizan.Api.Controllers;

/// <summary>
/// User administration. This lived in the BetterAuth admin plugin and in
/// Drizzle queries inside Next.js server components; v2 moves it here with the
/// rest of identity - see docs/ARCHITECTURE.md#identity.
/// </summary>
[ApiController]
[Route("api/admin")]
[Authorize(Policy = AuthPolicies.RequireAdmin)]
public class AdminUsersController : ControllerBase
{
    private readonly IMediator _mediator;

    public AdminUsersController(IMediator mediator) => _mediator = mediator;

    [HttpGet("overview")]
    public async Task<ActionResult<AdminOverviewDto>> Overview()
        => Ok(await _mediator.Send(new GetAdminOverviewQuery()));

    /// <summary>One line per service: ok, degraded, down or notConfigured. Cached for 30 seconds.</summary>
    [HttpGet("overview/health")]
    public async Task<ActionResult<Mizan.Contracts.Admin.SystemHealthDto>> Health()
        => Ok(await _mediator.Send(new GetSystemHealthQuery()));

    /// <summary>Everything that waits for an administrator, each with the page and the action that fixes it.</summary>
    [HttpGet("needs")]
    public async Task<ActionResult<Mizan.Contracts.Admin.AdminNeedsDto>> Needs()
        => Ok(await _mediator.Send(new GetAdminNeedsQuery()));

    /// <summary>Sets a failure aside until it happens again.</summary>
    [HttpPost("needs/dismiss")]
    public async Task<IActionResult> DismissNeed([FromBody] Mizan.Contracts.Admin.DismissAdminNeedRequest request)
    {
        await _mediator.Send(new DismissAdminNeedCommand(request.NeedKey ?? string.Empty));
        return NoContent();
    }

    [HttpGet("users")]
    public async Task<ActionResult<PagedResult<AdminUserDto>>> ListUsers([FromQuery] ListAdminUsersQuery query)
        => Ok(await _mediator.Send(query));

    /// <summary>Takes the id or the slug (#284).</summary>
    [HttpGet("users/{key}")]
    public async Task<ActionResult<AdminUserDetailDto>> GetUser(string key, [FromServices] IRecordKeys keys)
    {
        var userId = await keys.IdAsync<Mizan.Domain.Entities.User>(key, HttpContext.RequestAborted);
        return Ok(await _mediator.Send(new GetAdminUserQuery(userId)));
    }

    [HttpPost("users")]
    public async Task<ActionResult<object>> CreateUser([FromBody] CreateAdminUserCommand command)
    {
        var id = await _mediator.Send(command);
        return CreatedAtAction(nameof(GetUser), new { key = id }, new { id });
    }

    [HttpPatch("users/{userId}")]
    public async Task<IActionResult> UpdateUser([RecordKey<Mizan.Domain.Entities.User>] Guid userId, [FromBody] UpdateAdminUserRequest request)
    {
        await _mediator.Send(new UpdateAdminUserCommand(
            userId, request.Role, request.Banned, request.BanReason,
            request.BanExpires, request.EmailVerified, request.NewPassword, request.Roles));
        return NoContent();
    }

    [HttpDelete("users/{userId}")]
    public async Task<IActionResult> DeleteUser([RecordKey<Mizan.Domain.Entities.User>] Guid userId)
    {
        await _mediator.Send(new DeleteAdminUserCommand(userId));
        return NoContent();
    }

    /// <summary>
    /// Opens a one-hour session as the user. The administrator's own session is kept aside and comes back when they
    /// leave. The page that called this should load the app afresh.
    /// </summary>
    [HttpPost("users/{userId}/impersonate")]
    public async Task<ActionResult<Mizan.Application.Auth.AuthUserDto>> Impersonate(
        [RecordKey<Mizan.Domain.Entities.User>] Guid userId, [FromServices] Mizan.Api.Authentication.SessionCookie cookie)
    {
        Request.Cookies.TryGetValue(Mizan.Api.Authentication.SessionCookie.Name, out var ownToken);
        var result = await _mediator.Send(new Mizan.Application.Auth.StartImpersonationCommand(
            userId, HttpContext.Connection.RemoteIpAddress?.ToString(), Request.Headers.UserAgent.ToString()));

        if (!string.IsNullOrEmpty(ownToken))
            cookie.WriteAdmin(Response, ownToken, DateTimeOffset.UtcNow.Add(Mizan.Infrastructure.Identity.SessionService.Lifetime));
        cookie.Write(Response, result.SessionToken, DateTimeOffset.UtcNow.Add(Mizan.Infrastructure.Identity.SessionService.ImpersonationLifetime));
        return Ok(result.User);
    }

    [HttpDelete("users/{userId}/sessions")]
    public async Task<IActionResult> RevokeUserSessions([RecordKey<Mizan.Domain.Entities.User>] Guid userId)
    {
        await _mediator.Send(new RevokeUserSessionsCommand(userId));
        return NoContent();
    }

    [HttpGet("sessions")]
    public async Task<ActionResult<PagedResult<AdminSessionDto>>> ListSessions([FromQuery] ListAdminSessionsQuery query)
        => Ok(await _mediator.Send(query));

    [HttpDelete("sessions/{sessionId:guid}")]
    public async Task<IActionResult> RevokeSession(Guid sessionId)
    {
        await _mediator.Send(new RevokeAdminSessionCommand(sessionId));
        return NoContent();
    }

    public record UpdateAdminUserRequest(
        string? Role,
        bool? Banned,
        string? BanReason,
        DateTime? BanExpires,
        bool? EmailVerified,
        string? NewPassword,
        IReadOnlyList<string>? Roles = null);
}
