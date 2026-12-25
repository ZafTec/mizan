using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Mizan.Contracts.Recipes;
using Mizan.Domain.Recipes;
using Mizan.Telegram.Backend;

namespace Mizan.Telegram.Bot;

/// <summary>
/// <c>/recipe</c>: write out a recipe in one message (#213). The first line is the title and,
/// after a bar, the servings; each line after it is an ingredient. A line that starts with grams
/// is linked to the catalogue food of that name when the search finds exactly that food, or only
/// one; a line that is only a link is a source (#356); a numbered line ("1. Fry the garlic") is a step (#361); any other line is kept as written, and the API
/// reads the amount in it (#355). The recipe goes through the same
/// <c>POST /api/Recipes</c> the website uses, and the reply is the nutrition the API worked out.
/// The bot sums nothing itself.
/// </summary>
public sealed partial class RecipeHandler
{
    public const string Command = "/recipe";

    public const string Usage =
        "Write the recipe in one message, e.g.\n"
        + "<code>/recipe Chipotle steak alfredo | 10\n"
        + "1700 g lean top round\n"
        + "565 g protein pasta\n"
        + "salt to taste</code>\n"
        + "The first line is the title and the servings. Put grams first on each ingredient so I can link it to a food. "
        + "Number the steps, like <code>1. Fry the garlic</code>, and they become the method. "
        + "A line that is only a link is kept as the recipe's source.";

    private const int SearchSize = 5;

    private readonly TelegramClient _telegram;
    private readonly MizanApiClient _api;
    private readonly TelegramBotOptions _options;
    private readonly ChatContext _context;
    private readonly Func<ApiResult<object>, string> _explain;

    public RecipeHandler(
        TelegramClient telegram, MizanApiClient api, ChatContext context, TelegramBotOptions options, Func<ApiResult<object>, string> explain)
    {
        _telegram = telegram;
        _api = api;
        _context = context;
        _options = options;
        _explain = explain;
    }

    /// <summary>One line of the message: grams and a food name, or a note kept as written.</summary>
    internal sealed record Line(string Text, decimal? Grams, string? FoodName);

    /// <summary>The message read as a recipe, or null with no title or no ingredient.</summary>
    internal sealed record Draft(string Title, int Servings, IReadOnlyList<Line> Lines, IReadOnlyList<string> Sources, IReadOnlyList<string> Steps);

    internal static Draft? Parse(string argument)
    {
        var rows = argument.Replace("\r", string.Empty).Split('\n')
            .Select(r => r.Trim())
            .Where(r => r.Length > 0)
            .ToList();
        if (rows.Count < 2) return null;

        var header = rows[0].Split('|', 2);
        var title = header[0].Trim();
        if (title.Length == 0) return null;
        var servings = 1;
        if (header.Length == 2 && (!int.TryParse(header[1].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out servings) || servings <= 0))
            return null;

        var sources = rows.Skip(1).Where(IsLink).ToList();
        var steps = rows.Skip(1).Select(row => StepLine().Match(row)).Where(m => m.Success).Select(m => m.Groups[1].Value).ToList();
        var lines = rows.Skip(1).Where(row => !IsLink(row) && !StepLine().IsMatch(row)).Select(row =>
        {
            var match = GramsLine().Match(row);
            return match.Success
                && decimal.TryParse(match.Groups[1].Value.Replace(',', '.'), NumberStyles.Number, CultureInfo.InvariantCulture, out var grams)
                && grams > 0
                ? new Line(row, grams, match.Groups[2].Value.Trim())
                : new Line(row, null, null);
        }).ToList();
        return lines.Count == 0 ? null : new Draft(title, servings, lines, sources, steps);
    }

    /// <summary>A row that is one web address with its scheme, so "salt.pepper" stays an ingredient.</summary>
    private static bool IsLink(string row) =>
        row.Contains("://", StringComparison.Ordinal) && RecipeSourceRules.Clean(row) is not null;

