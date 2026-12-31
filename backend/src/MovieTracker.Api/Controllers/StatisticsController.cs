using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Net.Mime;
using Microsoft.AspNetCore.Mvc;
using MovieTracker.Api.Auth;
using MovieTracker.Api.Contracts;
using MovieTracker.Application;
using MovieTracker.Application.Statistics;
using MovieTracker.Domain.Tags;

namespace MovieTracker.Api.Controllers;

[ApiController]
[Route("api/statistics")]
[Tags("Statistics")]
public sealed class StatisticsController(StatisticsService statistics) : ControllerBase
{
    /// <summary>
    /// What the signed-in user's diary adds up to: the totals of the whole diary, and the viewings per month and
    /// per weekday, how often each rating was given, the genres, decades, runtimes and tags of the viewings that match the filters.
    /// About their own viewings only. <paramref name="period"/> is <c>thisYear</c> (the default), a year, e.g.
    /// <c>2025</c>, or <c>allTime</c>. With <paramref name="tag"/> (repeatable), only viewings with any
    /// (<c>tagMatch=any</c>, the default) or all (<c>tagMatch=all</c>) of these tags count (case does not matter).
    /// </summary>
    [HttpGet(Name = "getStatistics")]
    [ProducesResponseType<StatisticsResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, MediaTypeNames.Application.ProblemJson)]
    public async Task<ActionResult<StatisticsResponse>> GetStatistics(
        [FromQuery, RegularExpression("thisYear|allTime|[1-9][0-9]{3}")] string period = "thisYear",
        [FromQuery, TagFilter] string[]? tag = null,
        [FromQuery, AllowedValues("any", "all")] string tagMatch = "any",
        CancellationToken cancellationToken = default)
    {
        var filter = new StatisticsFilter(
            period switch
            {
                "thisYear" => new StatisticsPeriod.ThisYear(),
                "allTime" => new StatisticsPeriod.AllTime(),
                _ => new StatisticsPeriod.CalendarYear(int.Parse(period, CultureInfo.InvariantCulture)),
            },
            TagList.Normalize(tag),
            tagMatch == "all" ? TagMatch.All : TagMatch.Any);
        var view = await statistics.GetAsync(User.GetUserId(), filter, cancellationToken);
        return view.ToResponse();
    }
}
