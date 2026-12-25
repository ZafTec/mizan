using Mizan.Api.Routing;
using Mizan.Api.Authorization;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Mizan.Application.Commands;
using Mizan.Application.Common;
using Mizan.Application.Interfaces;
using Mizan.Application.Queries;

namespace Mizan.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class RecipesController : ControllerBase
{
    private readonly IMediator _mediator;

    public RecipesController(IMediator mediator)
    {
        _mediator = mediator;
    }

    [HttpGet]
    [Authorize(Policy = AuthPolicies.OptionalUserOrMcp)]
    public async Task<ActionResult<PagedResult<RecipeDto>>> GetRecipes([FromQuery] GetRecipesQuery query)
    {
        var result = await _mediator.Send(query);
        return Ok(result);
    }

    /// <summary>
    /// The person's saved recipes, best first, by how well one serving fits what is left of the
    /// day's targets (docs/AI.md#recipes-that-fit). The day defaults to today in their zone.
    /// </summary>
    [HttpGet("fit")]
    [Authorize(Policy = AuthPolicies.UserOrMcp)]
    public async Task<ActionResult<Mizan.Contracts.Nutrition.RecipeFitResult>> GetRecipesThatFit([FromQuery] DateOnly? date, [FromQuery] int count = 5) =>
        Ok(await _mediator.Send(new RankRecipesForDayQuery { Date = date, Count = count }));

    /// <summary>A recipe by its id or its slug (#280).</summary>
    [HttpGet("{key}")]
    [Authorize(Policy = AuthPolicies.OptionalUserOrMcp)]
    public async Task<ActionResult<RecipeDetailDto>> GetRecipeById(string key, [FromServices] IRecordKeys keys)
    {
        if (await keys.FindIdAsync<Mizan.Domain.Entities.Recipe>(key, HttpContext.RequestAborted) is not { } id) return NotFound();
        var result = await _mediator.Send(new GetRecipeByIdQuery(id));
        if (result == null)
            return NotFound();
        return Ok(result);
    }

    /// <summary>Creates a recipe from its ingredients. A logged meal becomes one through <c>POST /api/Recipes/promote</c>.</summary>
    [HttpPost]
    [Authorize(Policy = AuthPolicies.UserOrMcp)]
    [ProducesResponseType<CreateRecipeResult>(StatusCodes.Status201Created)]
    public async Task<ActionResult<CreateRecipeResult>> CreateRecipe([FromBody] CreateRecipeCommand command)
    {
        var result = await _mediator.Send(command);
        return CreatedAtAction(nameof(GetRecipeById), new { key = result.Id }, result);
    }

    [HttpPut("{id}")]
    [Authorize(Policy = AuthPolicies.UserOrMcp)]
    public async Task<ActionResult<UpdateRecipeResult>> UpdateRecipe([RecordKey<Mizan.Domain.Entities.Recipe>] Guid id, [FromBody] UpdateRecipeCommand command)
    {
        // The route may name the record by slug, so a body may leave its id out (#317).
        if (command.Id != Guid.Empty && id != command.Id)
            return BadRequest(new { errorCode = "id_mismatch", error = "Route and body IDs must match" });
        command = command with { Id = id };

        var result = await _mediator.Send(command);
        if (!result.Success)
            return BadRequest(result.Message);
        return Ok(result);
    }

    /// <summary>Changes the recipe's steps and notes and leaves the rest of it alone (#361).</summary>
    [HttpPut("{id}/steps")]
    [Authorize(Policy = AuthPolicies.UserOrMcp)]
    public async Task<ActionResult<SetRecipeStepsResult>> SetSteps(
        [RecordKey<Mizan.Domain.Entities.Recipe>] Guid id, [FromBody] Mizan.Contracts.Recipes.SetRecipeStepsRequest request) =>
        Ok(await _mediator.Send(new SetRecipeStepsCommand { RecipeId = id, Steps = request.Steps, Notes = request.Notes }));

    [HttpDelete("{id}")]
    [Authorize(Policy = AuthPolicies.UserOrMcp)]
    public async Task<ActionResult<DeleteRecipeResult>> DeleteRecipe([RecordKey<Mizan.Domain.Entities.Recipe>] Guid id)
    {
        var result = await _mediator.Send(new DeleteRecipeCommand { Id = id });
        if (!result.Success)
            return BadRequest(result.Message);
        return Ok(result);
    }


    /// <summary>
    /// Promote an already-logged meal into a saved recipe - the only way a
    /// recipe is authored. See docs/ARCHITECTURE.md#navigation-and-logging.
    /// </summary>
    [HttpPost("promote")]
    [Authorize(Policy = AuthPolicies.UserOrMcp)]
    public async Task<ActionResult<object>> PromoteMeal([FromBody] PromoteMealToRecipeCommand command)
    {
        var id = await _mediator.Send(command);
        return CreatedAtAction(nameof(GetRecipeById), new { key = id }, new { RecipeId = id });
    }

    /// <summary>
    /// Mark a recipe as a preparation and derive a food from it, so it can be
    /// used as an ingredient elsewhere and logged on its own. See §4.
    /// </summary>
    [HttpPost("{id}/preparation")]
    [Authorize(Policy = AuthPolicies.UserOrMcp)]
    public async Task<ActionResult<object>> PromoteToPreparation([RecordKey<Mizan.Domain.Entities.Recipe>] Guid id, [FromBody] PromoteToPreparationRequest? request)
    {
        var foodId = await _mediator.Send(
            new PromoteRecipeToPreparationCommand(id, request?.YieldGrams));
        return Ok(new { FoodId = foodId });
    }

    [HttpPost("{id}/favorite")]
    [Authorize(Policy = AuthPolicies.UserOrMcp)]
    public async Task<ActionResult<ToggleFavoriteRecipeResult>> ToggleFavorite([RecordKey<Mizan.Domain.Entities.Recipe>] Guid id)
    {
        var result = await _mediator.Send(new ToggleFavoriteRecipeCommand { RecipeId = id });
        return Ok(result);
    }
}

public record PromoteToPreparationRequest(decimal? YieldGrams);
