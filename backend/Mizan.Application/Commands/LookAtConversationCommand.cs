using MediatR;
using Microsoft.EntityFrameworkCore;
using Mizan.Application.Exceptions;
using Mizan.Application.Interfaces;
using Mizan.Application.Notifications;

namespace Mizan.Application.Commands;

/// <summary>
/// The person has the conversation on screen, with its newest messages. The notice about them is read, and a
/// message that comes while they look sends none. A page says so each time it asks for new messages.
/// </summary>
public record LookAtConversationCommand(Guid RelationshipId) : IRequest, ISkipAudit;

public sealed class LookAtConversationCommandHandler : IRequestHandler<LookAtConversationCommand>
{
    private readonly IMizanDbContext _context;
    private readonly ICurrentUserService _currentUser;
    private readonly TimeProvider _time;

    public LookAtConversationCommandHandler(IMizanDbContext context, ICurrentUserService currentUser, TimeProvider time)
    {
        _context = context;
        _currentUser = currentUser;
        _time = time;
    }

    public async Task Handle(LookAtConversationCommand request, CancellationToken cancellationToken)
    {
        var userId = _currentUser.UserId ?? throw new UnauthorizedAccessException();
        var conversation = await _context.ChatConversations
            .Include(c => c.Relationship).ThenInclude(r => r.Trainer)
            .Include(c => c.Relationship).ThenInclude(r => r.Client)
            .FirstOrDefaultAsync(
                c => c.TrainerClientRelationshipId == request.RelationshipId
                    && (c.Relationship.TrainerId == userId || c.Relationship.ClientId == userId),
                cancellationToken)
            ?? throw new EntityNotFoundException("Conversation not found");

        var now = _time.GetUtcNow().UtcDateTime;
        conversation.LookedAtBy(userId, now);
        await _context.SaveChangesAsync(cancellationToken);

        var other = conversation.Relationship.TrainerId == userId ? conversation.Relationship.Client : conversation.Relationship.Trainer;
        var link = NotificationMessages.MessagesPath(other);
        await _context.Notifications
            .Where(n => n.UserId == userId && n.Type == NotificationMessages.MessageType && n.LinkUrl == link && n.ReadAt == null)
            .ExecuteUpdateAsync(update => update.SetProperty(n => n.ReadAt, now), cancellationToken);
    }
}
