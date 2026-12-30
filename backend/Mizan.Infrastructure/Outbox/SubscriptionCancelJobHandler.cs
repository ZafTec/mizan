using System.Text.Json;
using Mizan.Application.Common;
using Mizan.Application.Interfaces;
using Mizan.Domain.Entities;

namespace Mizan.Infrastructure.Outbox;

/// <summary>
/// Ends a deleted account's paid plan at Paddle, at once. An outage or a refusal is retried; when the attempts run out
/// the job waits in <b>Jobs</b>, where an administrator retries it, because the person is still being billed.
/// </summary>
public sealed class SubscriptionCancelJobHandler : IOutboxHandler
{
    private const string AlreadyCanceled = "subscription_is_canceled_action_invalid";
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private readonly IPaddleApiClient _paddle;

    public SubscriptionCancelJobHandler(IPaddleApiClient paddle) => _paddle = paddle;

    public string Type => OutboxJobTypes.SubscriptionCancel;

    public async Task HandleAsync(string payload, CancellationToken cancellationToken)
    {
        SubscriptionCancel job;
        try { job = JsonSerializer.Deserialize<SubscriptionCancel>(payload, Json) ?? throw new OutboxPermanentException("The queued cancellation was empty."); }
        catch (JsonException ex) { throw new OutboxPermanentException("The queued cancellation could not be read.", ex); }

        try
        {
            await _paddle.CancelNowAsync(job.SubscriptionId, cancellationToken);
        }
        catch (PaddleRequestException ex) when (ex.Code == AlreadyCanceled)
        {
            // Ended before the account went, or by an earlier attempt whose answer was lost.
        }
    }
}
