using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Mizan.Application.Exceptions;
using Mizan.Application.Interfaces;
using Mizan.Application.Prices;
using Mizan.Contracts.Planning;
using Mizan.Domain.Ai;
using Mizan.Domain.Entities;
using Mizan.Domain.Planning;
using Mizan.Domain.Pricing;

namespace Mizan.Application.Planning;

/// <summary>
/// Whether a budget can reach a person's daily targets with the priced foods and recipes they can use
/// (<see cref="LeastCost"/>), so it is known before anything is planned. With a plan or a template, what is
/// left out comes from it. No model is asked.
/// </summary>
public record GetBudgetCheckQuery : IRequest<BudgetCheckDto>
{
    /// <summary>A plan or a template whose people, budget and rules stand in for what is left out.</summary>
    public Guid? PlanId { get; init; }
    public decimal? WeeklyBudget { get; init; }
    public decimal? DailyBudget { get; init; }

    /// <summary>The budget's currency; the price region's when left out.</summary>
    public string? Currency { get; init; }
    public int? People { get; init; }
    public string? MacroMode { get; init; }
    public decimal? TargetCalories { get; init; }
    public decimal? TargetProtein { get; init; }
    public decimal? MaxCarbs { get; init; }
    public decimal? TargetFat { get; init; }
}

public class GetBudgetCheckQueryValidator : AbstractValidator<GetBudgetCheckQuery>
{
    public GetBudgetCheckQueryValidator()
    {
        RuleFor(x => x.WeeklyBudget).GreaterThan(0).When(x => x.WeeklyBudget.HasValue).WithMessage("A weekly budget must be above zero.");
        RuleFor(x => x.DailyBudget).GreaterThan(0).When(x => x.DailyBudget.HasValue).WithMessage("A daily budget must be above zero.");
        RuleFor(x => x.People).ForAPlan().When(x => x.People.HasValue);
        RuleFor(x => x.MacroMode).Must(PlanRulesMapping.IsEnumName<MacroMode>).WithMessage("Macro mode must be None, Keto, HighProtein or Custom.");
        RuleFor(x => x.TargetCalories).GreaterThan(0).When(x => x.TargetCalories.HasValue);
        RuleFor(x => x.TargetProtein).GreaterThanOrEqualTo(0).When(x => x.TargetProtein.HasValue);
        RuleFor(x => x.MaxCarbs).GreaterThanOrEqualTo(0).When(x => x.MaxCarbs.HasValue);
        RuleFor(x => x.TargetFat).GreaterThanOrEqualTo(0).When(x => x.TargetFat.HasValue);
    }
}

public class GetBudgetCheckQueryHandler : IRequestHandler<GetBudgetCheckQuery, BudgetCheckDto>
{
    private readonly PlanAccess _access;
    private readonly PlanBudgets _budgets;
    private readonly PlanTargetsReader _targets;
    private readonly PricedOptionsReader _options;
    private readonly PriceBookReader _prices;

    public GetBudgetCheckQueryHandler(PlanAccess access, PlanBudgets budgets, PlanTargetsReader targets, PricedOptionsReader options, PriceBookReader prices)
    {
        _access = access;
        _budgets = budgets;
        _targets = targets;
        _options = options;
        _prices = prices;
    }

