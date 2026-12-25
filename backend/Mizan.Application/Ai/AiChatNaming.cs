using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Mizan.Application.Exceptions;
using Mizan.Application.Interfaces;
using Mizan.Contracts.Ai;
using Mizan.Domain.Ai;
using Mizan.Domain.Entities;

namespace Mizan.Application.Ai;

/// <summary>Queued with the first answer of a conversation. Carries no words of it: the job reads them when it runs.</summary>
public sealed record AiChatNameJob(Guid ThreadId);

/// <summary>
/// Names a conversation from its first question and answer (docs/AI.md#conversation-names, #369).
/// Runs after the answer has gone out, so nobody waits for it. A name the person gave, or that is
/// already written, is left alone, and a model that is off or refuses leaves the opening message as the name.
/// </summary>
public sealed class AiChatNaming
{
    /// <summary>How many of the person's other names the model is told to differ from.</summary>
    private const int OtherNames = 20;

    private readonly IMizanDbContext _context;
    private readonly INutritionAiService _ai;

    public AiChatNaming(IMizanDbContext context, INutritionAiService ai)
    {
        _context = context;
        _ai = ai;
    }

    public async Task NameAsync(AiChatNameJob job, CancellationToken cancellationToken)
    {
        var thread = await _context.AiChatThreads.AsNoTracking()
            .Where(t => t.Id == job.ThreadId && t.Kind == AiChatThreadKind.Chat)
            .Select(t => new { t.Id, t.UserId, t.Title })
            .FirstOrDefaultAsync(cancellationToken);
        if (thread is null) return;

        var opening = await _context.AiChatMessages.AsNoTracking()
            .Where(m => m.ThreadId == thread.Id && m.Role != AiChatRole.Context)
            .OrderBy(m => m.CreatedAt).ThenBy(m => m.Id)
            .Take(2)
            .Select(m => new AiChatHistoryTurn(m.Role == AiChatRole.User, m.Content, false))
            .ToListAsync(cancellationToken);
        if (opening.Count == 0 || thread.Title != ChatTitle.FromMessage(opening[0].Content)) return;

        var others = await _context.AiChatThreads.AsNoTracking()
            .Where(t => t.UserId == thread.UserId && t.Kind == AiChatThreadKind.Chat && t.Id != thread.Id)
            .OrderByDescending(t => t.UpdatedAt)
            .Take(OtherNames)
            .Select(t => t.Title)
            .ToListAsync(cancellationToken);

        var name = ChatTitle.FromModel(await _ai.NameConversationAsync(thread.UserId, opening, others, cancellationToken));
        if (name is null) return;

        // Conditional, so a name the person gives while the model is writing wins.
        await _context.AiChatThreads
            .Where(t => t.Id == thread.Id && t.Title == thread.Title)
            .ExecuteUpdateAsync(t => t.SetProperty(x => x.Title, name), cancellationToken);
    }
}

/// <summary>The person's own name for a conversation. It is kept: naming never replaces it.</summary>
public record RenameAiChatThreadCommand(Guid Id, string Title) : IRequest<AiChatThreadDto>;

public class RenameAiChatThreadCommandValidator : AbstractValidator<RenameAiChatThreadCommand>
{
    public RenameAiChatThreadCommandValidator()
    {
        RuleFor(c => c.Title).NotEmpty().WithMessage("Give the conversation a name.")
            .MaximumLength(ChatTitle.MaxLength).WithMessage($"A name has at most {ChatTitle.MaxLength} characters.");
    }
}

public class RenameAiChatThreadCommandHandler : IRequestHandler<RenameAiChatThreadCommand, AiChatThreadDto>
{
    private readonly IMizanDbContext _context;
    private readonly ICurrentUserService _currentUser;

    public RenameAiChatThreadCommandHandler(IMizanDbContext context, ICurrentUserService currentUser)
    {
        _context = context;
        _currentUser = currentUser;
    }

    public async Task<AiChatThreadDto> Handle(RenameAiChatThreadCommand request, CancellationToken cancellationToken)
    {
        var userId = _currentUser.UserId ?? throw new UnauthorizedAccessException();
        var thread = await _context.AiChatThreads
            .FirstOrDefaultAsync(t => t.Id == request.Id && t.UserId == userId && t.Kind == AiChatThreadKind.Chat, cancellationToken)
            ?? throw new EntityNotFoundException("Chat thread", request.Id);

        // UpdatedAt orders the list by the last message, so a new name does not move the conversation.
        thread.Title = ChatTitle.FromPerson(request.Title);
        await _context.SaveChangesAsync(cancellationToken);
        return new AiChatThreadDto(thread.Id, thread.Title, thread.UpdatedAt, thread.Slug);
    }
}
