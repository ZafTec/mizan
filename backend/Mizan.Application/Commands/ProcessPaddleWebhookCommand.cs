using System.Text.Json;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Mizan.Application.Billing;
using Mizan.Application.Common;
using Mizan.Application.Interfaces;
using Mizan.Domain.Entities;

namespace Mizan.Application.Commands;

public record ProcessPaddleWebhookCommand(string RawJson) : IRequest<ProcessPaddleWebhookResult>;

public record ProcessPaddleWebhookResult
{
    public bool Handled { get; init; }
    public bool Duplicate { get; init; }
}

public class ProcessPaddleWebhookCommandHandler
    : IRequestHandler<ProcessPaddleWebhookCommand, ProcessPaddleWebhookResult>
{
    private readonly IMizanDbContext _context;
    private readonly IEntitlementService _entitlements;
    private readonly IRuntimeOptions<PaddleOptions> _runtimeOptions;
    private readonly ILogger<ProcessPaddleWebhookCommandHandler> _logger;

    // Read once per event, so a changed lifetime price applies to the next webhook.
    private PaddleOptions _options = new();

    public ProcessPaddleWebhookCommandHandler(
        IMizanDbContext context,
        IEntitlementService entitlements,
        IRuntimeOptions<PaddleOptions> options,
        ILogger<ProcessPaddleWebhookCommandHandler> logger)
    {
        _context = context;
        _entitlements = entitlements;
        _runtimeOptions = options;
        _logger = logger;
    }

    public async Task<ProcessPaddleWebhookResult> Handle(ProcessPaddleWebhookCommand request, CancellationToken cancellationToken)
    {
        _options = await _runtimeOptions.GetAsync(cancellationToken);
        using var doc = JsonDocument.Parse(request.RawJson);
        var root = doc.RootElement;

        var eventId = GetString(root, "event_id");
        var eventType = GetString(root, "event_type");
        if (eventId is null || eventType is null)
        {
            _logger.LogWarning("Paddle webhook missing event_id or event_type; ignoring");
            return new ProcessPaddleWebhookResult { Handled = false };
        }

        // Idempotency: Paddle redelivers events. Record first, skip if already seen.
        var alreadyProcessed = await _context.PaddleWebhookEvents
            .AnyAsync(e => e.EventId == eventId, cancellationToken);
        if (alreadyProcessed)
        {
            _logger.LogInformation("Paddle webhook {EventId} ({EventType}) already processed; skipping", eventId, eventType);
            return new ProcessPaddleWebhookResult { Handled = true, Duplicate = true };
        }

        _context.PaddleWebhookEvents.Add(new PaddleWebhookEvent
        {
            Id = Guid.NewGuid(),
            EventId = eventId,
            EventType = eventType,
            ReceivedAt = DateTime.UtcNow
        });

        if (!root.TryGetProperty("data", out var data))
        {
            await _context.SaveChangesAsync(cancellationToken);
            return new ProcessPaddleWebhookResult { Handled = false };
        }

        // Another ZafTech app on the shared Paddle account. Stop before any
        // lookup: matching by customer id would otherwise attach its
        // subscription to a Mizan subscriber who paid with the same email,
        // because Paddle keeps one customer per email.
        if (PaddleSubscriptionState.BelongsToAnotherProduct(data))
        {
            _logger.LogInformation("Paddle {EventType} belongs to another product on the shared account; ignoring", eventType);
            await _context.SaveChangesAsync(cancellationToken);
            return new ProcessPaddleWebhookResult { Handled = true };
        }

        // The plan of an account that was deleted: AccountRemoval cancels it, and Paddle reports that here. There is no
        // row to keep it in, and matching by customer id could hand it to a new account with the same email.
        if (PaddleSubscriptionState.UserIdFrom(data) is { } buyer
            && !await _context.Users.AnyAsync(u => u.Id == buyer, cancellationToken))
        {
            // A checkout paid after its account went would bill nobody's account. Only logged: another environment on
            // the same Paddle account does not know the buyer either, and must not cancel their plan.
            var live = eventType.StartsWith("subscription.", StringComparison.Ordinal) && GetString(data, "status") != "canceled";
            _logger.Log(live ? LogLevel.Warning : LogLevel.Information,
                "Paddle {EventType} for {Id} is for an account that does not exist; ignoring", eventType, GetString(data, "id"));
            await _context.SaveChangesAsync(cancellationToken);
            return new ProcessPaddleWebhookResult { Handled = true };
        }

        // Paddle can deliver multiple events for one checkout (e.g. subscription.created
        // and subscription.trialing) in close succession. Two concurrent requests can
        // both see "no row for this user" and both try to insert, tripping the unique
        // index on user_id. Detect that race and retry once, which re-resolves against
        // the row the other request just committed.
        Guid? affectedUserId = null;
        for (var attempt = 0; attempt < 2; attempt++)
        {
            if (eventType.StartsWith("subscription.", StringComparison.Ordinal))
            {
                affectedUserId = ApplySubscriptionEvent(data, eventType);
            }
            else if (eventType == "transaction.completed")
            {
                affectedUserId = ApplyLifetimeIfApplicable(data);
            }

            try
            {
                await _context.SaveChangesAsync(cancellationToken);
                break;
            }
            catch (DbUpdateException ex) when (attempt == 0 && UniqueRace.Lost(ex, "IX_subscriptions_user_id"))
            {
                _logger.LogInformation("Concurrent webhook created the subscription row first for {EventId}; retrying as update", eventId);
                UniqueRace.DropPendingInserts<Subscription>(_context);
            }
        }

        if (affectedUserId is not null)
        {
            await _entitlements.InvalidateAsync(affectedUserId.Value, cancellationToken);
        }

        return new ProcessPaddleWebhookResult { Handled = true };
    }

    private Guid? ApplySubscriptionEvent(JsonElement data, string eventType)
    {
        var state = PaddleSubscriptionState.Parse(data);

        var sub = Resolve(state.UserId, state.Id, state.CustomerId);
        if (sub is null)
        {
            if (state.UserId is null)
            {
                _logger.LogWarning("Subscription event {EventType} for {SubId} has no resolvable user; skipping", eventType, state.Id);
                return null;
            }

            sub = NewSubscription(state.UserId.Value);
            _context.Subscriptions.Add(sub);
        }

        // Paddle does not deliver in order. An event whose entity is older than
        // the stored one would roll back a newer state - a cancel undone, a
        // plan switched back.
        if (state.IsOlderThan(sub))
        {
            _logger.LogInformation("Paddle {EventType} describes an older subscription state; ignoring", eventType);
            return null;
        }

        state.ApplyTo(sub, DateTime.UtcNow);
        return sub.UserId;
    }

    private Guid? ApplyLifetimeIfApplicable(JsonElement data)
    {
        // Lifetime is a one-time purchase: a completed transaction with no subscription
        // whose items include the configured Lifetime price.
        var subscriptionId = GetString(data, "subscription_id");
        if (!string.IsNullOrEmpty(subscriptionId))
        {
            return null; // subscription-related charge, handled by subscription.* events
        }

        if (string.IsNullOrEmpty(_options.LifetimePriceId) || !ContainsPriceId(data, _options.LifetimePriceId))
        {
            return null;
        }

        var userId = PaddleSubscriptionState.UserIdFrom(data);
        var customerId = GetString(data, "customer_id");

        var sub = Resolve(userId, null, customerId);
        if (sub is null)
        {
            if (userId is null)
            {
                _logger.LogWarning("Lifetime transaction has no resolvable user; skipping");
                return null;
            }

            sub = NewSubscription(userId.Value);
            _context.Subscriptions.Add(sub);
        }

        sub.Plan = "lifetime";
        sub.IsLifetime = true;
        sub.Status = "active";
        sub.PaddleCustomerId = customerId ?? sub.PaddleCustomerId;
        sub.PaddlePriceId = _options.LifetimePriceId;
        sub.UpdatedAt = DateTime.UtcNow;
        return sub.UserId;
    }

    private Subscription? Resolve(Guid? userId, string? subscriptionId, string? customerId)
    {
        // Local lookups against tracked + DB; one subscription row per user (unique index).
        if (userId is not null)
        {
            var byUser = _context.Subscriptions.Local.FirstOrDefault(s => s.UserId == userId)
                ?? _context.Subscriptions.FirstOrDefault(s => s.UserId == userId);
            if (byUser is not null) return byUser;
        }

        if (!string.IsNullOrEmpty(subscriptionId))
        {
            var bySub = _context.Subscriptions.FirstOrDefault(s => s.PaddleSubscriptionId == subscriptionId);
            if (bySub is not null) return bySub;
        }

        if (!string.IsNullOrEmpty(customerId))
        {
            var byCustomer = _context.Subscriptions.FirstOrDefault(s => s.PaddleCustomerId == customerId);
            if (byCustomer is not null) return byCustomer;
        }

        return null;
    }

    private static Subscription NewSubscription(Guid userId) => new()
    {
        Id = Guid.NewGuid(),
        UserId = userId,
        CreatedAt = DateTime.UtcNow,
        UpdatedAt = DateTime.UtcNow
    };

    private static bool ContainsPriceId(JsonElement data, string priceId)
    {
        if (!data.TryGetProperty("items", out var items) || items.ValueKind != JsonValueKind.Array)
        {
            return false;
        }

        foreach (var item in items.EnumerateArray())
        {
            if (item.TryGetProperty("price", out var price)
                && price.TryGetProperty("id", out var id)
                && id.GetString() == priceId)
            {
                return true;
            }
        }

        return false;
    }

    private static string? GetString(JsonElement el, string prop) =>
        el.TryGetProperty(prop, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
}
