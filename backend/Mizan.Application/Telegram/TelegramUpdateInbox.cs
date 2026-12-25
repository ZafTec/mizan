using MediatR;
using Microsoft.EntityFrameworkCore;
using Mizan.Application.Common;
using Mizan.Application.Interfaces;
using Mizan.Contracts.Telegram;
using Mizan.Domain.Entities;

namespace Mizan.Application.Telegram;

/// <summary>Keeps one webhook update. The same update again changes nothing, whether the first one waits, runs or is done.</summary>
public record StoreTelegramUpdateCommand(long UpdateId, long ChatId, string Payload) : IRequest<Unit>;

public class StoreTelegramUpdateCommandHandler(IMizanDbContext context) : IRequestHandler<StoreTelegramUpdateCommand, Unit>
{
    public async Task<Unit> Handle(StoreTelegramUpdateCommand request, CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        await context.TelegramUpdates.Where(u => u.ReceivedAt < now - TelegramUpdate.KeepFor).ExecuteDeleteAsync(cancellationToken);

        if (await context.TelegramUpdates.AnyAsync(u => u.UpdateId == request.UpdateId, cancellationToken)) return Unit.Value;

        context.TelegramUpdates.Add(new TelegramUpdate
        {
            UpdateId = request.UpdateId,
            ChatId = request.ChatId,
            Payload = request.Payload,
            ReceivedAt = now,
        });
        try
        {
            await context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (UniqueRace.Lost(ex, "telegram_updates"))
        {
            // Telegram sent it twice at once, and the other request kept it.
        }
        return Unit.Value;
    }
}

/// <summary>
/// The next update to handle: the oldest one nobody holds, in a chat with no older one unfinished, so the messages
/// of one chat are answered in the order they were sent and different chats do not wait for each other.
/// </summary>
public record ClaimTelegramUpdateCommand : IRequest<ClaimedTelegramUpdate?>;

public class ClaimTelegramUpdateCommandHandler(IMizanDbContext context) : IRequestHandler<ClaimTelegramUpdateCommand, ClaimedTelegramUpdate?>
{
    public async Task<ClaimedTelegramUpdate?> Handle(ClaimTelegramUpdateCommand request, CancellationToken cancellationToken)
    {
        while (true)
        {
            var now = DateTime.UtcNow;
            var next = await context.TelegramUpdates.AsNoTracking()
                .Where(u => u.CompletedAt == null && (u.HeldUntil == null || u.HeldUntil <= now)
                    && !context.TelegramUpdates.Any(e => e.ChatId == u.ChatId && e.CompletedAt == null && e.UpdateId < u.UpdateId))
                .OrderBy(u => u.UpdateId)
                .FirstOrDefaultAsync(cancellationToken);
            if (next is null) return null;

            var attempts = next.Attempts + 1;
            var held = await context.TelegramUpdates
                .Where(u => u.UpdateId == next.UpdateId && u.CompletedAt == null && u.Attempts == next.Attempts)
                .ExecuteUpdateAsync(u => u
                    .SetProperty(x => x.Attempts, attempts)
                    .SetProperty(x => x.HeldUntil, now + TelegramUpdate.Lease), cancellationToken);
            if (held == 0) continue;

            return new ClaimedTelegramUpdate(
                next.UpdateId, next.ChatId, next.Payload ?? "{}",
                LastAttempt: TelegramUpdate.RetryAfter(attempts) is null, GaveUp: attempts > TelegramUpdate.MaxAttempts);
        }
    }
}

/// <summary>Ends an attempt. A failed one waits a little and runs again, until no attempt is left.</summary>
public record FinishTelegramUpdateCommand(long UpdateId, bool Succeeded) : IRequest<Unit>;

public class FinishTelegramUpdateCommandHandler(IMizanDbContext context) : IRequestHandler<FinishTelegramUpdateCommand, Unit>
{
    public async Task<Unit> Handle(FinishTelegramUpdateCommand request, CancellationToken cancellationToken)
    {
        var update = await context.TelegramUpdates
            .FirstOrDefaultAsync(u => u.UpdateId == request.UpdateId && u.CompletedAt == null, cancellationToken);
        if (update is null) return Unit.Value;

        if (!request.Succeeded && TelegramUpdate.RetryAfter(update.Attempts) is { } wait)
        {
            update.HeldUntil = DateTime.UtcNow + wait;
        }
        else
        {
            update.CompletedAt = DateTime.UtcNow;
            update.HeldUntil = null;
            update.Payload = null;
        }
        await context.SaveChangesAsync(cancellationToken);
        return Unit.Value;
    }
}

/// <summary>Lets go of what a stopped bot was handling. The bot sends it once at startup; there is one bot.</summary>
public record ReleaseTelegramUpdatesCommand : IRequest<Unit>;

public class ReleaseTelegramUpdatesCommandHandler(IMizanDbContext context) : IRequestHandler<ReleaseTelegramUpdatesCommand, Unit>
{
    public async Task<Unit> Handle(ReleaseTelegramUpdatesCommand request, CancellationToken cancellationToken)
    {
        await context.TelegramUpdates.Where(u => u.CompletedAt == null && u.HeldUntil != null)
            .ExecuteUpdateAsync(u => u.SetProperty(x => x.HeldUntil, (DateTime?)null), cancellationToken);
        return Unit.Value;
    }
}
