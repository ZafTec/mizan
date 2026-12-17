using MediatR;
using Microsoft.EntityFrameworkCore;
using Mizan.Application.Common;
using Mizan.Application.Interfaces;

namespace Mizan.Application.Queries;

public record GetTrainerClientsQuery : IRequest<PagedResult<TrainerClientDto>>, IPagedQuery, ISortableQuery
{
    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 20;
    public string? SortBy { get; init; }
    public string? SortOrder { get; init; }
}

public record TrainerClientDto(
    Guid RelationshipId,
    Guid ClientId,
    string ClientSlug,
    string? ClientName,
    string? ClientEmail,
    string Status,
    bool CanViewNutrition,
    bool CanViewWorkouts,
    bool CanMessage,
    bool CanPlanMeals,
    DateTime StartedAt,
    DateTime? EndedAt
);

public class GetTrainerClientsQueryHandler : IRequestHandler<GetTrainerClientsQuery, PagedResult<TrainerClientDto>>
{
    private readonly IMizanDbContext _context;
    private readonly ITrainerAuthorizationService _trainerAuthorization;

    public GetTrainerClientsQueryHandler(IMizanDbContext context, ITrainerAuthorizationService trainerAuthorization)
    {
        _context = context;
        _trainerAuthorization = trainerAuthorization;
    }

    public async Task<PagedResult<TrainerClientDto>> Handle(GetTrainerClientsQuery request, CancellationToken cancellationToken)
    {
        var trainerId = _trainerAuthorization.GetCurrentUserId();

        var query = _context.TrainerClientRelationships
            .Include(r => r.Client)
            .Where(r => r.TrainerId == trainerId);

        var totalCount = await query.CountAsync(cancellationToken);

        var relationships = await query
            .OrderByDescending(r => r.CreatedAt)
            .ApplyPaging(request)
            .Select(r => new TrainerClientDto(
                r.Id,
                r.ClientId,
                r.Client.Slug,
                r.Client.Name,
                r.Client.Email,
                r.Status,
                r.CanViewNutrition,
                r.CanViewWorkouts,
                r.CanMessage,
                r.CanPlanMeals,
                r.StartedAt ?? r.CreatedAt,
                r.EndedAt
            ))
            .ToListAsync(cancellationToken);

        return new PagedResult<TrainerClientDto>
        {
            Items = relationships,
            TotalCount = totalCount,
            Page = request.Page,
            PageSize = request.PageSize
        };
    }
}
