using System.ComponentModel.DataAnnotations;

namespace MovieTracker.Api.Contracts;

/// <summary>
/// The state of the signed-in user's diary share. <see cref="Token"/> is the secret of the link, so this is only
/// ever sent to the owner of the share; the frontends build the link from it.
/// </summary>
public sealed record DiaryShareResponse(string Token, bool IsEnabled, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt);

public sealed class DiaryShareRequest
{
    /// <summary>
    /// Whether the link works. Turning it off keeps the token, so turning it on again hands out the same link;
    /// <c>POST /api/diary-share/token</c> is what retires a link that got out.
    /// </summary>
    [Required]
    public bool? IsEnabled { get; init; }
}

/// <summary>A shared diary as a visitor of the link sees it, without signing in.</summary>
public sealed record SharedDiaryResponse(string OwnerName, PagedResponse<DiaryEntryResponse> Entries);
