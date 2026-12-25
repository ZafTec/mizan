using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Mizan.Application.Exceptions;
using Mizan.Application.Interfaces;
using Mizan.Contracts.Recipes;
using Mizan.Domain.Entities;
using Mizan.Domain.Recipes;

namespace Mizan.Application.Common;

/// <summary>What creating and changing a recipe share: its lines, its sources and the lines that still wait for a food.</summary>
internal static class RecipeWriting
{
    public static List<RecipeIngredient> Ingredients(Guid recipeId, IEnumerable<CreateRecipeIngredientDto> lines) =>
        lines.Select((line, index) =>
        {
            var (amount, unit) = IngredientLine.Measure(line.IngredientText, line.Amount, line.Unit);
            return new RecipeIngredient
            {
                Id = Guid.NewGuid(),
                RecipeId = recipeId,
                FoodId = line.FoodId,
                IngredientText = line.IngredientText,
                Amount = amount,
                Unit = unit,
                SortOrder = index,
            };
        }).ToList();

    /// <summary>The sources to store. The validator has already refused an address that cannot be cleaned.</summary>
    public static List<RecipeSource> Sources(Guid recipeId, IEnumerable<RecipeSourceDto>? sources) =>
        (sources ?? [])
            .Select(source => (Url: RecipeSourceRules.Clean(source.Url), source.Label))
            .Where(source => source.Url is not null)
            .DistinctBy(source => source.Url)
            .Select((source, index) => new RecipeSource
            {
                Id = Guid.NewGuid(),
                RecipeId = recipeId,
                Url = source.Url!,
                Label = string.IsNullOrWhiteSpace(source.Label) ? null : source.Label.Trim(),
                SortOrder = index,
            }).ToList();

    public static RecipeSourceDto Shown(RecipeSource source)
    {
        var (site, name) = RecipeSourceRules.SiteOf(source.Url);
        return new RecipeSourceDto { Url = source.Url, Label = source.Label, Site = site, SiteName = name };
    }

    /// <summary>
    /// The method to store. Steps and notes that are left out stay as they are, so a client that changes one part
    /// of a recipe never drops another.
    /// </summary>
    public static string? Method(string? current, string? instructions, List<RecipeStepInput>? steps, List<string>? notes)
    {
        if (steps is null && notes is null)
            return instructions is null ? current : string.IsNullOrWhiteSpace(instructions) ? null : instructions;
        var was = RecipeMethod.Read(instructions ?? current);
        return RecipeMethod.Write(
            steps?.Select(step => new RecipeStep(step.Text, step.Section, step.Estimated)) ?? was.Steps,
            notes ?? was.Notes);
    }

    /// <summary>The foods the lines name. Refused when one is not the owner's to use.</summary>
    public static async Task<Dictionary<Guid, Food>> FoodsAsync(
        IMizanDbContext context, IEnumerable<CreateRecipeIngredientDto> lines, Guid? ownerId, string refusal, CancellationToken cancellationToken)
    {
        var ids = lines.Where(i => i.FoodId.HasValue).Select(i => i.FoodId!.Value).Distinct().ToList();
        var foods = await context.Foods.AsNoTracking()
            .Where(f => ids.Contains(f.Id) && (f.UserId == null || f.UserId == ownerId))
            .ToDictionaryAsync(f => f.Id, cancellationToken);
        return foods.Count == ids.Count ? foods : throw new ForbiddenAccessException(refusal);
    }

    /// <summary>The measured lines that keep the recipe's nutrition from being calculated.</summary>
    public static List<string> Unresolved(IEnumerable<RecipeIngredient> ingredients, IReadOnlyDictionary<Guid, Food> foods)
    {
        RecipeNutritionCalculator.Sum(ingredients, foods, out var unresolved, out _);
        return unresolved.ToList();
    }
}

/// <summary>The limits on one ingredient line.</summary>
public class RecipeIngredientValidator : AbstractValidator<CreateRecipeIngredientDto>
{
    public RecipeIngredientValidator()
    {
        RuleFor(i => i.IngredientText).NotEmpty().MaximumLength(255);
    }
}

/// <summary>The limits on a method: how many steps and notes, how long each is, and that each reads back as what it is.</summary>
public class RecipeMethodValidator : AbstractValidator<IRecipeMethodRequest>
{
    public RecipeMethodValidator()
    {
        RuleFor(m => m.Steps!.Count).LessThanOrEqualTo(RecipeMethod.MaxSteps).When(m => m.Steps is not null)
            .WithName("Steps").WithMessage($"A recipe holds at most {RecipeMethod.MaxSteps} steps.");
        RuleForEach(m => m.Steps).SetValidator(new RecipeStepValidator());
        RuleFor(m => m.Notes!.Count).LessThanOrEqualTo(RecipeMethod.MaxNotes).When(m => m.Notes is not null)
            .WithName("Notes").WithMessage($"A recipe holds at most {RecipeMethod.MaxNotes} notes.");
        RuleForEach(m => m.Notes).MaximumLength(RecipeMethod.MaxStepLength);
    }
}

/// <summary>The limits on one step.</summary>
public class RecipeStepValidator : AbstractValidator<RecipeStepInput>
{
    public RecipeStepValidator()
    {
        RuleFor(s => s.Text).Cascade(CascadeMode.Stop).NotEmpty().MaximumLength(RecipeMethod.MaxStepLength)
            .Must(RecipeMethod.IsStep).WithMessage("A step says what to do. Put the name of a part in section and a note in notes.");
        RuleFor(s => s.Section).Must(section => RecipeMethod.IsSection(section!)).When(s => !string.IsNullOrWhiteSpace(s.Section))
            .WithMessage("A part has a short name, such as Sauce.");
    }
}

/// <summary>The limits on one source: a web address and a short name.</summary>
public class RecipeSourceValidator : AbstractValidator<RecipeSourceDto>
{
    public RecipeSourceValidator()
    {
        RuleFor(s => s.Url).Must(url => RecipeSourceRules.Clean(url) is not null)
            .WithMessage("A source needs a web address, such as https://youtu.be/abc.");
        RuleFor(s => s.Label).MaximumLength(RecipeSourceRules.MaxLabelLength);
    }
}
