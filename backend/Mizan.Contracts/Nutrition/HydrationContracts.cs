namespace Mizan.Contracts.Nutrition;

/// <summary>
/// A day's hydration (GET /api/Hydration): what was drunk against the target. Every figure is the
/// server's, so no client adds volumes up.
/// </summary>
public sealed record HydrationDayDto(
    DateOnly Date,
    int TotalMl,
    int TargetMl,
    int RemainingMl,
    /// <summary>The share of the target reached, 0 to 100.</summary>
    int Percent,
    IReadOnlyList<DrinkDto> Drinks);

/// <summary>One drink. <paramref name="DiaryEntryId"/> names the meal row that holds its nutrition, for a drink that has any.</summary>
public sealed record DrinkDto(Guid Id, string Name, int VolumeMl, DateOnly Date, DateTime LoggedAt, Guid? DiaryEntryId = null);

/// <summary>Body of POST /api/Hydration/drinks: water, or another drink without nutrition. One with calories goes to POST /api/Meals with <c>volumeMl</c>.</summary>
public record LogDrinkRequest
{
    public int VolumeMl { get; init; }

    /// <summary>What it was; water when left out.</summary>
    public string? Name { get; init; }

    /// <summary>The day. Left out, it is today in the person's time zone.</summary>
    public DateOnly? Date { get; init; }

    /// <summary>When it was drunk; now by default.</summary>
    public DateTime? LoggedAt { get; init; }
}

/// <summary>Body of PUT /api/Hydration/drinks/{id}: what is sent changes, the rest stays.</summary>
public record UpdateDrinkRequest
{
    public int? VolumeMl { get; init; }
    public string? Name { get; init; }
    public DateOnly? Date { get; init; }
}

/// <summary>Body of PUT /api/Hydration/target. Null goes back to the default.</summary>
public record SetHydrationTargetRequest(int? TargetMl);

/// <summary>A saved drink with the day it is on, so a client shows the new total without asking again.</summary>
public sealed record DrinkResult(DrinkDto Drink, HydrationDayDto Day);
