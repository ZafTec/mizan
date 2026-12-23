using Mizan.Api.Routing;
using Mizan.Api.Authorization;
using MediatR;
using Mizan.Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Mizan.Application.Common;
using Mizan.Application.Contact;
using Mizan.Contracts.Admin;

namespace Mizan.Api.Controllers;

/// <summary>What people sent through the contact form, and the replies (docs/ADMIN.md#contact).</summary>
[ApiController]
[Route("api/admin/contact")]
[Authorize(Policy = AuthPolicies.RequireAdmin)]
public class AdminContactController : ControllerBase
{
    private readonly IMediator _mediator;

    public AdminContactController(IMediator mediator) => _mediator = mediator;

    [HttpGet]
    public async Task<ActionResult<PagedResult<ContactSubmissionDto>>> List([FromQuery] ListContactSubmissionsQuery query)
        => Ok(await _mediator.Send(query));

    /// <summary>Takes the id or the slug (#286).</summary>
    [HttpGet("{key}")]
    public async Task<ActionResult<ContactSubmissionDto>> Get(string key, [FromServices] IRecordKeys keys)
    {
        var id = await keys.IdAsync<Mizan.Domain.Entities.ContactSubmission>(key, HttpContext.RequestAborted);
        return Ok(await _mediator.Send(new GetContactSubmissionQuery(id)));
    }

    [HttpPost("{id}/handled")]
    public async Task<ActionResult<ContactSubmissionDto>> MarkHandled([RecordKey<Mizan.Domain.Entities.ContactSubmission>] Guid id)
        => Ok(await _mediator.Send(new MarkContactHandledCommand(id)));

    /// <summary>Emails the sender and marks the message handled. One reply per message (409 for a second).</summary>
    [HttpPost("{id}/reply")]
    public async Task<ActionResult<ContactSubmissionDto>> Reply([RecordKey<Mizan.Domain.Entities.ContactSubmission>] Guid id, [FromBody] ContactReplyRequest request)
        => Ok(await _mediator.Send(new ReplyContactCommand(id, request.Body ?? string.Empty)));
}
