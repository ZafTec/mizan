using Mizan.Contracts.Ai;
using Mizan.Contracts.Meals;
using Mizan.Contracts.Nutrition;

namespace Mizan.Application.Interfaces;

/// <summary>
/// The user-facing AI surfaces. Both go through the same three gates - quota,
/// consent, then the provider - because a surface that skips one is an
/// unmetered or unconsented call (docs/AI.md).
/// </summary>
public interface INutritionAiService
{
    /// <summary>
    /// One turn. <paramref name="history"/> is the earlier turns of the same
    /// thread, oldest first; the caller decides how far back to go, because it
    /// is the caller that pays for the tokens.
    /// </summary>
    Task<AiChatTurn> GetNutritionAdviceAsync(
        Guid userId,
        string userMessage,
        IReadOnlyList<AiChatHistoryTurn> history,
        CancellationToken cancellationToken = default,
        string? summary = null,
        AiImageRef? image = null);

    /// <summary>
    /// Folds the turns that have fallen out of the window into the running
    /// summary. Returns null when the model could not produce one, which is a
    /// reason to keep the old summary rather than to fail the conversation.
    /// </summary>
    Task<string?> SummariseAsync(
        Guid userId,
        string? existingSummary,
        IReadOnlyList<AiChatHistoryTurn> turns,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// A short name for a conversation from its first messages, as the model wrote it, or null when
    /// there is none to be had: the allowance, an outage and a refusal all leave the conversation as it is.
    /// </summary>
    Task<string?> NameConversationAsync(
        Guid userId,
        IReadOnlyList<AiChatHistoryTurn> opening,
        IReadOnlyList<string> otherNames,
        CancellationToken cancellationToken = default);

    Task<FoodAnalysisResult> AnalyzeFoodImageAsync(
        Guid userId,
        byte[] imageBytes,
        string contentType,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// The same proposal as a photo gives, from a sentence: "two eggs, toast and a coffee". A proposal and nothing more;
    /// the person confirms it before anything is logged.
    /// </summary>
    Task<FoodAnalysisResult> AnalyzeFoodTextAsync(
        Guid userId,
        string description,
        CancellationToken cancellationToken = default);

    Task<MealSuggestionResult> SuggestMealsAsync(Guid userId, CancellationToken cancellationToken = default);

    /// <summary>
    /// One turn of onboarding. The model may call allowlisted tools, which run
    /// as this user and come back in <see cref="OnboardingTurn.Performed"/> so
    /// the UI can say what it did (docs/AI.md).
    /// </summary>
    Task<OnboardingTurn> RunOnboardingTurnAsync(
        Guid userId,
        string userMessage,
        IReadOnlyList<AiChatHistoryTurn> history,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// A coach asking about one client. Read-only by construction - no tools
    /// are offered, so there is nothing to enforce at call time. The context is
    /// the intersection of what the client granted the coach and what they
    /// consented to for AI (docs/AI.md#consent).
    /// </summary>
    Task<TrainerAnswer> AskAboutClientAsync(
        Guid trainerId,
        Guid clientId,
        string question,
        IReadOnlyList<AiChatHistoryTurn> history,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// The answer plus what it was allowed to see, so the coach can tell the
/// difference between "your client is doing fine on protein" and "your client
/// has not shared their nutrition".
/// </summary>
public record TrainerAnswer(
    string Content,
    Guid? PromptVersionId,
    IReadOnlyList<string> AxesSeen);

public record OnboardingTurn(
    string Content,
    Guid? PromptVersionId,
    IReadOnlyList<AiToolInvocation> Performed);

/// <summary>
/// Proposals, not records. There is deliberately no recipe id here: the model
/// cannot know one, and a fabricated id that renders as a link is worse than
/// no link at all.
/// </summary>
public record MealSuggestionResult
{
    public List<MealSuggestion> Suggestions { get; init; } = new();

    /// <summary>Why the list is short or empty - usually "nothing was shared".</summary>
    public string? Note { get; init; }
}

/// <summary>
/// One proposal. It names a recipe by <see cref="RecipeId"/> or a food by <see cref="FoodId"/>, and its
/// nutrition is Mizan's for that recipe or food at that amount, never the model's (#175).
/// </summary>
public record MealSuggestion
{
    public string Title { get; init; } = string.Empty;
    public string Description { get; init; } = string.Empty;
    public decimal Calories { get; init; }
    public decimal Protein { get; init; }
    public decimal Carbs { get; init; }
    public decimal Fat { get; init; }

    /// <summary>The gap this fills, in the user's own numbers.</summary>
    public string Reason { get; init; } = string.Empty;

    /// <summary>The recipe, with <see cref="Servings"/>.</summary>
    public Guid? RecipeId { get; init; }
    public decimal? Servings { get; init; }

    /// <summary>The food, with <see cref="Grams"/>. <see cref="FoodName"/> is the name the model wrote, until Mizan finds it.</summary>
    public Guid? FoodId { get; init; }
    public string? FoodName { get; init; }
    public decimal? Grams { get; init; }

    /// <summary>A meal the active plan has for today and that is not logged yet; these come first.</summary>
    public Guid? PlanEntryId { get; init; }
    public Guid? PlanId { get; init; }

    /// <summary>It goes over what is left of a ceiling target, such as a low-carb limit; such suggestions come last.</summary>
    public bool OverTarget { get; init; }
}

/// <summary>An earlier turn, replayed into the next call.</summary>
/// <summary>One earlier message. <paramref name="IsContext"/> marks a fact the person's app reported, not anyone's words.</summary>
public record AiChatHistoryTurn(bool FromUser, string Content, bool IsContext = false);

/// <summary>
/// The reply plus which published version produced it, so a bad answer is
/// traceable to the exact text that caused it.
/// </summary>
public record AiChatTurn(
    string Content,
    Guid? PromptVersionId,
    IReadOnlyList<AiToolInvocation> Performed,
    IReadOnlyList<AiCardDto> Cards,
    IReadOnlyList<AiConsentRequirement> ConsentRequired,
    IReadOnlyList<AiSourceDto> Sources);

/// <summary>An image already read into memory, on its way to the model.</summary>
public record AiImageRef(byte[] Bytes, string ContentType);
