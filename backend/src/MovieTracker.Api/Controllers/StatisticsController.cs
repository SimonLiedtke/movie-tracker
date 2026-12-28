using Microsoft.AspNetCore.Mvc;
using MovieTracker.Api.Auth;
using MovieTracker.Api.Contracts;
using MovieTracker.Application.Statistics;

namespace MovieTracker.Api.Controllers;

[ApiController]
[Route("api/statistics")]
[Tags("Statistics")]
public sealed class StatisticsController(StatisticsService statistics) : ControllerBase
{
    /// <summary>
    /// What the signed-in user's diary adds up to: their totals, their viewings per month over the last year, how
    /// often they gave each rating, and their genres and tags. About their own viewings only.
    /// </summary>
    [HttpGet(Name = "getStatistics")]
    [ProducesResponseType<StatisticsResponse>(StatusCodes.Status200OK)]
    public async Task<ActionResult<StatisticsResponse>> GetStatistics(CancellationToken cancellationToken)
    {
        var view = await statistics.GetAsync(User.GetUserId(), cancellationToken);
        return view.ToResponse();
    }
}
