using Mizan.Api.Authorization;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Mizan.Application.Telegram;
using Mizan.Contracts.Telegram;

namespace Mizan.Api.Controllers;

/// <summary>
/// Account linking, from both ends.
///
/// Two audiences with two policies, deliberately not one. The user endpoints
/// are the person in a browser session issuing and revoking a code; the
/// service endpoints are the bot, which knows a Telegram id and needs to find
/// out whether it means anything. Neither can do the other's job: a browser
/// cannot claim a Telegram id, and the bot cannot mint a code.
/// </summary>
[ApiController]
[Route("api/Telegram")]
public class TelegramController : ControllerBase
{
    private readonly IMediator _mediator;

    public TelegramController(IMediator mediator) => _mediator = mediator;

    // ---- The user's side --------------------------------------------------

    [HttpGet("link")]
    [Authorize(Policy = AuthPolicies.UserOrMcp)]
    public async Task<ActionResult<TelegramLinkDto>> GetLink()
        => Ok(await _mediator.Send(new GetTelegramLinkQuery()));

    /// <summary>
    /// A fresh code and the t.me link that carries it. Five minutes, single
    /// use; asking again invalidates the last one.
    /// </summary>
    [HttpPost("link")]
    [Authorize(Policy = AuthPolicies.UserOrMcp)]
    public async Task<ActionResult<TelegramLinkCodeDto>> IssueCode()
        => Ok(await _mediator.Send(new IssueTelegramLinkCodeCommand()));

    [HttpDelete("link")]
    [Authorize(Policy = AuthPolicies.UserOrMcp)]
    public async Task<IActionResult> Unlink()
    {
        await _mediator.Send(new UnlinkTelegramCommand());
        return NoContent();
    }

    // ---- The bot's side ---------------------------------------------------

    /// <summary>
    /// Who this chat is, or 404. The bot's first call on every message, and
    /// the only thing an unlinked chat can produce.
    /// </summary>
    [HttpGet("resolve/{telegramUserId:long}")]
    [Authorize(Policy = AuthPolicies.TelegramService)]
    public async Task<ActionResult<ResolvedTelegramUser>> Resolve(long telegramUserId)
    {
        var resolved = await _mediator.Send(new ResolveTelegramUserQuery(telegramUserId));
        return resolved is null ? NotFound() : Ok(resolved);
    }

    [HttpPost("resolve")]
    [Authorize(Policy = AuthPolicies.TelegramService)]
    public async Task<ActionResult<TelegramLinkResult>> Consume([FromBody] ConsumeTelegramLinkCommand command)
        => Ok(await _mediator.Send(command));

    /// <summary>Unlinking from the phone, for the user who no longer has the browser.</summary>
    [HttpDelete("resolve/{telegramUserId:long}")]
    [Authorize(Policy = AuthPolicies.TelegramService)]
    public async Task<IActionResult> UnlinkChat(long telegramUserId)
    {
        var removed = await _mediator.Send(new UnlinkTelegramCommand(telegramUserId));
        return removed ? NoContent() : NotFound();
    }

    /// <summary>Keeps a webhook update before the bot answers Telegram. The same update again changes nothing.</summary>
    [HttpPost("updates")]
    [Authorize(Policy = AuthPolicies.TelegramService)]
    public async Task<IActionResult> StoreUpdate([FromBody] StoreTelegramUpdateRequest request)
    {
        await _mediator.Send(new StoreTelegramUpdateCommand(request.UpdateId, request.ChatId, request.Payload));
        return NoContent();
    }

    /// <summary>The next update to handle, held for the bot, or 204 when nothing waits.</summary>
    [HttpPost("updates/claim")]
    [Authorize(Policy = AuthPolicies.TelegramService)]
    public async Task<ActionResult<ClaimedTelegramUpdate>> ClaimUpdate()
        => await _mediator.Send(new ClaimTelegramUpdateCommand()) is { } next ? Ok(next) : NoContent();

    /// <summary>Ends an attempt on an update. A failed one runs again until no attempt is left.</summary>
    [HttpPost("updates/{updateId:long}/finish")]
    [Authorize(Policy = AuthPolicies.TelegramService)]
    public async Task<IActionResult> FinishUpdate(long updateId, [FromBody] FinishTelegramUpdateRequest request)
    {
        await _mediator.Send(new FinishTelegramUpdateCommand(updateId, request.Succeeded));
        return NoContent();
    }

    /// <summary>Lets go of what the bot was handling when it stopped. Sent once when the bot starts.</summary>
    [HttpPost("updates/release")]
    [Authorize(Policy = AuthPolicies.TelegramService)]
    public async Task<IActionResult> ReleaseUpdates()
    {
        await _mediator.Send(new ReleaseTelegramUpdatesCommand());
        return NoContent();
    }

    /// <summary>
    /// A session for the Mini App. The bot calls this after verifying Telegram's
    /// signed <c>initData</c>; the token comes back to the page as the ordinary
    /// <c>mizan_session</c> cookie. 404 when the chat is not linked, 403 when
    /// the account cannot sign in, 402 when it is not Pro.
    /// </summary>
    [HttpPost("sessions")]
    [Authorize(Policy = AuthPolicies.TelegramService)]
    public async Task<ActionResult<TelegramMiniAppSessionResponse>> CreateSession([FromBody] TelegramMiniAppSessionRequest request)
        => Ok(await _mediator.Send(new CreateTelegramMiniAppSessionCommand(
            request.TelegramUserId, request.IpAddress, request.UserAgent)));
}
