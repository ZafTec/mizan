using Microsoft.EntityFrameworkCore;
using FluentValidation;
using MediatR;
using Microsoft.Extensions.Caching.Hybrid;
using Mizan.Application.Common;
using Mizan.Application.Exceptions;
using Mizan.Application.Interfaces;

namespace Mizan.Application.Commands;

public record DeleteFoodCommand : IRequest<DeleteFoodResult>
{
    public Guid Id { get; init; }
}

public record DeleteFoodResult
{
    public bool Success { get; init; }
    public string? Message { get; init; }
}

public class DeleteFoodCommandValidator : AbstractValidator<DeleteFoodCommand>
{
    public DeleteFoodCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
    }
}

public class DeleteFoodCommandHandler : IRequestHandler<DeleteFoodCommand, DeleteFoodResult>
{
    private readonly IMizanDbContext _context;
    private readonly HybridCache _cache;

    private readonly ICurrentUserService _currentUser;
    private readonly IResourceAccess _access;

    public DeleteFoodCommandHandler(IMizanDbContext context, HybridCache cache, ICurrentUserService currentUser, IResourceAccess access)
    {
        _context = context;
        _cache = cache;
        _currentUser = currentUser;
        _access = access;
    }

    public async Task<DeleteFoodResult> Handle(DeleteFoodCommand request, CancellationToken cancellationToken)
    {
        var food = await _context.Foods.FindAsync(new object[] { request.Id }, cancellationToken);

        if (food == null)
        {
            return new DeleteFoodResult { Success = false, Message = "Food not found" };
        }

        // A user may maintain the foods they created; the shared catalogue stays
        // admin-only. Without this an owned food would be uneditable by its owner.
        _access.EnsureOwnerOrAdmin(food.UserId, "This food belongs to someone else");

        // A plan keeps the foods it is made of, so the database refuses this delete (#200). It says so in words.
        var plans = await _context.PlanEntries.Where(e => e.FoodId == food.Id).Select(e => e.MealPlanId).Distinct().CountAsync(cancellationToken);
        if (plans > 0)
            throw new ConflictException($"This food is in {plans} meal plan{(plans == 1 ? "" : "s")}. Remove it from {(plans == 1 ? "that plan" : "them")} first.");

        _context.Foods.Remove(food);
        await _context.SaveChangesAsync(cancellationToken);

        await _cache.RemoveByTagAsync(CacheTags.Foods, cancellationToken);
        await _cache.RemoveByTagAsync(CacheTags.Recipes, cancellationToken);

        return new DeleteFoodResult { Success = true, Message = "Food deleted successfully" };
    }
}
