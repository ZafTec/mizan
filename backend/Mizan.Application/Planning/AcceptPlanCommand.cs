using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Hybrid;
using Mizan.Application.Exceptions;
using Mizan.Application.Interfaces;
using Mizan.Domain.Entities;
using Mizan.Domain.Planning;

namespace Mizan.Application.Planning;

/// <summary>The person accepts a draft, a coach's or one the assistant generated: it becomes the active plan and the previous active plan is archived. Its shopping list is made when it has none yet. A coach is told.</summary>
public record AcceptPlanCommand(Guid Id) : IRequest<Unit>;

public class AcceptPlanCommandHandler : IRequestHandler<AcceptPlanCommand, Unit>
{
    private readonly IMizanDbContext _context;
    private readonly PlanAccess _access;
    private readonly PlanShoppingLists _lists;
    private readonly INotificationWriter _notifications;
    private readonly HybridCache _cache;

    public AcceptPlanCommandHandler(IMizanDbContext context, PlanAccess access, PlanShoppingLists lists, INotificationWriter notifications, HybridCache cache)
    {
        _context = context;
        _access = access;
        _lists = lists;
        _notifications = notifications;
        _cache = cache;
    }

    public async Task<Unit> Handle(AcceptPlanCommand request, CancellationToken cancellationToken)
    {
        var userId = _access.RequireUserId();
        var plan = await _access.LoadReadableAsync(request.Id, cancellationToken);
        DraftDecision.EnsureClientCanDecide(plan, userId);

        await _access.ActivateAsync(_cache, plan, cancellationToken);
        plan.UpdatedAt = DateTime.UtcNow;
        await DraftDecision.TellCoachAsync(_context, _notifications, plan, userId, accepted: true, cancellationToken);
        var list = await _lists.MakeWithPlanAsync(plan, userId, cancellationToken);
        await _context.SaveChangesAsync(cancellationToken);
        if (list is not null) await ShoppingListAccess.InvalidateAsync(_cache, list, cancellationToken);
        await PlanAccess.InvalidateAsync(_cache, plan, cancellationToken);
        return Unit.Value;
    }
}

/// <summary>The rules both decisions share.</summary>
public static class DraftDecision
{
    public static void EnsureClientCanDecide(MealPlan plan, Guid userId)
    {
        if (plan.UserId != userId)
            throw new ForbiddenAccessException("Only the person the plan is for can accept or decline it.");
        // A coach's draft, or one the assistant generated for this person. Either way the person
        // it is for decides; a plan they wrote themselves is never a draft.
        if (plan.Status != PlanStatus.Draft || (plan.AuthoredByUserId is null && plan.GeneratedFrom is null))
            throw new DomainValidationException("This plan is not a draft waiting for a decision.");
    }

    public static async Task TellCoachAsync(
        IMizanDbContext context, INotificationWriter notifications, MealPlan plan, Guid clientId, bool accepted, CancellationToken cancellationToken)
    {
        if (plan.AuthoredByUserId is not { } coachId) return;
        var client = await context.Users.AsNoTracking().Where(u => u.Id == clientId).Select(u => new { u.Name, u.Slug }).FirstOrDefaultAsync(cancellationToken);
        var clientName = client?.Name ?? "Your client";
        var planName = string.IsNullOrWhiteSpace(plan.Name) ? "the meal plan" : $"\"{plan.Name}\"";
        await notifications.AddAsync(
            coachId,
            accepted ? "meal_plan_accepted" : "meal_plan_declined",
            accepted ? $"{clientName} accepted {planName}" : $"{clientName} declined {planName}",
            linkUrl: $"/trainer/clients/{(client?.Slug is { Length: > 0 } slug ? slug : clientId.ToString("D"))}/plan",
            cancellationToken: cancellationToken);
    }
}
