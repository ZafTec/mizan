using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.Logging;
using Mizan.Application.Common;
using Mizan.Application.Interfaces;
using Mizan.Contracts.Prices;
using Mizan.Domain.Entities;
using Mizan.Domain.Pricing;

namespace Mizan.Application.Prices;

/// <summary>
/// POST /api/admin/prices/import-starter-foods: adds the <see cref="StarterFoods"/> to the shared
/// catalogue. Safe to repeat: a food whose derived id exists, or a shared food that is the same one in the
/// same state ("Tilapia (raw)" for "Tilapia"), is left alone, so an administrator's corrections stay and no food is there twice (#188).
/// </summary>
public record ImportStarterFoodsCommand : IRequest<ImportStarterFoodsResult>;

public class ImportStarterFoodsCommandHandler : IRequestHandler<ImportStarterFoodsCommand, ImportStarterFoodsResult>
{
    private readonly ICurrentUserService _currentUser;
    private readonly StarterFoodImport _import;

    public ImportStarterFoodsCommandHandler(ICurrentUserService currentUser, StarterFoodImport import)
    {
        _currentUser = currentUser;
        _import = import;
    }

    public Task<ImportStarterFoodsResult> Handle(ImportStarterFoodsCommand request, CancellationToken cancellationToken)
    {
        PriceAdmin.Require(_currentUser);
        return _import.ImportAsync(cancellationToken);
    }
}

/// <summary>
/// Puts the <see cref="StarterFoods"/> in the shared catalogue. An administrator runs it from the
/// prices page; the migration step runs it when the catalogue has no shared food, so a fresh install
/// can log and plan from the start (docs/PLANNING.md#api-step-3-as-built).
/// </summary>
public class StarterFoodImport
{
    private readonly IMizanDbContext _context;
    private readonly HybridCache _cache;
    private readonly ILogger<StarterFoodImport> _logger;

    public StarterFoodImport(IMizanDbContext context, HybridCache cache, ILogger<StarterFoodImport> logger)
    {
        _context = context;
        _cache = cache;
        _logger = logger;
    }

    /// <summary>Imports the starter foods only when there is no shared food yet. Returns null when it did nothing.</summary>
    public async Task<ImportStarterFoodsResult?> ImportIfEmptyAsync(CancellationToken cancellationToken)
    {
        if (await _context.Foods.AnyAsync(f => f.UserId == null, cancellationToken)) return null;
        return await ImportAsync(cancellationToken);
    }

    /// <summary>
    /// Fills a fiber value left empty on a starter food already in the catalogue, from the starter list.
    /// An empty value reads as unknown, so a food with no fiber carries 0 (#177). Returns how many it filled.
    /// </summary>
    public async Task<int> FillMissingFiberAsync(CancellationToken cancellationToken)
    {
        var known = StarterFoods.All.Where(f => f.Fiber is not null).ToDictionary(f => StarterFoods.IdFor(f.Name), f => f.Fiber!.Value);
        var ids = known.Keys.ToList();
        var foods = await _context.Foods.Where(f => ids.Contains(f.Id) && f.FiberPer100g == null).ToListAsync(cancellationToken);
        foreach (var food in foods)
        {
            food.FiberPer100g = known[food.Id];
            food.UpdatedAt = DateTime.UtcNow;
        }
        if (foods.Count > 0)
        {
            await _context.SaveChangesAsync(cancellationToken);
            await _cache.RemoveByTagAsync(CacheTags.Foods, cancellationToken);
        }
        return foods.Count;
    }

    public async Task<ImportStarterFoodsResult> ImportAsync(CancellationToken cancellationToken)
    {
        var ids = StarterFoods.All.Select(f => StarterFoods.IdFor(f.Name)).ToList();
        var existing = await _context.Foods.AsNoTracking()
            .Where(f => ids.Contains(f.Id) || f.UserId == null)
            .Select(f => new { f.Id, f.Name })
            .ToListAsync(cancellationToken);
        var existingIds = existing.Select(f => f.Id).ToHashSet();
        var existingNames = existing.Where(f => !ProductMatch.IsCooked(f.Name)).Select(f => ProductMatch.RawName(f.Name)).ToHashSet(StringComparer.Ordinal);

        var now = DateTime.UtcNow;
        var created = new List<string>();
        foreach (var starter in StarterFoods.All)
        {
            var id = StarterFoods.IdFor(starter.Name);
            if (existingIds.Contains(id) || existingNames.Contains(ProductMatch.RawName(starter.Name))) continue;
            _context.Foods.Add(new Food
            {
                Id = id,
                UserId = null,
                Name = starter.Name,
                ServingSize = 100,
                ServingUnit = "g",
                CaloriesPer100g = starter.Kcal,
                ProteinPer100g = starter.Protein,
                CarbsPer100g = starter.Carbs,
                FatPer100g = starter.Fat,
                FiberPer100g = starter.Fiber,
                ProteinCalorieRatio = Food.ComputeProteinCalorieRatio(starter.Kcal, starter.Protein),
                IsVerified = starter.IsSourced,
                CreatedAt = now,
                UpdatedAt = now,
            });
            created.Add(starter.Name);
        }

        if (created.Count > 0)
        {
            await _context.SaveChangesAsync(cancellationToken);
            await _cache.RemoveByTagAsync(CacheTags.Foods, cancellationToken);
        }
        _logger.LogInformation("Starter foods: {Created} created, {Existing} already in the catalogue",
            created.Count, StarterFoods.All.Count - created.Count);
        return new ImportStarterFoodsResult(created.Count, StarterFoods.All.Count - created.Count, created);
    }
}
