using Mizan.Api.Authorization;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Mizan.Application.Commands;
using Mizan.Application.Interfaces;
using Mizan.Application.Queries;
using Mizan.Contracts.Meals;

namespace Mizan.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Policy = AuthPolicies.UserOrMcp)]
public class MealsController : ControllerBase
{
    private readonly IMediator _mediator;
    private readonly IUserClock _clock;
    private readonly ICurrentUserService _currentUser;

    public MealsController(IMediator mediator, IUserClock clock, ICurrentUserService currentUser)
    {
        _mediator = mediator;
        _clock = clock;
        _currentUser = currentUser;
    }

    /// <summary>The person's date where they are, for a read that names no date (#180).</summary>
    private async Task<DateOnly> TodayAsync() => _currentUser.UserId is { } userId
        ? await _clock.TodayAsync(userId, HttpContext.RequestAborted)
        : DateOnly.FromDateTime(DateTime.UtcNow);

    [HttpGet]
    public async Task<ActionResult<FoodDiaryResult>> GetMeals([FromQuery] DateOnly? date)
    {
        var query = new GetFoodDiaryQuery
        {
            Date = date ?? await TodayAsync()
        };
        var result = await _mediator.Send(query);
        return Ok(result);
    }

    [HttpGet("range")]
    public async Task<ActionResult<DailyNutritionRangeResult>> GetNutritionRange([FromQuery] int days = 7, [FromQuery] DateOnly? endDate = null)
    {
        var query = new GetDailyNutritionRangeQuery
        {
            Days = Math.Clamp(days, 1, 90),
            EndDate = endDate
        };
        var result = await _mediator.Send(query);
        return Ok(result);
    }

    [HttpPost]
    public async Task<ActionResult<CreateFoodDiaryEntryResult>> LogMeal([FromBody] CreateFoodDiaryEntryCommand command)
    {
        var result = await _mediator.Send(command);
        if (!result.Success)
            return BadRequest(result.Message);
        return CreatedAtAction(nameof(GetMeals), new { id = result.Id }, result);
    }

    /// <summary>What the meal form's lines come to, computed by the server. Writes nothing.</summary>
    [HttpPost("preview")]
    public async Task<ActionResult<MealPreviewResult>> PreviewMeal([FromBody] PreviewMealQuery query) =>
        Ok(await _mediator.Send(query));

    /// <summary>
    /// What the logging sheet offers for a meal slot: what the person logs most in it, and what they pair with the
    /// foods and recipes already in the meal. From their own last 90 days; writes nothing.
    /// </summary>
    [HttpGet("suggestions")]
    public async Task<ActionResult<MealLogSuggestionsResult>> GetSuggestions(
        [FromQuery] string mealType,
        [FromQuery] DateOnly? date,
        [FromQuery] List<Guid>? foodIds,
        [FromQuery] List<Guid>? recipeIds,
        [FromQuery] int count = 6) =>
        Ok(await _mediator.Send(new GetMealSuggestionsQuery
        {
            Date = date ?? await TodayAsync(),
            MealType = mealType,
            FoodIds = foodIds ?? [],
            RecipeIds = recipeIds ?? [],
            Count = count,
        }));

    /// <summary>Deletes every row of one logged recipe. 404 when none of the person's rows has that group.</summary>
    [HttpDelete("groups/{groupId:guid}")]
    public async Task<ActionResult<DeleteDiaryGroupResult>> DeleteGroup(Guid groupId)
    {
        var result = await _mediator.Send(new DeleteDiaryGroupCommand(groupId));
        return result.Deleted == 0 ? NotFound() : Ok(result);
    }

    /// <summary>Changes a logged row's portion (its nutrition scales with it), meal or date. 404 for a row that is not the person's.</summary>
    [HttpPut("{id:guid}")]
    public async Task<ActionResult<UpdateMealEntryResult>> UpdateMeal(Guid id, [FromBody] UpdateMealEntryRequest change) =>
        Ok(await _mediator.Send(new UpdateFoodDiaryEntryCommand(id, change)));

    [HttpDelete("{id}")]
    [Authorize]
    public async Task<ActionResult> DeleteMeal(Guid id)
    {
        var result = await _mediator.Send(new DeleteFoodDiaryEntryCommand { Id = id });
        if (!result.Success)
            return BadRequest(result.Message);
        return Ok(result);
    }
}
