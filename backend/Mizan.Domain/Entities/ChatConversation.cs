namespace Mizan.Domain.Entities;

public class ChatConversation
{
    public Guid Id { get; set; }
    public Guid TrainerClientRelationshipId { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }

    /// <summary>When the coach last had the conversation on screen, with its newest messages. The client's is next to it.</summary>
    public DateTime? TrainerLookedAt { get; set; }
    public DateTime? ClientLookedAt { get; set; }

    /// <summary>Someone who looks at a conversation says so every 15 seconds; one missed time still counts as looking.</summary>
    private static readonly TimeSpan Looking = TimeSpan.FromSeconds(35);

    /// <summary>Whether <paramref name="userId"/> has the conversation on screen. Needs <see cref="Relationship"/>.</summary>
    public bool IsOnScreenOf(Guid userId, DateTime now) =>
        (Relationship.TrainerId == userId ? TrainerLookedAt : ClientLookedAt) is { } at && now - at < Looking;

    public void LookedAtBy(Guid userId, DateTime now)
    {
        if (Relationship.TrainerId == userId) TrainerLookedAt = now;
        else ClientLookedAt = now;
    }

    // Navigation properties
    public virtual TrainerClientRelationship Relationship { get; set; } = null!;
    public virtual ICollection<ChatMessage> Messages { get; set; } = new List<ChatMessage>();
}
