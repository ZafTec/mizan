using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Mizan.Application.Exceptions;
using Mizan.Application.Interfaces;
using Mizan.Application.Ai.Tools;
using Mizan.Contracts.Ai;
using Mizan.Domain.Ai;
using Mizan.Domain.Entities;
using Mizan.Application.Features;
using Mizan.Domain.Features;

namespace Mizan.Application.Ai;

/// <summary>
/// One turn. A null thread starts a new one, which is what the first message
/// on an empty screen does.
/// </summary>
[RequiresFeature(FeatureFlags.AiAssistant)]
public record SendAiChatMessageCommand(
    Guid? ThreadId,
    string Message,
    /// <summary>An attached photo, already read and type-checked by the controller.</summary>
    AiImageRef? Image = null,
    /// <summary>Where that photo was stored, so the transcript can show it again.</summary>
    string? ImageUrl = null,
    /// <summary>Facts from the person's app at this moment (<see cref="AiChatRequest.ClientContext"/>), kept in the thread.</summary>
    string? ClientContext = null) : IRequest<AiChatTurnDto>;

public class SendAiChatMessageCommandValidator : AbstractValidator<SendAiChatMessageCommand>
{
    public SendAiChatMessageCommandValidator()
    {
        // A photo on its own is a perfectly good turn, so the message may be
        // empty when one is attached.
        RuleFor(c => c.Message).NotEmpty().When(c => c.Image is null);
        RuleFor(c => c.Message).MaximumLength(4000);
        RuleFor(c => c.ClientContext).MaximumLength(AiConversations.MaxNoteLength);
    }
}

public class SendAiChatMessageCommandHandler : IRequestHandler<SendAiChatMessageCommand, AiChatTurnDto>
{
    /// <summary>
    /// How far back a turn replays. Every earlier turn is prompt tokens paid
    /// for again, so this is a cost decision, not a memory one: ten turns is
    /// enough to follow a thread and cheap enough not to notice.
    /// </summary>
    private const int HistoryTurns = 10;

    private readonly IMizanDbContext _context;
    private readonly ICurrentUserService _currentUser;
    private readonly INutritionAiService _ai;
    private readonly AiConversations _conversations;
    private readonly IOutbox _outbox;

    public SendAiChatMessageCommandHandler(
        IMizanDbContext context, ICurrentUserService currentUser, INutritionAiService ai, AiConversations conversations, IOutbox outbox)
    {
        _context = context;
        _currentUser = currentUser;
        _ai = ai;
        _conversations = conversations;
        _outbox = outbox;
    }

    public async Task<AiChatTurnDto> Handle(
        SendAiChatMessageCommand request, CancellationToken cancellationToken)
    {
        var userId = _currentUser.UserId ?? throw new UnauthorizedAccessException();
        var message = request.Message.Trim();

        var (thread, isNew) = await ResolveThreadAsync(userId, request.ThreadId, message, cancellationToken);
        var history = isNew ? new List<AiChatHistoryTurn>() : (await HistoryAsync(thread.Id, cancellationToken)).ToList();

        // App context rides just before the message it explains. The same fact twice in a row is
        // stored once: a client resends what is still waiting with every message.
        var clientContext = string.IsNullOrWhiteSpace(request.ClientContext) ? null : request.ClientContext.Trim();
        var storeContext = clientContext is not null
            && await _conversations.LastNoteAsync(thread.Id, cancellationToken) != clientContext;
        if (storeContext) history.Add(new AiChatHistoryTurn(false, clientContext!, IsContext: true));

        // The provider call happens before either message is written, and a new thread is not
        // tracked until it answers: a turn refused for any reason (quota, an outage, a gateway's
        // limit or content refusal) keeps neither the message nor a reply, and opens no empty
        // thread, even when a tool saved its own work during the turn (docs/AI.md#provider-errors).
        var turn = await _ai.GetNutritionAdviceAsync(
            userId, message, history, cancellationToken, thread.Summary, request.Image);
        if (isNew) _context.AiChatThreads.Add(thread);

        var now = _conversations.Now;
        var reply = new AiChatMessage
        {
            Id = Guid.CreateVersion7(),
            ThreadId = thread.Id,
            Role = AiChatRole.Assistant,
            Content = turn.Content,
            PromptVersionId = turn.PromptVersionId,
            CreatedAt = now.AddMilliseconds(1),
        };

        var stored = new AiChatMessage
        {
            Id = Guid.CreateVersion7(),
            ThreadId = thread.Id,
            Role = AiChatRole.User,
            Content = message,
            ImageUrl = request.ImageUrl,
            CreatedAt = now,
        };
        if (storeContext) _conversations.AddNote(thread, clientContext!, now.AddMilliseconds(-1));
        _context.AiChatMessages.Add(stored);
        _context.AiChatMessages.Add(reply);
        thread.UpdatedAt = now;
        // The waiting context has had its answer; it stays in the thread as a note.
        if (clientContext is not null)
        {
            thread.PendingContext = null;
            thread.PendingContextUntil = null;
        }
        // The opening message names the conversation until a short name is written from it (#369).
        var firstAnswer = isNew || thread.Title == AddAiContextNoteCommandHandler.UntitledThread;
        if (firstAnswer)
        {
            thread.Title = ChatTitle.FromMessage(message);
            await _outbox.EnqueueAsync(
                OutboxJobTypes.AiChatName, new AiChatNameJob(thread.Id), $"{OutboxJobTypes.AiChatName}:{thread.Id}", cancellationToken);
        }

        await _context.SaveChangesAsync(cancellationToken);
        await RefreshSummaryAsync(userId, thread, cancellationToken);

        return new AiChatTurnDto(
            thread.Id,
            thread.Title,
            new AiChatMessageDto(stored.Id, true, stored.Content, stored.CreatedAt, stored.ImageUrl),
            new AiChatMessageDto(reply.Id, false, reply.Content, reply.CreatedAt),
            turn.Performed,
            turn.Cards,
            turn.ConsentRequired,
            turn.Sources);
    }

