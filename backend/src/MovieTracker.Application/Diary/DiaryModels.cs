using MovieTracker.Application.Movies;
using MovieTracker.Domain.Diary;

namespace MovieTracker.Application.Diary;

public sealed record DiaryEntryView(
    Guid Id,
    MovieRef Movie,
    DateOnly WatchedOn,
    Rating? Rating,
    string? Review,
    bool IsRewatch,
    bool Liked,
    IReadOnlyList<string> Tags,
    DateTimeOffset CreatedAt);

/// <summary>Only entries watched in the range (both ends included) and, if set, of this movie, with these tags and rated in the range.</summary>
/// <param name="Tags">Entries with these tags (see <paramref name="TagMatch"/>), in their normalized form (<see cref="Domain.Tags.TagList"/>); null or empty: no restriction.</param>
/// <param name="RatingFrom">Entries rated at least this. Entries without a rating do not match.</param>
/// <param name="RatingTo">Entries rated at most this. Entries without a rating do not match.</param>
/// <param name="Missing">Only entries whose movie is missing this; null: no restriction.</param>
/// <param name="Untagged">Only entries without any tags. Together with <paramref name="Tags"/>, nothing matches.</param>
public sealed record DiaryFilter(
    DateOnly? From,
    DateOnly? To,
    Guid? MovieId,
    IReadOnlyList<string>? Tags = null,
    Rating? RatingFrom = null,
    Rating? RatingTo = null,
    TagMatch TagMatch = TagMatch.Any,
    MissingMovieData? Missing = null,
    bool Untagged = false);

/// <summary>
/// Something a movie may not say, which leaves its viewings out of a part of the statistics. Filtering the diary
/// by it answers which movies those are, so they can be completed.
/// </summary>
public enum MissingMovieData
{
    /// <summary>No release date: the viewing is in no decade.</summary>
    ReleaseDate,

    /// <summary>No runtime: the viewing is in no runtime band and adds no hours.</summary>
    Runtime,

    /// <summary>No genre at all: the viewing is in no genre.</summary>
    Genre,
}

public enum SaveDiaryEntryStatus
{
    Saved,

    /// <summary>The entry does not exist, or belongs to another user.</summary>
    NotFound,

    FutureDate,
    UnknownMovie,
}

public sealed record SaveDiaryEntryResult(SaveDiaryEntryStatus Status, DiaryEntryView? Entry = null);
