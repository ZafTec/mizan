using MediatR;
using Microsoft.EntityFrameworkCore;
using Mizan.Application.Interfaces;

namespace Mizan.Application.Queries;

public record GetFoodByIdQuery(Guid Id) : IRequest<FoodDto?>;

public class GetFoodByIdQueryHandler : IRequestHandler<GetFoodByIdQuery, FoodDto?>
{
    private readonly IMizanDbContext _context;
    private readonly ICurrentUserService _currentUser;

    public GetFoodByIdQueryHandler(IMizanDbContext context, ICurrentUserService currentUser)
    {
        _context = context;
        _currentUser = currentUser;
    }

    public async Task<FoodDto?> Handle(GetFoodByIdQuery request, CancellationToken cancellationToken)
    {
        var food = await _context.Foods
            .FirstOrDefaultAsync(f => f.Id == request.Id && (f.UserId == null || f.UserId == _currentUser.UserId), cancellationToken);

        if (food == null)
            return null;

        return new FoodDto
        {
            Id = food.Id,
            Slug = food.Slug,
            Name = food.Name,
            Brand = food.Brand,
            Barcode = food.Barcode,
            ServingSize = food.ServingSize,
            ServingUnit = food.ServingUnit,
            CaloriesPer100g = food.CaloriesPer100g,
            ProteinPer100g = food.ProteinPer100g,
            CarbsPer100g = food.CarbsPer100g,
            FatPer100g = food.FatPer100g,
            FiberPer100g = food.FiberPer100g,
            SugarPer100g = food.SugarPer100g,
            SodiumPer100g = food.SodiumPer100g,
            ProteinCalorieRatio = food.ProteinCalorieRatio,
            IsVerified = food.IsVerified,
            IsMine = food.UserId != null
        };
    }
}