    /// <summary>
    /// Folds anything that has scrolled out of the replay window into the
    /// thread's summary.
    ///
    /// Runs after the turn is saved and never throws: the user has already had
    /// their answer, and losing a summary refresh is not worth failing a
    /// request that has otherwise succeeded.
    /// </summary>
    private async Task RefreshSummaryAsync(
        Guid userId, AiChatThread thread, CancellationToken cancellationToken)
    {
        var total = await _context.AiChatMessages
            .CountAsync(m => m.ThreadId == thread.Id, cancellationToken);

        // Everything still replayed verbatim needs no summarising.
        var fallenOut = total - HistoryTurns;
        if (fallenOut <= thread.SummarisedThrough) return;

        var pending = await _context.AiChatMessages.AsNoTracking()
            .Where(m => m.ThreadId == thread.Id)
            .OrderBy(m => m.CreatedAt)
            .Skip(thread.SummarisedThrough)
            .Take(fallenOut - thread.SummarisedThrough)
            .Select(m => new { m.Role, m.Content })
            .ToListAsync(cancellationToken);

        if (pending.Count == 0) return;

        var summary = await _ai.SummariseAsync(
            userId,
            thread.Summary,
            pending.Select(m => new AiChatHistoryTurn(m.Role == AiChatRole.User, m.Content, m.Role == AiChatRole.Context)).ToList(),
            cancellationToken);

        if (string.IsNullOrWhiteSpace(summary)) return;

        thread.Summary = summary;
        thread.SummarisedThrough = fallenOut;
        await _context.SaveChangesAsync(cancellationToken);
    }

    /// <summary>The thread to continue, or a new one the caller adds once the turn has an answer.</summary>
    private async Task<(AiChatThread Thread, bool IsNew)> ResolveThreadAsync(
        Guid userId, Guid? threadId, string firstMessage, CancellationToken cancellationToken)
    {
        if (threadId is { } id)
        {
            return (await _context.AiChatThreads
                .FirstOrDefaultAsync(t => t.Id == id && t.UserId == userId, cancellationToken)
                ?? throw new EntityNotFoundException("Chat thread", id), false);
        }

        var thread = new AiChatThread
        {
            Id = Guid.CreateVersion7(),
            UserId = userId,
            Title = ChatTitle.FromMessage(firstMessage),
            CreatedAt = _conversations.Now,
            UpdatedAt = _conversations.Now,
        };

        return (thread, true);
    }

    private async Task<IReadOnlyList<AiChatHistoryTurn>> HistoryAsync(
        Guid threadId, CancellationToken cancellationToken)
    {
        var recent = await _context.AiChatMessages.AsNoTracking()
            .Where(m => m.ThreadId == threadId)
            .OrderByDescending(m => m.CreatedAt)
            .Take(HistoryTurns)
            .Select(m => new { m.Role, m.Content, m.CreatedAt })
            .ToListAsync(cancellationToken);

        return recent
            .OrderBy(m => m.CreatedAt)
            .Select(m => new AiChatHistoryTurn(m.Role == AiChatRole.User, m.Content, m.Role == AiChatRole.Context))
            .ToList();
    }
}

public record DeleteAiChatThreadCommand(Guid Id) : IRequest;

public class DeleteAiChatThreadCommandHandler : IRequestHandler<DeleteAiChatThreadCommand>
{
    private readonly IMizanDbContext _context;
    private readonly ICurrentUserService _currentUser;

