namespace Mizan.Domain.Entities;

/// <summary>
/// One drink in the hydration log. It holds a volume and no nutrition: a drink with calories is also a
/// <see cref="FoodDiaryEntry"/>, named by <see cref="DiaryEntryId"/>, so nothing is counted twice.
/// </summary>
public class DrinkEntry : IChangeTracked
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }

    /// <summary>The meal row of the same drink. The two are resized, moved and removed together.</summary>
    public Guid? DiaryEntryId { get; set; }
    public DateOnly EntryDate { get; set; }
    public string Name { get; set; } = string.Empty;
    public int VolumeMl { get; set; }
    public DateTime LoggedAt { get; set; }
    public DateTime UpdatedAt { get; set; }

    public virtual User User { get; set; } = null!;
    public virtual FoodDiaryEntry? DiaryEntry { get; set; }
}
