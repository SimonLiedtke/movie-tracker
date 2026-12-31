using MovieTracker.Domain.Diary;
using MovieTracker.Domain.Movies;

namespace MovieTracker.Application.Movies;

/// <summary>A movie as shown in a list of diary entries or watchlist items.</summary>
public sealed record MovieRef(Guid Id, string Title, DateOnly? ReleaseDate, string? PosterUrl);

/// <summary>A movie of the user's library, with the user's own numbers (rating, how often watched, watchlist).</summary>
/// <param name="Tags">Those of all of the user's diary entries for the movie and of its watchlist item, alphabetically.</param>
public sealed record MovieSummary(
    Guid Id,
    string Title,
    DateOnly? ReleaseDate,
    string? PosterUrl,
    IReadOnlyList<Genre> Genres,
    Rating? LatestRating,
    int WatchCount,
    bool OnWatchlist,
    IReadOnlyList<string> Tags);

public sealed record MovieDetail(
    Guid Id,
    string Title,
    string? OriginalTitle,
    DateOnly? ReleaseDate,
    int? RuntimeMinutes,
    string? Overview,
    string? PosterUrl,
    int? TmdbId,
    IReadOnlyList<Genre> Genres,
    Rating? LatestRating,
    int WatchCount,
    bool OnWatchlist,
    DateOnly? LastWatchedOn,
    DateTimeOffset CreatedAt);

/// <summary>The uploaded poster of a manually added movie.</summary>
public sealed record PosterImage(string ContentType, byte[] Data, DateTimeOffset UpdatedAt);

public enum MovieSort
{
    Title,
    TitleDescending,
    ReleaseDate,
    ReleaseDateDescending,
    CreatedAt,
    CreatedAtDescending,
}

/// <param name="Search">Full-text search in title and original title.</param>
/// <param name="Year">Release year.</param>
/// <param name="YearFrom">Movies released in this year or later. Movies without a release date do not match.</param>
/// <param name="YearTo">Movies released in this year or earlier. Movies without a release date do not match.</param>
/// <param name="RatingFrom">Movies whose latest rating is at least this. Movies without a rating do not match.</param>
/// <param name="RatingTo">Movies whose latest rating is at most this. Movies without a rating do not match.</param>
/// <param name="Watched">True: only movies in the user's diary; false: only movies that are not; null: both.</param>
/// <param name="Tags">Movies with these tags (see <paramref name="TagMatch"/>), in their normalized form (<see cref="Domain.Tags.TagList"/>); null or empty: no restriction. A movie has the tags of all of the user's diary entries for it and of its watchlist item.</param>
public sealed record MovieListQuery(
    string? Search,
    int? GenreId,
    int? Year,
    MovieSort Sort,
    int Page,
    int PageSize,
    Rating? RatingFrom = null,
    Rating? RatingTo = null,
    int? YearFrom = null,
    int? YearTo = null,
    bool? Watched = null,
    IReadOnlyList<string>? Tags = null,
    TagMatch TagMatch = TagMatch.Any);

/// <summary>
/// One search hit: either one of the user's manually added movies (<see cref="MovieId"/> set, no <see cref="TmdbId"/>)
/// or a movie from TMDB (<see cref="TmdbId"/> set; <see cref="MovieId"/> only if it was imported before).
/// </summary>
public sealed record MovieSearchHit(
    Guid? MovieId,
    int? TmdbId,
    string Title,
    string? OriginalTitle,
    DateOnly? ReleaseDate,
    string? PosterUrl);

/// <param name="TmdbAvailable">False if TMDB is not configured or could not be reached; the hits are then only manual movies.</param>
public sealed record MovieSearchOutcome(IReadOnlyList<MovieSearchHit> Hits, bool TmdbAvailable);

public enum ImportTmdbMovieStatus
{
    /// <summary>The movie was saved now.</summary>
    Imported,

    /// <summary>The movie was saved before (by anybody).</summary>
    AlreadyImported,

    TmdbNotConfigured,
    TmdbUnavailable,
    UnknownTmdbMovie,
}

public sealed record ImportTmdbMovieResult(ImportTmdbMovieStatus Status, MovieDetail? Movie = null);

public enum SaveMovieStatus
{
    Saved,

    /// <summary>The movie does not exist, or belongs to another user.</summary>
    NotFound,

    /// <summary>Movies from TMDB cannot be changed.</summary>
    ReadOnly,

    UnknownGenres,

    /// <summary>
    /// The poster URL is neither an http(s) URL nor the URL of the movie's own uploaded poster (the one thing that is
    /// kept as it is when a movie is saved).
    /// </summary>
    InvalidPosterUrl,

    /// <summary>The uploaded poster is empty, too big or not a JPEG, PNG or WebP image.</summary>
    InvalidPosterImage,
}

/// <param name="UnknownGenreIds">Set if <see cref="Status"/> is <see cref="SaveMovieStatus.UnknownGenres"/>.</param>
public sealed record SaveMovieResult(
    SaveMovieStatus Status, MovieDetail? Movie = null, IReadOnlyList<int>? UnknownGenreIds = null);

public enum DeleteMovieResult
{
    Deleted,
    NotFound,

    /// <summary>Movies from TMDB cannot be deleted.</summary>
    ReadOnly,

    /// <summary>The movie is in the diary, which must not lose its history by accident.</summary>
    HasDiaryEntries,
}
