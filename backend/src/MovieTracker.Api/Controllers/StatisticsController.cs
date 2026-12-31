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
    /// What the signed-in user's diary adds up to: their totals, their viewings per month of this year, how
    /// often they gave each rating, and their genres and tags. About their own viewings only.
    /// </summary>
    [HttpGet(Name = "getStatistics")]
    [ProducesResponseType<StatisticsResponse>(StatusCodes.Status200OK)]
    public async Task<ActionResult<StatisticsResponse>> GetStatistics(CancellationToken cancellationToken)
    {
        var view = await statistics.GetAsync(User.GetUserId(), cancellationToken);
        return view.ToResponse();
    }

    /// <summary>
    /// The signed-in user's viewings per month, always January to December, including the ones without a viewing.
    /// <paramref name="period"/> is <c>thisYear</c> (the default), a year, e.g. <c>2025</c>, or <c>allTime</c>, which
    /// adds up each month over all years. With <paramref name="tag"/> (repeatable), only viewings with any (<c>tagMatch=any</c>,
    /// the default) or all (<c>tagMatch=all</c>) of these tags are counted (case does not matter).
    /// </summary>
    [HttpGet("viewings-per-month", Name = "getViewingsPerMonth")]
    [ProducesResponseType<IReadOnlyList<MonthlyViewingsResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, MediaTypeNames.Application.ProblemJson)]
    public async Task<ActionResult<IReadOnlyList<MonthlyViewingsResponse>>> GetViewingsPerMonth(
        [FromQuery, RegularExpression("thisYear|allTime|[1-9][0-9]{3}")] string period = "thisYear",
        [FromQuery, TagFilter] string[]? tag = null,
        [FromQuery, AllowedValues("any", "all")] string tagMatch = "any",
        CancellationToken cancellationToken = default)
    {
        var filter = new MonthlyViewingsFilter(
            period switch
            {
                "thisYear" => new MonthsPeriod.ThisYear(),
                "allTime" => new MonthsPeriod.AllTime(),
                _ => new MonthsPeriod.CalendarYear(int.Parse(period, CultureInfo.InvariantCulture)),
            },
            TagList.Normalize(tag),
            tagMatch == "all" ? TagMatch.All : TagMatch.Any);
        var months = await statistics.GetViewingsPerMonthAsync(User.GetUserId(), filter, cancellationToken);
        return Ok(months.Select(month => month.ToResponse()).ToList());
    }
}
