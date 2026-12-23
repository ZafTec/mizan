using FluentValidation;
using MediatR;
using Microsoft.Extensions.Caching.Hybrid;
using Mizan.Application.Exceptions;
using Mizan.Application.Interfaces;
using Mizan.Contracts.Planning;
using Mizan.Domain.Entities;
using Mizan.Domain.Planning;

namespace Mizan.Application.Planning;

/// <summary>
/// Copies a template into a new active personal plan starting on a date: its
/// rules, its sessions and its entries, with the entries re-pointed at the
/// copied sessions. Like any plan that becomes active, it archives the owner's
/// other active personal plan. The template itself is never changed by the copy.
/// </summary>
public record ApplyTemplateCommand(
    Guid TemplateId, DateOnly StartDate, Guid? HouseholdId, string? Name, int? People = null, PlanBudgetRequest? Budget = null, bool MakeShoppingList = true)
    : IRequest<MealPlanCreatedResult>;

public class ApplyTemplateCommandValidator : AbstractValidator<ApplyTemplateCommand>
{
    public ApplyTemplateCommandValidator()
    {
        RuleFor(x => x.TemplateId).NotEmpty();
        RuleFor(x => x.StartDate).NotEmpty();
        RuleFor(x => x.Name).MaximumLength(255);
        RuleFor(x => x.People).ForAPlan().When(x => x.People.HasValue);
        RuleFor(x => x.Budget!).SetValidator(new PlanBudgetRequestValidator()).When(x => x.Budget is not null);
    }
}

public class ApplyTemplateCommandHandler : IRequestHandler<ApplyTemplateCommand, MealPlanCreatedResult>
{
    private readonly IMizanDbContext _context;
    private readonly IResourceAccess _resources;
    private readonly PlanAccess _access;
    private readonly PlanBudgets _budgets;
    private readonly PlanShoppingLists _lists;
    private readonly HybridCache _cache;

    public ApplyTemplateCommandHandler(
        IMizanDbContext context, IResourceAccess resources, PlanAccess access, PlanBudgets budgets, PlanShoppingLists lists, HybridCache cache)
    {
        _context = context;
        _resources = resources;
        _access = access;
        _budgets = budgets;
        _lists = lists;
        _cache = cache;
    }

    public async Task<MealPlanCreatedResult> Handle(ApplyTemplateCommand request, CancellationToken cancellationToken)
    {
        var userId = _access.RequireUserId();
        var template = await _access.LoadForReadingAsync(request.TemplateId, cancellationToken);
        if (template.Kind != PlanKind.Template)
            throw new EntityNotFoundException("Template", request.TemplateId);
        await _resources.EnsureHouseholdAsync(request.HouseholdId, "You are not a member of this household", cancellationToken);

        var people = request.People ?? template.People;
        var rules = await _budgets.FromTemplateAsync(template, people, request.Budget, userId, cancellationToken);
        var plan = Copy(template, userId, request.StartDate, request.Name, request.HouseholdId, PlanStatus.Active, authoredBy: null, people, rules);
        _context.MealPlans.Add(plan);
        // A person follows one plan at a time; a household plan leaves their own alone.
        await _access.ActivateAsync(_cache, plan, cancellationToken);
        var list = request.MakeShoppingList ? await _lists.MakeWithPlanAsync(plan, userId, cancellationToken) : null;
        await _context.SaveChangesAsync(cancellationToken);
        await PlanAccess.InvalidateAsync(_cache, plan, cancellationToken);
        if (list is not null) await ShoppingListAccess.InvalidateAsync(_cache, list, cancellationToken);
        return new MealPlanCreatedResult(plan.Id, plan.Name, plan.Status.ToString(), plan.Entries.Count, plan.Slug, list?.Id, list?.Slug);
    }

    /// <summary>
    /// A deep copy with new ids into a personal plan of <paramref name="ownerId"/>.
    /// A person applying a template gets an active plan; a coach applying one for
    /// a client gets a draft that names the coach as its author. Pure so a test
    /// can hold it to the template.
    /// </summary>
    public static MealPlan Copy(
        MealPlan template, Guid ownerId, DateOnly startDate, string? name, Guid? householdId, PlanStatus status, Guid? authoredBy,
        int? people = null, PlanRules? rules = null)
    {
        var now = DateTime.UtcNow;
        var plan = new MealPlan
        {
            Id = Guid.NewGuid(),
            UserId = ownerId,
            HouseholdId = householdId,
            AuthoredByUserId = authoredBy,
            Kind = PlanKind.Personal,
            Status = status,
            Name = string.IsNullOrWhiteSpace(name) ? template.Name : name.Trim(),
            Description = template.Description,
            StartDate = startDate,
            DurationDays = template.DurationDays,
            People = people ?? template.People,
            Rules = rules ?? PlanRulesMapping.ToDomain(PlanRulesMapping.ToDto(template.Rules)),
            CreatedAt = now,
            UpdatedAt = now,
        };

        var sessionIds = new Dictionary<Guid, Guid>();
        foreach (var session in template.PrepSessions.OrderBy(s => s.DayIndex))
        {
            var copy = new PrepSession { Id = Guid.NewGuid(), MealPlanId = plan.Id, DayIndex = session.DayIndex, Title = session.Title, Notes = session.Notes };
            sessionIds[session.Id] = copy.Id;
            plan.PrepSessions.Add(copy);
        }

        foreach (var entry in template.Entries.OrderBy(e => e.DayIndex).ThenBy(e => PlanSlots.Order(e.Slot)).ThenBy(e => e.SortOrder))
        {
            plan.Entries.Add(new PlanEntry
            {
                Id = Guid.NewGuid(),
                MealPlanId = plan.Id,
                DayIndex = entry.DayIndex,
                Slot = entry.Slot,
                Kind = entry.Kind,
                RecipeId = entry.RecipeId,
                Servings = entry.Servings,
                FoodId = entry.FoodId,
                Grams = entry.Grams,
                Text = entry.Text,
                Notes = entry.Notes,
                SortOrder = entry.SortOrder,
                PrepSessionId = entry.PrepSessionId is { } old && sessionIds.TryGetValue(old, out var mapped) ? mapped : null,
            });
        }
        return plan;
    }
}
