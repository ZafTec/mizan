using Mizan.Api.Authorization;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Mizan.Application.Ai;
using Mizan.Application.Commands;
using Mizan.Application.Interfaces;
using Mizan.Application.Queries;
using Mizan.Contracts.Media;
using Mizan.Contracts.Nutrition;
using Mizan.Application.Features;
using Mizan.Domain.Features;
using Mizan.Domain.Media;

namespace Mizan.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Policy = AuthPolicies.UserOrMcp)]
public class NutritionController : ControllerBase
{
    private readonly IMediator _mediator;
    private readonly IUserClock _clock;
    private readonly ICurrentUserService _currentUser;

    public NutritionController(IMediator mediator, IUserClock clock, ICurrentUserService currentUser)
    {
        _mediator = mediator;
        _clock = clock;
        _currentUser = currentUser;
    }

    /// <summary>The person's date where they are, for a read that names no date (#180).</summary>
    private async Task<DateOnly> TodayAsync() => _currentUser.UserId is { } userId
        ? await _clock.TodayAsync(userId, HttpContext.RequestAborted)
        : DateOnly.FromDateTime(DateTime.UtcNow);

    [HttpPost("log")]
    public async Task<ActionResult<LogFoodResult>> LogFood([FromBody] LogFoodCommand command)
    {
        var result = await _mediator.Send(command);
        return Ok(result);
    }

    [HttpGet("daily")]
    public async Task<ActionResult<DailyNutritionResult>> GetDailyNutrition([FromQuery] DateOnly? date)
    {
        var query = new GetDailyNutritionQuery
        {
            Date = date ?? await TodayAsync()
        };

        var result = await _mediator.Send(query);
        return Ok(result);
    }

    /// <summary>The day's check-in (today by default): the meals logged and the targets met.</summary>
    [HttpGet("habits")]
    public async Task<ActionResult<DailyHabitsDto>> GetHabits([FromQuery] DateOnly? date) =>
        Ok(await _mediator.Send(new GetDailyHabitsQuery(date)));

    /// <summary>The seven days that end on <paramref name="to"/> (today by default): food against the targets, training and weight.</summary>
    [HttpGet("week-report")]
    public async Task<ActionResult<WeekReportDto>> GetWeekReport([FromQuery] DateOnly? to) =>
        Ok(await _mediator.Send(new GetWeekReportQuery(to)));

    /// <summary>The same week as a PNG, for a chat.</summary>
    [HttpGet("week-report/image")]
    [Produces("image/png")]
    [ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK)]
    [ResponseCache(NoStore = true)]
    public async Task<IActionResult> GetWeekReportImage([FromQuery] DateOnly? to) =>
        File(await _mediator.Send(new GetWeekReportImageQuery(to)), "image/png");

    [HttpPost("ai/analyze-image")]
    [RequiresFeature(FeatureFlags.AiAssistant)]
    [RequestSizeLimit(PhotoLimits.MaxRequestBytes)]
    public async Task<ActionResult<FoodAnalysisResult>> AnalyzeFoodImage(IFormFile image)
    {
        using var memoryStream = new MemoryStream();
        await image.CopyToAsync(memoryStream);
        return await EstimateAsync(new EstimateFoodFromPhotoCommand(Image: memoryStream.ToArray()));
    }

    /// <summary>
    /// The same analysis for a photo at a public https address, which the API downloads (no larger than an upload, no
    /// redirects). An MCP client passes the address of a photo it holds instead of writing out its bytes.
    /// </summary>
    [HttpPost("ai/analyze-image-url")]
    [RequiresFeature(FeatureFlags.AiAssistant)]
    public Task<ActionResult<FoodAnalysisResult>> AnalyzeFoodImageUrl([FromBody] ImageUrlRequest request) =>
        EstimateAsync(new EstimateFoodFromPhotoCommand(ImageUrl: request.ImageUrl ?? string.Empty));

    /// <summary>An estimate's refused input is a 400 with its own error code, as it always was.</summary>
    private async Task<ActionResult<FoodAnalysisResult>> EstimateAsync(IRequest<FoodAnalysisResult> command)
    {
        try
        {
            return Ok(await _mediator.Send(command, HttpContext.RequestAborted));
        }
        catch (FoodEstimateInputException ex)
        {
            return BadRequest(new { errorCode = ex.ErrorCode, error = ex.Message });
        }
    }

    /// <summary>
    /// Deletes a photo the person sent for an analysis, before its removal 30 days on
    /// (docs/AI.md#logging-a-meal-from-words-or-a-photo). 404 when it is not theirs or is already gone.
    /// </summary>
    [HttpDelete("ai/photo")]
    public async Task<IActionResult> DeleteAnalysisPhoto([FromQuery] string imageUrl, CancellationToken cancellationToken)
    {
        await _mediator.Send(new Mizan.Application.Ai.DeleteAnalysisPhotoCommand(imageUrl), cancellationToken);
        return NoContent();
    }

    /// <summary>A sentence becomes a proposal, the way a photo does. Nothing is logged until the person confirms it.</summary>
    [HttpPost("ai/analyze-text")]
    [RequiresFeature(FeatureFlags.AiAssistant)]
    public Task<ActionResult<FoodAnalysisResult>> AnalyzeFoodText([FromBody] AnalyzeFoodTextRequest request) =>
        EstimateAsync(new EstimateFoodFromTextCommand(request.Description));

    public const int MaxDescriptionLength = EstimateFoodFromTextCommand.MaxDescriptionLength;
}
