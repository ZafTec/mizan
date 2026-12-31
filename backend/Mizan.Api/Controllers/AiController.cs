using Mizan.Api.Routing;
using Mizan.Api.Authorization;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Mizan.Application.Ai;
using Mizan.Application.Ai.Tools;
using Mizan.Application.Contact;
using Mizan.Application.Exceptions;
using Mizan.Application.Interfaces;
using Mizan.Contracts.Ai;
using Mizan.Contracts.Coaching;
using Mizan.Domain.Media;
using Mizan.Infrastructure.Ai;

namespace Mizan.Api.Controllers;

/// <summary>
/// What the user controls about the assistant: what it may see, and what they
/// have spent. Both live here rather than under Nutrition, because neither is
/// about food - see docs/AI.md.
/// </summary>
[ApiController]
[Route("api/[controller]")]
// UserOrMcp, so the assistant is reachable from an MCP client as well as the
// website. The MCP token carries the user's own principal - same person, same
// consent, same quota - so this widens the client, not the access.
[Authorize(Policy = AuthPolicies.UserOrMcp)]
public class AiController : ControllerBase
{
    private readonly IMediator _mediator;
    private readonly INutritionAiService _ai;
    private readonly ICurrentUserService _currentUser;
    private readonly AnalysisPhotos _photos;

    public AiController(
        IMediator mediator,
        INutritionAiService ai,
        ICurrentUserService currentUser,
        AnalysisPhotos photos)
    {
        _mediator = mediator;
        _ai = ai;
        _currentUser = currentUser;
        _photos = photos;
    }

    [HttpGet("consent")]
    public async Task<ActionResult<AiConsentDto>> GetConsent()
        => Ok(await _mediator.Send(new GetAiConsentQuery()));

    [HttpPut("consent")]
    public async Task<ActionResult<AiConsentDto>> UpdateConsent([FromBody] UpdateAiConsentCommand command)
        => Ok(await _mediator.Send(command));

    [HttpGet("usage")]
    public async Task<ActionResult<MyAiUsageDto>> GetUsage([FromQuery] int days = 14)
        => Ok(await _mediator.Send(new GetMyAiUsageQuery(days)));

    /// <summary>
    /// One turn. Not Pro-gated: free gets a small daily allowance and Pro a
    /// working one, and IAiQuotaService is what decides - a policy attribute
    /// here would be a second, drifting copy of the gating table
    /// (docs/AI.md).
    /// </summary>
    [HttpPost("chat")]
    public async Task<ActionResult<AiChatTurnDto>> Chat([FromBody] AiChatRequest request)
        => Ok(await _mediator.Send(new SendAiChatMessageCommand(
            request.ThreadId, request.Message ?? string.Empty, ClientContext: request.ClientContext)));

    /// <summary>
    /// The conversation a chat app continues, and any app context waiting for the person's next
    /// message (docs/AI.md#app-context). Reads only; no model call.
    /// </summary>
    [HttpGet("conversation")]
    public async Task<ActionResult<AiConversationDto>> Conversation()
        => Ok(await _mediator.Send(new GetAiConversationQuery()));

    /// <summary>
    /// Reports a fact into the current conversation, such as a step of a guided form, without asking
    /// the model anything, so no allowance is spent.
    /// </summary>
    [HttpPost("conversation/context")]
    public async Task<ActionResult<AiConversationDto>> AddContext([FromBody] AiContextNoteRequest request)
        => Ok(await _mediator.Send(new AddAiContextNoteCommand(request.Note ?? string.Empty, request.HoldMinutes)));

    /// <summary>
    /// A turn with a photo attached. Separate from the JSON endpoint because
    /// it is multipart, not because it is a different conversation - the reply
    /// lands in the same thread.
    /// </summary>
    [HttpPost("chat/image")]
    [RequestSizeLimit(PhotoLimits.MaxRequestBytes)]
    public async Task<ActionResult<AiChatTurnDto>> ChatWithImage(
        IFormFile image,
        [FromForm] string? message,
        [FromForm] Guid? threadId,
        CancellationToken cancellationToken)
    {
        if (image is null || image.Length == 0)
        {
            throw new DomainValidationException("No image was uploaded.");
        }

        if (image.Length > PhotoLimits.MaxBytes)
        {
            throw new DomainValidationException(PhotoLimits.Problem);
        }

        using var buffer = new MemoryStream();
        await image.CopyToAsync(buffer, cancellationToken);
        var bytes = buffer.ToArray();

        // The bytes decide, not the Content-Type header (docs/ARCHITECTURE.md#storage-caching-and-jobs).
        var contentType = ImageFormat.Detect(
            bytes.AsSpan(0, Math.Min(ImageFormat.HeaderBytes, bytes.Length)));

        if (contentType is null or "image/gif")
        {
            throw new DomainValidationException("That file is not a JPEG, PNG or WebP image.");
        }

        // Kept with the turn, on the same 30-day clock as an analysis photo, and deletable by its owner
        // the same way (docs/AI.md#logging-a-meal-from-words-or-a-photo). A storage failure answers the
        // photo without keeping it.
        var userId = _currentUser.UserId ?? throw new UnauthorizedAccessException();
        var storedUrl = await _photos.StoreAsync(
            userId, bytes, contentType, ImageFormat.Extension(contentType), cancellationToken, name: "chat");

        return Ok(await _mediator.Send(
            new SendAiChatMessageCommand(
                threadId,
                string.IsNullOrWhiteSpace(message) ? "What is in this photo?" : message.Trim(),
                new AiImageRef(bytes, contentType),
                storedUrl),
            cancellationToken));
    }