    public async Task<BudgetCheckDto> Handle(GetBudgetCheckQuery request, CancellationToken cancellationToken)
    {
        var userId = _access.RequireUserId();
        var region = await _prices.RegionForAsync(userId, cancellationToken);
        var plan = request.PlanId is { } planId ? await _access.LoadForReadingAsync(planId, cancellationToken) : null;
        var people = request.People ?? plan?.People ?? 1;
        var asked = request.WeeklyBudget is not null || request.DailyBudget is not null;
        var rules = plan is null
            ? new PlanRules()
            : await _budgets.FromTemplateAsync(plan, people, asked ? new PlanBudgetRequest(request.WeeklyBudget, request.DailyBudget, request.Currency) : null, userId, cancellationToken);
        if (plan is null)
        {
            rules.WeeklyBudget = request.WeeklyBudget;
            rules.DailyBudget = request.DailyBudget;
            rules.Currency = string.IsNullOrWhiteSpace(request.Currency) ? region.Currency : request.Currency.Trim().ToUpperInvariant();
        }
        if (request.MacroMode is not null) rules.MacroMode = PlanRulesMapping.ParseEnum(request.MacroMode, MacroMode.None);
        rules.TargetCalories = request.TargetCalories ?? rules.TargetCalories;
        rules.TargetProtein = request.TargetProtein ?? rules.TargetProtein;
        rules.MaxCarbs = request.MaxCarbs ?? rules.MaxCarbs;
        rules.TargetFat = request.TargetFat ?? rules.TargetFat;

        var goal = await _targets.GoalAsync(userId, userId, AccessPurpose.Display, cancellationToken);
        GenerateMealPlanCommandHandler.HoldToGoal(rules, goal);
        var targets = MacroTargets.Resolve(rules, goal);
        var options = (await _options.ReadAsync(userId, rules, preference: null, personal: true, region, PricedOptionsReader.ForCode, cancellationToken)).Options;

        var week = rules.BudgetFor(7);
        var sameCurrency = string.Equals(rules.Currency, region.Currency, StringComparison.OrdinalIgnoreCase);
        var perDay = LeastCost.PerDay(options, PlanLines.Targets(targets));
        var least = perDay is { } day ? Math.Round(day * 7m * people, 2) : (decimal?)null;
        var level = sameCurrency ? BudgetVerdict.Of(week, least) : BudgetVerdict.Unknown;
        return new BudgetCheckDto
        {
            Level = level,
            Message = BudgetVerdict.Say(level, week, least, targets.Calories.Value, targets.Protein.Value, people, options.Count, region.Currency, week is null || sameCurrency),
            WeeklyBudget = week,
            LeastWeekly = least,
            Currency = region.Currency,
            People = people,
            PricedItems = options.Count,
            Targets = PlanTargetsReader.ToDto(rules, targets),
        };
    }
}

/// <summary>
/// The entries of a plan that could cost less, each with its best swap: something of the same kind at about the same
/// calories that keeps the day's targets (<see cref="BudgetRepair"/>). No model is asked, and nothing is changed.
/// </summary>
public record GetPlanSwapsQuery(Guid PlanId, int? DayIndex = null) : IRequest<PlanSwapsDto>;

public class GetPlanSwapsQueryHandler : IRequestHandler<GetPlanSwapsQuery, PlanSwapsDto>
{
    /// <summary>A swap that saves less than this share of the plan's cost is not worth a person's look.</summary>
    private const decimal LeastShare = 0.005m;

    private readonly PlanAccess _access;
    private readonly PlanReadModel _readModel;
    private readonly PlanTargetsReader _targets;
    private readonly PricedOptionsReader _options;
    private readonly PriceBookReader _prices;

    public GetPlanSwapsQueryHandler(PlanAccess access, PlanReadModel readModel, PlanTargetsReader targets, PricedOptionsReader options, PriceBookReader prices)
    {
        _access = access;
        _readModel = readModel;
        _targets = targets;
        _options = options;
        _prices = prices;
    }

    public async Task<PlanSwapsDto> Handle(GetPlanSwapsQuery request, CancellationToken cancellationToken)
    {
        var userId = _access.RequireUserId();
        var plan = await _access.LoadForReadingAsync(request.PlanId, cancellationToken);
        var detail = await _readModel.BuildAsync(plan, userId, canEdit: true, cancellationToken);
        var region = await _prices.RegionForAsync(userId, cancellationToken);
        // Another person cannot open this one's recipes, so a coach's swaps for a client are catalogue foods alone.
        var options = PlanLines.ForPeople(
            (await _options.ReadAsync(userId, plan.Rules, null, personal: plan.UserId == userId, region, PricedOptionsReader.ForCode, cancellationToken)).Options, plan.People);

        var held = await _targets.ForPlanAsync(plan, userId, cancellationToken);
        if (held.Calories.Value is null && held.Protein.Value is null && plan.UserId == userId)
        {
            // A plan with no targets of its own still has to feed the person, so their goal holds the swaps.
            var rules = PlanRulesMapping.ToDomain(PlanRulesMapping.ToDto(plan.Rules));
            var goal = await _targets.GoalAsync(userId, userId, AccessPurpose.Display, cancellationToken);
            GenerateMealPlanCommandHandler.HoldToGoal(rules, goal);
            held = MacroTargets.Resolve(rules, goal);
        }
        var targets = PlanLines.Targets(held);

        var entries = plan.Entries.ToList();
        var lines = PlanLines.Of(plan, detail);
        var days = PlanLines.Days(detail);
        var worthwhile = (detail.TotalCost ?? 0m) * LeastShare;
        var swaps = new List<PlanSwapDto>();
        foreach (var line in lines.Where(l => request.DayIndex is null || l.DayIndex == request.DayIndex))
        {
            var sameDay = lines.Where(l => l.DayIndex == line.DayIndex).Select(l => l.ItemId).ToHashSet();
            if (BudgetRepair.CheapestSwap(line, days.GetValueOrDefault(line.DayIndex, EntryNutrition.Zero), options, targets, sameDay) is not { } swap) continue;
            if (Math.Round(swap.Saving, 2) <= worthwhile) continue;
            var entry = entries[line.Index];
            swaps.Add(new PlanSwapDto
            {
                EntryId = entry.Id,
                DayIndex = entry.DayIndex,
                Slot = PlanSlots.Normalize(entry.Slot),
                FromName = line.Name,
                ToName = swap.Name,
                Saving = Math.Round(swap.Saving, 2),
                Entry = PlanLines.Rewrite(new PlanEntryRequest
                {
                    DayIndex = entry.DayIndex,
                    Slot = PlanSlots.Normalize(entry.Slot),
                    Notes = entry.Notes,
                    SortOrder = entry.SortOrder,
                    PrepSessionId = entry.PrepSessionId,
                }, swap),
            });
        }
        return new PlanSwapsDto
        {
            PlanId = plan.Id,
            Currency = detail.Currency,
            OverBy = detail.Budget is { Over: true, Left: { } left } ? -left : null,
            Swaps = swaps.OrderByDescending(s => s.Saving).ThenBy(s => s.DayIndex).ToList(),
        };
    }
}