    public DeleteAiChatThreadCommandHandler(IMizanDbContext context, ICurrentUserService currentUser)
    {
        _context = context;
        _currentUser = currentUser;
    }

    public async Task Handle(DeleteAiChatThreadCommand request, CancellationToken cancellationToken)
    {
        var userId = _currentUser.UserId ?? throw new UnauthorizedAccessException();

        var deleted = await _context.AiChatThreads
            .Where(t => t.Id == request.Id && t.UserId == userId)
            .ExecuteDeleteAsync(cancellationToken);

        if (deleted == 0) throw new EntityNotFoundException("Chat thread", request.Id);
    }
}


public record AiOnboardingTurnDto(
    Guid ThreadId,
    AiChatMessageDto Reply,
    IReadOnlyList<AiToolInvocation> Performed);

/// <summary>
/// One turn of onboarding. Same thread store as chat, because it is the same
/// conversation from the user's point of view - what differs is that the model
/// has tools (docs/AI.md).
/// </summary>
public record SendAiOnboardingMessageCommand(Guid? ThreadId, string Message)
    : IRequest<AiOnboardingTurnDto>;

public class SendAiOnboardingMessageCommandValidator : AbstractValidator<SendAiOnboardingMessageCommand>
{
    public SendAiOnboardingMessageCommandValidator()
    {
        RuleFor(c => c.Message).NotEmpty().MaximumLength(4000);
    }
}

public class SendAiOnboardingMessageCommandHandler
    : IRequestHandler<SendAiOnboardingMessageCommand, AiOnboardingTurnDto>
{
    private const int HistoryTurns = 12;
    private const string ThreadTitle = "Getting set up";

    private readonly IMizanDbContext _context;
    private readonly ICurrentUserService _currentUser;
    private readonly INutritionAiService _ai;

    public SendAiOnboardingMessageCommandHandler(
        IMizanDbContext context, ICurrentUserService currentUser, INutritionAiService ai)
    {
        _context = context;
        _currentUser = currentUser;
        _ai = ai;
    }

    public async Task<AiOnboardingTurnDto> Handle(
        SendAiOnboardingMessageCommand request, CancellationToken cancellationToken)
    {
        var userId = _currentUser.UserId ?? throw new UnauthorizedAccessException();
        var message = request.Message.Trim();

        var thread = await ResolveThreadAsync(userId, request.ThreadId, cancellationToken);

        var history = await _context.AiChatMessages.AsNoTracking()
            .Where(m => m.ThreadId == thread.Id)
            .OrderByDescending(m => m.CreatedAt)
            .Take(HistoryTurns)
            .Select(m => new { m.Role, m.Content, m.CreatedAt })
            .ToListAsync(cancellationToken);

        var turn = await _ai.RunOnboardingTurnAsync(
            userId,
            message,
            history.OrderBy(m => m.CreatedAt)
                .Select(m => new AiChatHistoryTurn(m.Role == AiChatRole.User, m.Content))
                .ToList(),
            cancellationToken);

        var now = DateTime.UtcNow;
        var reply = new AiChatMessage
        {
            Id = Guid.CreateVersion7(),
            ThreadId = thread.Id,
            Role = AiChatRole.Assistant,
            Content = turn.Content,
            PromptVersionId = turn.PromptVersionId,
            CreatedAt = now.AddMilliseconds(1),
        };

        _context.AiChatMessages.Add(new AiChatMessage
        {
            Id = Guid.CreateVersion7(),
            ThreadId = thread.Id,
            Role = AiChatRole.User,
            Content = message,
            CreatedAt = now,
        });
        _context.AiChatMessages.Add(reply);
        thread.UpdatedAt = now;

        await _context.SaveChangesAsync(cancellationToken);

        return new AiOnboardingTurnDto(
            thread.Id,
            new AiChatMessageDto(reply.Id, false, reply.Content, reply.CreatedAt),
            turn.Performed);
    }

    private async Task<AiChatThread> ResolveThreadAsync(
        Guid userId, Guid? threadId, CancellationToken cancellationToken)
    {
        if (threadId is { } id)
        {
            return await _context.AiChatThreads
                .FirstOrDefaultAsync(t => t.Id == id && t.UserId == userId, cancellationToken)
                ?? throw new EntityNotFoundException("Chat thread", id);
        }

        // Setup is one conversation per user, not one per visit. Starting a
        // fresh thread here is what used to strand a half-finished setup: the
        // rows were still in the database, but the next turn began with no
        // history and the model asked everything again.
        var existing = await _context.AiChatThreads
            .Where(t => t.UserId == userId && t.Kind == AiChatThreadKind.Onboarding)
            .OrderByDescending(t => t.UpdatedAt)
            .FirstOrDefaultAsync(cancellationToken);

        if (existing is not null) return existing;

        var thread = new AiChatThread
        {
            Id = Guid.CreateVersion7(),
            UserId = userId,
            Title = ThreadTitle,
            Kind = AiChatThreadKind.Onboarding,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,
        };

        _context.AiChatThreads.Add(thread);
        return thread;
    }
}