    public async Task HandleCommandAsync(long chatId, ResolvedUser user, string argument, CancellationToken ct)
    {
        if (Parse(argument) is not { } draft)
        {
            await _telegram.SendMessageAsync(chatId, Usage, ct: ct);
            return;
        }

        await _telegram.SendTypingAsync(chatId, ct);

        var ingredients = new List<CreateRecipeIngredientDto>();
        var linked = new List<string>();
        foreach (var line in draft.Lines)
        {
            var food = line.FoodName is null ? null : await FindFoodAsync(user, line.FoodName, ct);
            if (food is not null) linked.Add($"{line.Text} → {food.Name}");
            ingredients.Add(new CreateRecipeIngredientDto
            {
                FoodId = food?.Id,
                IngredientText = line.Text,
                Amount = line.Grams,
                Unit = line.Grams is null ? null : "g",
            });
        }

        var created = await _api.SendForResultAsync<CreatedRecipe>(
            user.UserId, HttpMethod.Post, "api/Recipes",
            new CreateRecipeRequest
            {
                Title = draft.Title,
                Servings = draft.Servings,
                Ingredients = ingredients,
                Steps = draft.Steps.Count == 0 ? null : draft.Steps.Select(text => new RecipeStepInput { Text = text }).ToList(),
                Sources = draft.Sources.Count == 0 ? null : draft.Sources.Select(url => new RecipeSourceDto { Url = url }).ToList(),
            }, ct);
        if (!created.Ok || created.Value is not { } recipe)
        {
            await _telegram.SendMessageAsync(chatId, Escape(_explain(new ApiResult<object>(false, null, created.Problem, created.Status))), ct: ct);
            return;
        }

        var detail = await _api.GetAsAsync<RecipeDetail>(user.UserId, $"api/Recipes/{recipe.Id}", ct);
        await _telegram.SendMessageAsync(chatId, Reply(recipe, draft, detail, linked), ct: ct);
        await _context.ReportAsync(user,
            $"The /recipe command saved the recipe \"{recipe.Title}\" ({recipe.Id}), {draft.Servings} servings, with {draft.Lines.Count} ingredient lines, {linked.Count} of them linked to foods.",
            ct);
    }

    private string Reply(CreatedRecipe recipe, Draft draft, RecipeDetail? detail, IReadOnlyList<string> linked)
    {
        var text = new StringBuilder()
            .Append("Saved <b>").Append(Escape(recipe.Title)).Append("</b>, ")
            .Append(draft.Servings).Append(draft.Servings == 1 ? " serving" : " servings")
            .Append(draft.Steps.Count switch { 0 => ".", 1 => ", 1 step.", var count => $", {count} steps." });

        if (detail?.Nutrition is { CaloriesPerServing: { } kcal } n)
        {
            text.Append("\nPer serving: ")
                .Append(Number(kcal)).Append(" kcal, P ").Append(Number(n.ProteinGrams))
                .Append(" g, C ").Append(Number(n.CarbsGrams)).Append(" g, F ").Append(Number(n.FatGrams)).Append(" g.");
        }
        else if (detail is { UnresolvedIngredients.Count: > 0 })
        {
            text.Append("\nThe nutrition waits on a food for: ")
                .Append(Escape(string.Join("; ", detail.UnresolvedIngredients))).Append('.');
        }
        else
        {
            text.Append("\nNo ingredient has a food and grams, so there is no nutrition yet.");
        }

        if (linked.Count > 0)
            text.Append("\n\nLinked:\n").Append(string.Join('\n', linked.Select(l => "• " + Escape(l))));
        text.Append("\n\nLink the rest or adjust it at ").Append(_options.PublicUrl.TrimEnd('/')).Append("/recipes/").Append(string.IsNullOrEmpty(recipe.Slug) ? recipe.Id.ToString("D") : recipe.Slug);
        return text.ToString();
    }

    /// <summary>The food whose name is exactly the line's, or the only one the search finds.</summary>
    private async Task<FoodHit?> FindFoodAsync(ResolvedUser user, string name, CancellationToken ct)
    {
        var query = $"api/Foods/search?SearchTerm={Uri.EscapeDataString(name)}&PageSize={SearchSize}";
        var found = await _api.GetAsAsync<FoodPage>(user.UserId, query, ct);
        if (found?.Items is not { Count: > 0 } items) return null;
        return items.FirstOrDefault(f => string.Equals(f.Name.Trim(), name, StringComparison.OrdinalIgnoreCase))
            ?? (items.Count == 1 ? items[0] : null);
    }

    private static string Number(decimal? value) =>
        (value ?? 0m).ToString("0.#", CultureInfo.InvariantCulture);

    private static string Escape(string value) =>
        value.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;");

    [GeneratedRegex(@"^(\d+(?:[.,]\d+)?)\s*(?:g|gr|gram|grams)\b\.?\s+(?:of\s+)?(.+)$", RegexOptions.IgnoreCase)]
    private static partial Regex GramsLine();

    /// <summary>"1. Fry the garlic" or "2) Add the rice"; "1.5 cups" and "2 eggs" are ingredients.</summary>
    [GeneratedRegex(@"^\d{1,2}[.)]\s+(\p{L}.*)$")]
    private static partial Regex StepLine();

    private sealed record CreatedRecipe(Guid Id, string Slug, string Title);

    private sealed record FoodHit(Guid Id, string Name);

    private sealed record FoodPage(List<FoodHit> Items);

    private sealed record RecipeDetail(RecipeNutrition? Nutrition, List<string> UnresolvedIngredients);

    private sealed record RecipeNutrition(decimal? CaloriesPerServing, decimal? ProteinGrams, decimal? CarbsGrams, decimal? FatGrams);
}
