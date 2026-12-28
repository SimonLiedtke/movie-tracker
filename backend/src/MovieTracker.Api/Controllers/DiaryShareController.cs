using System.Net.Mime;
using Microsoft.AspNetCore.Mvc;
using MovieTracker.Api.Auth;
using MovieTracker.Api.Contracts;
using MovieTracker.Application.Diary;

namespace MovieTracker.Api.Controllers;

/// <summary>
/// The signed-in user's own share of their diary. The diary behind it is read at
/// <see cref="SharedDiariesController"/>, which needs no session.
/// </summary>
[ApiController]
[Route("api/diary-share")]
[Tags("Diary")]
public sealed class DiaryShareController(DiaryShareService shares) : ControllerBase
{
    /// <summary>The share of the user's diary, or 404 if they have never shared it.</summary>
    [HttpGet(Name = "getDiaryShare")]
    [ProducesResponseType<DiaryShareResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, MediaTypeNames.Application.ProblemJson)]
    public async Task<ActionResult<DiaryShareResponse>> GetDiaryShare(CancellationToken cancellationToken)
    {
        var share = await shares.GetAsync(User.GetUserId(), cancellationToken);
        if (share is null)
        {
            return NotFound();
        }

        return share.ToResponse();
    }

    /// <summary>
    /// Turns the share on or off, creating it with a fresh token on first use. The token survives being turned
    /// off, so the same link works again afterwards.
    /// </summary>
    [HttpPut(Name = "setDiaryShare")]
    [ProducesResponseType<DiaryShareResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, MediaTypeNames.Application.ProblemJson)]
    public async Task<ActionResult<DiaryShareResponse>> SetDiaryShare(
        DiaryShareRequest request, CancellationToken cancellationToken)
    {
        // IsEnabled is guaranteed by [Required] once model validation has passed.
        var share = await shares.SetEnabledAsync(User.GetUserId(), request.IsEnabled!.Value, cancellationToken);
        return share.ToResponse();
    }

    /// <summary>
    /// Puts a new token in the link, which makes every link handed out so far stop working. For a link that
    /// reached someone it should not have. Whether the share is on or off does not change.
    /// </summary>
    [HttpPost("token", Name = "regenerateDiaryShareToken")]
    [ProducesResponseType<DiaryShareResponse>(StatusCodes.Status200OK)]
    public async Task<ActionResult<DiaryShareResponse>> RegenerateDiaryShareToken(CancellationToken cancellationToken)
    {
        var share = await shares.RegenerateAsync(User.GetUserId(), cancellationToken);
        return share.ToResponse();
    }
}