public record AiTrainerAnswerDto(
    Guid ThreadId,
    AiChatMessageDto Reply,
    IReadOnlyList<string> AxesSeen);

/// <summary>
/// A coach asking about one client. The relationship is checked before the
/// question reaches the model, and the answer is billed to the coach.
/// </summary>
public record AskAboutClientCommand(Guid ClientId, Guid? ThreadId, string Message)
    : IRequest<AiTrainerAnswerDto>;

public class AskAboutClientCommandValidator : AbstractValidator<AskAboutClientCommand>
{
    public AskAboutClientCommandValidator()
    {
        RuleFor(c => c.ClientId).NotEmpty();
        RuleFor(c => c.Message).NotEmpty().MaximumLength(4000);
    }
}

public class AskAboutClientCommandHandler : IRequestHandler<AskAboutClientCommand, AiTrainerAnswerDto>
{
    private const int HistoryTurns = 10;

    private readonly IMizanDbContext _context;
    private readonly ICurrentUserService _currentUser;
    private readonly ITrainerAuthorizationService _trainers;
    private readonly INutritionAiService _ai;

    public AskAboutClientCommandHandler(
        IMizanDbContext context,
        ICurrentUserService currentUser,
        ITrainerAuthorizationService trainers,
        INutritionAiService ai)
    {
        _context = context;
        _currentUser = currentUser;
        _trainers = trainers;
        _ai = ai;
    }

    public async Task<AiTrainerAnswerDto> Handle(
        AskAboutClientCommand request, CancellationToken cancellationToken)
    {
        var trainerId = _currentUser.UserId ?? throw new UnauthorizedAccessException();

        // Throws when there is no active relationship. The axis question comes
        // later, in IDataAccessPolicy; this is only "is this your client".
        await _trainers.GetRelationshipForCurrentTrainerAndClientAsync(
            request.ClientId, requireActive: true, cancellationToken);

        var thread = await ResolveThreadAsync(trainerId, request, cancellationToken);

        var history = await _context.AiChatMessages.AsNoTracking()
            .Where(m => m.ThreadId == thread.Id)
            .OrderByDescending(m => m.CreatedAt)
            .Take(HistoryTurns)
            .Select(m => new { m.Role, m.Content, m.CreatedAt })
            .ToListAsync(cancellationToken);

        var message = request.Message.Trim();
        var answer = await _ai.AskAboutClientAsync(
            trainerId,
            request.ClientId,
            message,
            history.OrderBy(m => m.CreatedAt)
                .Select(m => new AiChatHistoryTurn(m.Role == AiChatRole.User, m.Content))
                .ToList(),
            cancellationToken);

        var now = DateTime.UtcNow;
        var reply = new AiChatMessage
        {
            Id = Guid.CreateVersion7(),
            ThreadId = thread.Id,
            Role = AiChatRole.Assistant,
            Content = answer.Content,
            PromptVersionId = answer.PromptVersionId,
            CreatedAt = now.AddMilliseconds(1),
        };

        _context.AiChatMessages.Add(new AiChatMessage
        {
            Id = Guid.CreateVersion7(),
            ThreadId = thread.Id,
            Role = AiChatRole.User,
            Content = message,
            CreatedAt = now,
        });
        _context.AiChatMessages.Add(reply);
        thread.UpdatedAt = now;

        await _context.SaveChangesAsync(cancellationToken);

        return new AiTrainerAnswerDto(
            thread.Id,
            new AiChatMessageDto(reply.Id, false, reply.Content, reply.CreatedAt),
            answer.AxesSeen);
    }

    private async Task<AiChatThread> ResolveThreadAsync(
        Guid trainerId, AskAboutClientCommand request, CancellationToken cancellationToken)
    {
        if (request.ThreadId is { } id)
        {
            return await _context.AiChatThreads
                .FirstOrDefaultAsync(t => t.Id == id && t.UserId == trainerId, cancellationToken)
                ?? throw new EntityNotFoundException("Chat thread", id);
        }

        var clientName = await _context.Users.AsNoTracking()
            .Where(u => u.Id == request.ClientId)
            .Select(u => u.Name)
            .FirstOrDefaultAsync(cancellationToken);

        var thread = new AiChatThread
        {
            Id = Guid.CreateVersion7(),
            // The coach owns the thread, not the client: it is the coach's
            // working notes, and a client must not find it in their history.
            UserId = trainerId,
            Title = string.IsNullOrWhiteSpace(clientName) ? "Client" : clientName,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,
        };

        _context.AiChatThreads.Add(thread);
        return thread;
    }
}