/// <summary>A plan as <see cref="BudgetRepair"/> reads it: its priced lines, its days and its targets.</summary>
internal static class PlanLines
{
    /// <summary>The entries with a cost and nutrition. <c>Index</c> is the entry's place in <see cref="MealPlan.Entries"/>.</summary>
    public static List<BudgetRepair.Line> Of(MealPlan plan, MealPlanDetailDto detail)
    {
        var shown = detail.Days.SelectMany(d => d.Slots).SelectMany(s => s.Entries).ToDictionary(e => e.Id);
        var lines = new List<BudgetRepair.Line>();
        foreach (var (entry, index) in plan.Entries.Select((e, i) => (e, i)))
        {
            if (!shown.TryGetValue(entry.Id, out var dto) || dto.Cost is not { } cost || dto.Nutrition is not { } n) continue;
            var nutrition = new EntryNutrition(n.Calories, n.ProteinGrams, n.CarbsGrams, n.FatGrams, n.FiberGrams);
            if (entry is { Kind: PlanEntryKind.Food, FoodId: { } foodId, Grams: { } grams })
                lines.Add(new BudgetRepair.Line(index, entry.DayIndex, BudgetRepair.ItemKind.Food, foodId, dto.FoodName ?? "a food", grams, nutrition, cost));
            else if (entry is { Kind: PlanEntryKind.Recipe, RecipeId: { } recipeId })
                lines.Add(new BudgetRepair.Line(index, entry.DayIndex, BudgetRepair.ItemKind.Recipe, recipeId, dto.RecipeTitle ?? "a recipe", entry.Servings ?? 1m, nutrition, cost));
        }
        return lines;
    }

    public static Dictionary<int, EntryNutrition> Days(MealPlanDetailDto detail) => detail.Days.ToDictionary(
        d => d.DayIndex, d => new EntryNutrition(d.Totals.Calories, d.Totals.ProteinGrams, d.Totals.CarbsGrams, d.Totals.FatGrams, d.Totals.FiberGrams));

    public static BudgetRepair.Targets Targets(PlanTargets targets) =>
        new(targets.Calories.Value, targets.Protein.Value, targets.MaxCarbs.Value, targets.Fat.Value);

    /// <summary>The options at what they cost for everyone who eats, as a plan's lines are costed.</summary>
    public static IReadOnlyList<BudgetRepair.Option> ForPeople(IReadOnlyList<BudgetRepair.Option> options, int people) =>
        people <= 1 ? options : options.Select(o => o with { CostPerUnit = o.CostPerUnit * people }).ToList();

    /// <summary>The entry with the change's food or recipe in it.</summary>
    public static PlanEntryRequest Rewrite(PlanEntryRequest entry, BudgetRepair.Change change) => change.Kind == BudgetRepair.ItemKind.Food
        ? entry with { Kind = nameof(PlanEntryKind.Food), FoodId = change.ItemId, Grams = change.Amount, RecipeId = null, Servings = null }
        : entry with { Kind = nameof(PlanEntryKind.Recipe), RecipeId = change.ItemId, Servings = change.Amount, FoodId = null, Grams = null };
}
