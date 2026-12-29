using System.ComponentModel.DataAnnotations;
using System.Net.Mime;
using Microsoft.AspNetCore.Mvc;
using MovieTracker.Api.Auth;
using MovieTracker.Api.Contracts;
using MovieTracker.Application;
using MovieTracker.Application.Diary;
using MovieTracker.Domain.Diary;
using MovieTracker.Domain.Tags;

namespace MovieTracker.Api.Controllers;

[ApiController]
[Route("api/diary-entries")]
[Tags("Diary")]
public sealed class DiaryEntriesController(DiaryService diary) : ControllerBase
{
    /// <summary>
    /// With <paramref name="tag"/> (repeatable), only entries with any (<c>tagMatch=any</c>, the default) or all
    /// (<c>tagMatch=all</c>) of these tags (case does not matter). With <paramref name="ratingFrom"/>
    /// and/or <paramref name="ratingTo"/> (in half stars), only entries rated in this range; unrated entries are left out.
    /// With <paramref name="missing"/>, only entries whose movie does not say when it came out
    /// (<c>missing=releaseDate</c>), how long it is (<c>missing=runtime</c>) or what genre it is
    /// (<c>missing=genre</c>) -- which is what leaves those viewings out of a part of the statistics.
    /// With <paramref name="untagged"/>, only entries without any tags; together with <paramref name="tag"/>, none match.
    /// </summary>
    [HttpGet(Name = "listDiaryEntries")]
    [ProducesResponseType<PagedResponse<DiaryEntryResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, MediaTypeNames.Application.ProblemJson)]
    public async Task<ActionResult<PagedResponse<DiaryEntryResponse>>> ListDiaryEntries(
        [FromQuery(Name = "from")] DateOnly? fromDate,
        [FromQuery(Name = "to")] DateOnly? toDate,
        [FromQuery] Guid? movieId,
        [FromQuery, TagFilter] string[]? tag = null,
        [FromQuery, AllowedValues("any", "all")] string tagMatch = "any",
        [FromQuery, Range(Rating.MinHalfStars, Rating.MaxHalfStars)] int? ratingFrom = null,
        [FromQuery, Range(Rating.MinHalfStars, Rating.MaxHalfStars)] int? ratingTo = null,
        [FromQuery, AllowedValues("releaseDate", "runtime", "genre")] string? missing = null,
        [FromQuery] bool untagged = false,
        [FromQuery, Range(1, int.MaxValue)] int page = 1,
        [FromQuery, Range(1, 100)] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        if (fromDate > toDate)
        {
            ModelState.AddModelError("from", "'from' must not be after 'to'.");
            return ValidationProblem(ModelState);
        }

        if (ratingFrom > ratingTo)
        {
            ModelState.AddModelError("ratingFrom", "'ratingFrom' must not be greater than 'ratingTo'.");
            return ValidationProblem(ModelState);
        }

        var filter = new DiaryFilter(
            fromDate,
            toDate,
            movieId,
            TagList.Normalize(tag),
            ratingFrom is { } lowest ? new Rating(lowest) : null,
            ratingTo is { } highest ? new Rating(highest) : null,
            tagMatch == "all" ? TagMatch.All : TagMatch.Any,
            missing switch
            {
                "releaseDate" => MissingMovieData.ReleaseDate,
                "runtime" => MissingMovieData.Runtime,
                "genre" => MissingMovieData.Genre,
                _ => null,
            },
            untagged);
        var result = await diary.ListAsync(User.GetUserId(), filter, page, pageSize, cancellationToken);
        return result.ToResponse(entry => entry.ToResponse());
    }

    /// <summary>The different tags in the diary, alphabetically: what the tag filter can offer.</summary>
    [HttpGet("tags", Name = "listDiaryEntryTags")]
    [ProducesResponseType<IReadOnlyList<string>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<string>>> ListDiaryEntryTags(CancellationToken cancellationToken) =>
        Ok(await diary.ListTagsAsync(User.GetUserId(), cancellationToken));

    [HttpGet("{entryId:guid}", Name = "getDiaryEntry")]
    [ProducesResponseType<DiaryEntryResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, MediaTypeNames.Application.ProblemJson)]
    public async Task<ActionResult<DiaryEntryResponse>> GetDiaryEntry(Guid entryId, CancellationToken cancellationToken)
    {
        var entry = await diary.GetAsync(User.GetUserId(), entryId, cancellationToken);
        if (entry is null)
        {
            return NotFound();
        }

        return entry.ToResponse();
    }

    [HttpPost(Name = "createDiaryEntry")]
    [ProducesResponseType<DiaryEntryResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, MediaTypeNames.Application.ProblemJson)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity, MediaTypeNames.Application.ProblemJson)]
    public async Task<ActionResult<DiaryEntryResponse>> CreateDiaryEntry(
        DiaryEntryRequest request, CancellationToken cancellationToken)
    {
        var result = await diary.CreateAsync(User.GetUserId(), request.ToDetails(), cancellationToken);
        if (result.Status != SaveDiaryEntryStatus.Saved)
        {
            return Failure(result.Status, request);
        }

        var response = result.Entry!.ToResponse();
        return CreatedAtRoute("getDiaryEntry", new { entryId = response.Id }, response);
    }

    [HttpPut("{entryId:guid}", Name = "updateDiaryEntry")]
    [ProducesResponseType<DiaryEntryResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, MediaTypeNames.Application.ProblemJson)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, MediaTypeNames.Application.ProblemJson)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity, MediaTypeNames.Application.ProblemJson)]
    public async Task<ActionResult<DiaryEntryResponse>> UpdateDiaryEntry(
        Guid entryId, DiaryEntryRequest request, CancellationToken cancellationToken)
    {
        var result = await diary.UpdateAsync(User.GetUserId(), entryId, request.ToDetails(), cancellationToken);
        if (result.Status != SaveDiaryEntryStatus.Saved)
        {
            return Failure(result.Status, request);
        }

        return result.Entry!.ToResponse();
    }

    [HttpDelete("{entryId:guid}", Name = "deleteDiaryEntry")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, MediaTypeNames.Application.ProblemJson)]
    public async Task<IActionResult> DeleteDiaryEntry(Guid entryId, CancellationToken cancellationToken)
    {
        if (!await diary.DeleteAsync(User.GetUserId(), entryId, cancellationToken))
        {
            return NotFound();
        }

        return NoContent();
    }

    private ActionResult Failure(SaveDiaryEntryStatus status, DiaryEntryRequest request)
    {
        switch (status)
        {
            case SaveDiaryEntryStatus.NotFound:
                return NotFound();
            case SaveDiaryEntryStatus.FutureDate:
                ModelState.AddModelError("watchedOn", "The viewing date must not be in the future.");
                return ValidationProblem(ModelState);
            default:
                return Problem(
                    statusCode: StatusCodes.Status422UnprocessableEntity,
                    title: "Unknown movie",
                    detail: $"No movie with ID {request.MovieId} exists.");
        }
    }
}
