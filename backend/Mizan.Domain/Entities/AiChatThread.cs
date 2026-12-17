namespace Mizan.Domain.Entities;

public enum AiChatRole
{
    User = 0,
    Assistant = 1,

    /// <summary>
    /// A fact the app the person is using reported, such as a form they are part way through
    /// (docs/AI.md#app-context). Not their words and not the assistant's: the model reads it as
    /// background, and the transcript does not show it.
    /// </summary>
    Context = 2,
}

/// <summary>
/// Which surface owns a thread. Onboarding is a different conversation with a
/// different model setup - it has tools and the chat page does not - so the
/// two cannot be told apart by title alone, and a thread the chat page cannot
/// actually continue has no business being listed there.
/// </summary>
public enum AiChatThreadKind
{
    Chat = 0,
    Onboarding = 1,
}

/// <summary>
/// A conversation with the assistant.
///
/// This used to be a single jsonb blob called ThreadData holding "thread
/// state", which nothing ever wrote and nothing could have queried. Messages
/// are rows now: a turn traces to the prompt version that produced it, and a
/// bad answer is findable rather than buried in a serialized lump
/// (docs/AI.md).
/// </summary>
public class AiChatThread : ISlugged
{
    public Guid Id { get; set; }

    /// <summary>Names the record in page addresses and links (#279). Set when first saved; kept on rename.</summary>
    public string Slug { get; set; } = string.Empty;

    string? ISlugged.SlugSource => Title;
    string ISlugged.SlugKind => "conversation";

    public Guid UserId { get; set; }

    /// <summary>Taken from the opening question. A conversation nobody can identify is a conversation nobody returns to.</summary>
    public string Title { get; set; } = string.Empty;

    /// <summary>
    /// Which surface owns this. Onboarding keeps one long-running thread per
    /// user so setup resumes where it stopped; chat starts as many as the user
    /// likes.
    /// </summary>
    public AiChatThreadKind Kind { get; set; } = AiChatThreadKind.Chat;

    /// <summary>
    /// What the conversation established before the turns still being sent
    /// verbatim. Only the most recent turns fit in a request, so without this
    /// a long conversation silently forgets its own beginning - the user says
    /// they are vegetarian on turn two and is offered chicken on turn twelve.
    /// </summary>
    public string? Summary { get; set; }

    /// <summary>
    /// How many messages the summary already accounts for, so re-summarising
    /// only reads what has happened since.
    /// </summary>
    public int SummarisedThrough { get; set; }

    /// <summary>
    /// App context waiting for the person's next message, such as "asked which days" in a guided
    /// flow, until <see cref="PendingContextUntil"/>. A turn that carries it clears it; it is also
    /// kept as a <see cref="AiChatRole.Context"/> message.
    /// </summary>
    public string? PendingContext { get; set; }

    public DateTime? PendingContextUntil { get; set; }

    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }

    public virtual User User { get; set; } = null!;
    public virtual ICollection<AiChatMessage> Messages { get; set; } = new List<AiChatMessage>();
}

public class AiChatMessage
{
    public Guid Id { get; set; }
    public Guid ThreadId { get; set; }
    public AiChatRole Role { get; set; }
    public string Content { get; set; } = string.Empty;

    /// <summary>Which published prompt answered. Null on a user turn, and null when the built-in default answered.</summary>
    public Guid? PromptVersionId { get; set; }

    /// <summary>
    /// A photo the user sent with this turn, stored rather than discarded. The
    /// model's reply is about a picture; a transcript that kept only the words
    /// leaves the reply unreadable a week later.
    /// </summary>
    public string? ImageUrl { get; set; }

    public DateTime CreatedAt { get; set; }

    public virtual AiChatThread? Thread { get; set; }
}
