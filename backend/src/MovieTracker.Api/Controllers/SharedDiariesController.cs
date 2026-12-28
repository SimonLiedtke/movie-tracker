using System.ComponentModel.DataAnnotations;
using System.Net.Mime;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Net.Http.Headers;
using MovieTracker.Api.Contracts;
using MovieTracker.Application.Diary;
using MovieTracker.Domain.Movies;

namespace MovieTracker.Api.Controllers;

/// <summary>
/// A diary that its owner shared by link, for whoever has the link: no session, and nothing but reading that one
/// diary. A token that belongs to no share, or to one that is turned off, is answered with 404, so a link that was
/// turned off cannot be told from one that never existed.
/// Owners manage their own link at <see cref="DiaryShareController"/>.
/// </summary>
[ApiController]
[Route("api/shared-diaries/{token}")]
[AllowAnonymous]
[Tags("Diary")]
public sealed class SharedDiariesController(DiaryShareService shares) : ControllerBase
{
    /// <summary>
    /// A page of the shared diary, newest viewing first. The whole diary is shared, so there is nothing to filter by.
    /// </summary>
    [HttpGet(Name = "getSharedDiary")]
    [ProducesResponseType<SharedDiaryResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, MediaTypeNames.Application.ProblemJson)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, MediaTypeNames.Application.ProblemJson)]
    public async Task<ActionResult<SharedDiaryResponse>> GetSharedDiary(
        string token,
        [FromQuery, Range(1, int.MaxValue)] int page = 1,
        [FromQuery, Range(1, 100)] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        var shared = await shares.GetSharedDiaryAsync(token, page, pageSize, cancellationToken);
        if (shared is null)
        {
            return NotFound();
        }

        // A visitor has no session, so uploaded posters are reached through the token instead of the movies API.
        return new SharedDiaryResponse(
            shared.OwnerName,
            shared.Entries.ToResponse(entry => entry.ToSharedResponse(shared.Token)));
    }

    /// <summary>
    /// The image of an uploaded poster of a movie in the shared diary: the same image as
    /// <c>GET /api/movies/{movieId}/poster</c>, which only its owner may read. 404 for a movie the shared diary
    /// has no entry about, and for movies whose poster is an external URL.
    /// </summary>
    [HttpGet("movies/{movieId:guid}/poster", Name = "getSharedDiaryMoviePoster")]
    [ProducesResponseType<FileContentResult>(
        StatusCodes.Status200OK,
        MoviePoster.JpegContentType,
        MoviePoster.PngContentType,
        MoviePoster.WebPContentType)]
    [ProducesResponseType(StatusCodes.Status304NotModified)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, MediaTypeNames.Application.ProblemJson)]
    public async Task<IActionResult> GetSharedDiaryMoviePoster(
        string token, Guid movieId, CancellationToken cancellationToken)
    {
        var poster = await shares.GetSharedPosterAsync(token, movieId, cancellationToken);
        if (poster is null)
        {
            return NotFound();
        }

        // The URL stays the same when the poster is replaced, so browsers must ask again (cheap: 304 with the ETag).
        // Private: the link is a secret, so shared caches must not keep the image for everybody.
        Response.Headers.CacheControl = "private, no-cache";
        Response.Headers.XContentTypeOptions = "nosniff";
        return File(
            poster.Data,
            poster.ContentType,
            poster.UpdatedAt,
            new EntityTagHeaderValue($"\"{poster.UpdatedAt.UtcTicks}\""));
    }
}