    /// <summary>
    /// Proposals for the rest of today. A POST because it costs money and
    /// writes a ledger row - a GET invites a prefetch that quietly spends
    /// someone's allowance.
    /// </summary>
    [HttpPost("suggestions")]
    public async Task<ActionResult<MealSuggestionResult>> Suggestions()
    {
        return Ok(await _mediator.Send(new SuggestMealsCommand()));
    }

    /// <summary>
    /// One turn of onboarding. Unlike chat, the model here has tools, so the
    /// response says what it actually did.
    /// </summary>
    [HttpPost("onboarding")]
    public async Task<ActionResult<AiOnboardingTurnDto>> Onboarding(
        [FromBody] SendAiOnboardingMessageCommand command)
        => Ok(await _mediator.Send(command));

    /// <summary>
    /// The setup conversation so far, so a half-finished setup resumes instead
    /// of starting over. 204 when the user has never begun one.
    /// </summary>
    [HttpGet("onboarding")]
    public async Task<ActionResult<AiChatThreadDetailDto>> GetOnboarding()
    {
        var thread = await _mediator.Send(new GetAiOnboardingThreadQuery());
        return thread is null ? NoContent() : Ok(thread);
    }

    /// <summary>The allowlist, so the UI can say what onboarding is able to do before it starts.</summary>
    [HttpGet("onboarding/tools")]
    public ActionResult<IReadOnlyList<AiToolSummary>> OnboardingTools()
        => Ok(AiToolCatalogue.Onboarding
            .Select(tool => new AiToolSummary(tool.Name, tool.Description))
            .ToList());

    /// <summary>
    /// A coach asking about one client. Read-only over the client's log, and
    /// billed to the coach (docs/AI.md#consent).
    /// </summary>
    [HttpPost("clients/{clientId:guid}/ask")]
    [Authorize(Policy = AuthPolicies.RequireTrainer)]
    public async Task<ActionResult<AiTrainerAnswerDto>> AskAboutClient(
        Guid clientId, [FromBody] AskClientRequest body)
        => Ok(await _mediator.Send(new AskAboutClientCommand(clientId, body.ThreadId, body.Message)));

    [HttpGet("threads")]
    public async Task<ActionResult<IReadOnlyList<AiChatThreadDto>>> ListThreads([FromQuery] int take = 30)
        => Ok(await _mediator.Send(new ListAiChatThreadsQuery(take)));

    /// <summary>Takes the id or the slug (#287). The newest page, or with <c>before</c> the page before that message.</summary>
    [HttpGet("threads/{key}")]
    public async Task<ActionResult<AiChatThreadDetailDto>> GetThread(string key, [FromServices] IRecordKeys keys, [FromQuery] Guid? before = null)
    {
        var id = await keys.IdAsync<Mizan.Domain.Entities.AiChatThread>(key, HttpContext.RequestAborted);
        return Ok(await _mediator.Send(new GetAiChatThreadQuery(id, before)));
    }

    /// <summary>The person's own name for the conversation (#369). Mizan never replaces it.</summary>
    [HttpPut("threads/{id}")]
    public async Task<ActionResult<AiChatThreadDto>> RenameThread(
        [RecordKey<Mizan.Domain.Entities.AiChatThread>] Guid id, [FromBody] RenameAiChatThreadRequest body)
        => Ok(await _mediator.Send(new RenameAiChatThreadCommand(id, body.Title)));

    [HttpDelete("threads/{id}")]
    public async Task<IActionResult> DeleteThread([RecordKey<Mizan.Domain.Entities.AiChatThread>] Guid id)
    {
        await _mediator.Send(new DeleteAiChatThreadCommand(id));
        return NoContent();
    }

    /// <summary>
    /// Sends one of the person's own answers to the administrators' contact inbox. Sending it again changes nothing.
    /// </summary>
    [HttpPut("messages/{id:guid}/report")]
    public async Task<IActionResult> ReportAnswer(Guid id, [FromBody] ReportAiAnswerRequest body)
    {
        await _mediator.Send(new ReportAiAnswerCommand(id, body.Reason));
        return NoContent();
    }

    /// <summary>
    /// The public keys a gateway verifies the assistant's end-user token with (RFC 7517), at the
    /// root well-known address and under /api, which reaches the API with no proxy route of its own.
    /// Anonymous and cacheable; 404 while the token is off (docs/AI.md#behind-a-gateway).
    /// </summary>
    [HttpGet("/.well-known/jwks.json")]
    [HttpGet("/api/.well-known/jwks.json")]
    [AllowAnonymous]
    [ProducesResponseType<AiJsonWebKeySet>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<AiJsonWebKeySet>> GetEndUserKeys([FromServices] AiEndUserTokens tokens, CancellationToken cancellationToken)
    {
        var keys = await tokens.GetKeysAsync(cancellationToken);
        if (keys.Keys.Count == 0) return NotFound();
        // Short, so a gateway that caches the set sees a rotated key within minutes.
        Response.Headers.CacheControl = "public, max-age=300";
        return Ok(keys);
    }

    [HttpGet("usage/global")]
    [Authorize(Policy = AuthPolicies.RequireAdmin)]
    public async Task<ActionResult<GlobalAiUsageDto>> GetGlobalUsage()
        => Ok(await _mediator.Send(new GetGlobalAiUsageQuery()));
}

public record AiToolSummary(string Name, string Description);

