namespace Mizan.Contracts.Achievements;

/// <summary>How to fold an earned badge in real paper: the steps of its video, in words.</summary>
/// <param name="Achievement">The achievement's name.</param>
/// <param name="Slug">The achievement's slug.</param>
/// <param name="Model">What the badge is, such as Crane.</param>
/// <param name="Paper">The paper it takes, such as one square sheet, 15 cm.</param>
/// <param name="Traditional">True for a traditional model, false for one made for Mizan.</param>
/// <param name="Seconds">The length of the video.</param>
public record FoldGuideDto(
    string Achievement,
    string Slug,
    string Model,
    string Paper,
    bool Traditional,
    double Seconds,
    IReadOnlyList<FoldStepDto> Steps);

/// <summary>One step, and the second of the video at which it starts.</summary>
public record FoldStepDto(string Text, double StartsAt);
