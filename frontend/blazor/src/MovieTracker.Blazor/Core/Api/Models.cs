using System.Text.Json.Serialization;

namespace MovieTracker.Blazor.Core.Api;

// C# mirror of the backend contracts (backend/src/MovieTracker.Api/Contracts).
// Dates without time are DateOnly ("2026-10-31").

public sealed record PagedResponse<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount);

public sealed record Genre(int Id, string Name);

public sealed record MovieRef(Guid Id, string Title, DateOnly? ReleaseDate, string? PosterUrl);

/// <param name="LatestRating">Half stars: 1 = 0.5 stars, 10 = 5 stars.</param>
/// <param name="Tags">Those of the diary entries for the movie and of its watchlist item, alphabetical.</param>
public sealed record MovieSummary(
    Guid Id,
    string Title,
    DateOnly? ReleaseDate,
    string? PosterUrl,
    IReadOnlyList<Genre> Genres,
    int? LatestRating,
    int WatchCount,
    bool OnWatchlist,
    IReadOnlyList<string> Tags);

/// <param name="TmdbId">Set for movies from TMDB (shared, read-only). Null for movies the user added manually (private, editable).</param>
/// <param name="LatestRating">Half stars: 1 = 0.5 stars, 10 = 5 stars.</param>
public sealed record Movie(
    Guid Id,
    string Title,
    string? OriginalTitle,
    DateOnly? ReleaseDate,
    int? RuntimeMinutes,
    string? Overview,
    string? PosterUrl,
    int? TmdbId,
    IReadOnlyList<Genre> Genres,
    int? LatestRating,
    int WatchCount,
    bool OnWatchlist,
    DateOnly? LastWatchedOn,
    DateTimeOffset CreatedAt)
{
    public MovieRef ToRef() => new(Id, Title, ReleaseDate, PosterUrl);
}

public sealed record MovieRequest(
    string Title,
    string? OriginalTitle,
    DateOnly? ReleaseDate,
    int? RuntimeMinutes,
    string? Overview,
    string? PosterUrl,
    IReadOnlyList<int> GenreIds);

/// <summary>
/// A search hit: one of the user's manually added movies (<see cref="MovieId"/> set, <see cref="TmdbId"/> null)
/// or a TMDB movie (<see cref="TmdbId"/> set; <see cref="MovieId"/> only if it was imported before).
/// </summary>
public sealed record MovieSearchResult(
    Guid? MovieId,
    int? TmdbId,
    string Title,
    string? OriginalTitle,
    DateOnly? ReleaseDate,
    string? PosterUrl);

/// <param name="TmdbAvailable">False if the server has no TMDB access or TMDB is down: the items are then only manual movies.</param>
public sealed record MovieSearchResponse(IReadOnlyList<MovieSearchResult> Items, bool TmdbAvailable);

/// <summary>The sort orders of the movie list ("-" is descending).</summary>
public static class MovieSort
{
    public const string Title = "title";
    public const string TitleDescending = "-title";
    public const string ReleaseDate = "releaseDate";
    public const string ReleaseDateDescending = "-releaseDate";
    public const string CreatedAt = "createdAt";
    public const string CreatedAtDescending = "-createdAt";
}

/// <param name="Tag">Only movies with these tags in the diary or on the watchlist (case does not matter), see <paramref name="TagMatch"/>.</param>
/// <param name="Watched">True: only movies in the diary; false: only movies that are not; null: both.</param>
/// <param name="YearFrom">Only movies released in this year or later. Movies without a release date do not match.</param>
/// <param name="YearTo">Only movies released in this year or earlier. Movies without a release date do not match.</param>
/// <param name="RatingFrom">Only movies whose latest rating is at least this, in half stars (1-10). Unrated movies do not match.</param>
/// <param name="RatingTo">Only movies whose latest rating is at most this, in half stars (1-10). Unrated movies do not match.</param>
public sealed record MovieQuery(
    string? Search = null,
    int? GenreId = null,
    int? YearFrom = null,
    int? YearTo = null,
    string? Sort = null,
    int? Page = null,
    int? PageSize = null,
    int? RatingFrom = null,
    int? RatingTo = null,
    bool? Watched = null,
    IReadOnlyList<string>? Tag = null,
    TagMatch? TagMatch = null);

/// <param name="Rating">Half stars: 1 = 0.5 stars, 10 = 5 stars.</param>
/// <param name="Tags">Normalized by the server: lower case, alphabetical.</param>
public sealed record DiaryEntry(
    Guid Id,
    MovieRef Movie,
    DateOnly WatchedOn,
    int? Rating,
    string? Review,
    bool IsRewatch,
    bool Liked,
    IReadOnlyList<string> Tags,
    DateTimeOffset CreatedAt);

/// <summary>
/// The share link of the signed-in user's diary. <paramref name="Token"/> is the secret of the link, so treat it
/// like a password: whoever has it reads the whole diary. The link is <c>&lt;origin&gt;/shared/diary/&lt;token&gt;</c>.
/// </summary>
/// <param name="IsEnabled">Whether the link works. While false, the diary is private and the link reads as unknown.</param>
/// <param name="UpdatedAt">When the share was last turned on or off, or given a new token.</param>
public sealed record DiaryShare(string Token, bool IsEnabled, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt);

public sealed record DiaryShareRequest(bool IsEnabled);

/// <summary>A diary somebody shared by link, as a visitor of the link sees it.</summary>
/// <param name="OwnerName">The display name of the diary's owner.</param>
public sealed record SharedDiary(string OwnerName, PagedResponse<DiaryEntry> Entries);

public sealed record DiaryEntryRequest(
    Guid MovieId,
    DateOnly WatchedOn,
    int? Rating,
    string? Review,
    bool IsRewatch,
    bool Liked,
    IReadOnlyList<string> Tags);

/// <param name="Tag">Only entries with these tags (case does not matter), see <paramref name="TagMatch"/>.</param>
/// <param name="RatingFrom">Only entries rated at least this, in half stars (1-10). Unrated entries do not match.</param>
/// <param name="RatingTo">Only entries rated at most this, in half stars (1-10). Unrated entries do not match.</param>
/// <param name="Untagged">Only entries without any tags. Together with <paramref name="Tag"/>, nothing matches.</param>
public sealed record DiaryQuery(
    string? From = null,
    string? To = null,
    Guid? MovieId = null,
    IReadOnlyList<string>? Tag = null,
    int? RatingFrom = null,
    int? RatingTo = null,
    int? Page = null,
    int? PageSize = null,
    TagMatch? TagMatch = null,
    string? Missing = null,
    bool Untagged = false);

/// <param name="Tags">Normalized by the server: lower case, alphabetical.</param>
/// <param name="Genres">The movie's genres, alphabetically.</param>
/// <param name="RuntimeMinutes">The movie's runtime in minutes; null if unknown.</param>
public sealed record WatchlistItem(
    MovieRef Movie,
    DateTimeOffset AddedAt,
    string? Note,
    IReadOnlyList<string> Tags,
    IReadOnlyList<Genre> Genres,
    int? RuntimeMinutes);

/// <summary>A page of the watchlist.</summary>
/// <param name="UnfilteredCount">The number of items on the watchlist, whatever the filter; <c>TotalCount</c> counts the matching ones.</param>
public sealed record WatchlistPage(
    IReadOnlyList<WatchlistItem> Items,
    int Page,
    int PageSize,
    int TotalCount,
    int UnfilteredCount);

public sealed record WatchlistItemRequest(string? Note, IReadOnlyList<string> Tags);

[JsonConverter(typeof(JsonStringEnumConverter<ActivityType>))]
public enum ActivityType
{
    [JsonStringEnumMemberName("diaryEntryAdded")] DiaryEntryAdded,
    [JsonStringEnumMemberName("diaryEntryUpdated")] DiaryEntryUpdated,
    [JsonStringEnumMemberName("diaryEntryDeleted")] DiaryEntryDeleted,
    [JsonStringEnumMemberName("diaryShareEnabled")] DiaryShareEnabled,
    [JsonStringEnumMemberName("diaryShareDisabled")] DiaryShareDisabled,
    [JsonStringEnumMemberName("diaryShareLinkReplaced")] DiaryShareLinkReplaced,
    [JsonStringEnumMemberName("watchlistItemAdded")] WatchlistItemAdded,
    [JsonStringEnumMemberName("watchlistNoteChanged")] WatchlistNoteChanged,
    [JsonStringEnumMemberName("watchlistTagsChanged")] WatchlistTagsChanged,
    [JsonStringEnumMemberName("watchlistItemRemoved")] WatchlistItemRemoved,
    [JsonStringEnumMemberName("movieImported")] MovieImported,
    [JsonStringEnumMemberName("movieAdded")] MovieAdded,
    [JsonStringEnumMemberName("movieUpdated")] MovieUpdated,
    [JsonStringEnumMemberName("movieDeleted")] MovieDeleted,
    [JsonStringEnumMemberName("letterboxdImported")] LetterboxdImported,
}

/// <summary>Something the user did that modified the database.</summary>
/// <param name="OccurredAt">When it happened.</param>
/// <param name="MovieId">The movie it was about. Null if it was not about one movie, or the movie was deleted since.</param>
/// <param name="MovieTitle">The movie's title when it happened. Null if it was not about one movie.</param>
/// <param name="Detail">What exactly happened, in a few words (e.g. the rating or the note).</param>
public sealed record ActivityLogEntry(
    Guid Id,
    ActivityType Type,
    DateTimeOffset OccurredAt,
    Guid? MovieId,
    string? MovieTitle,
    string? Detail);

public sealed record PageQuery(int? Page = null, int? PageSize = null);

/// <summary>How several tags of a filter are combined.</summary>
public enum TagMatch
{
    Any,
    All,
}

/// <summary><c>Any</c>: at least one of the genres, <c>All</c>: every one of them.</summary>
public enum GenreMatch
{
    Any,
    All,
}

/// <param name="GenreIds">Only movies with these genres; all movies if empty.</param>
/// <param name="GenreMatch">How <c>GenreIds</c> are combined. Default: <c>Any</c>.</param>
/// <param name="ReleasedFrom">Only movies released on or after this day ("YYYY-MM-DD"); movies without release date are left out.</param>
/// <param name="ReleasedTo">Only movies released on or before this day ("YYYY-MM-DD"); movies without release date are left out.</param>
/// <param name="AddedFrom">Only movies put on the watchlist on or after this day ("YYYY-MM-DD", UTC).</param>
/// <param name="AddedTo">Only movies put on the watchlist on or before this day ("YYYY-MM-DD", UTC).</param>
/// <param name="RuntimeFrom">Only movies that are at least this many minutes long; movies without runtime are left out.</param>
/// <param name="RuntimeTo">Only movies that are at most this many minutes long; movies without runtime are left out.</param>
/// <param name="Search">Only movies whose title or original title contains this text.</param>
/// <param name="Tag">Only items with these tags (case does not matter), see <paramref name="TagMatch"/>.</param>
public sealed record WatchlistQuery(
    IReadOnlyList<int>? GenreIds = null,
    GenreMatch? GenreMatch = null,
    string? ReleasedFrom = null,
    string? ReleasedTo = null,
    string? AddedFrom = null,
    string? AddedTo = null,
    int? RuntimeFrom = null,
    int? RuntimeTo = null,
    string? Search = null,
    IReadOnlyList<string>? Tag = null,
    int? Page = null,
    int? PageSize = null,
    TagMatch? TagMatch = null,
    bool Watched = false);

public sealed record User(Guid Id, string Email, string Name, string? PictureUrl);

[JsonConverter(typeof(JsonStringEnumConverter<ImportStatus>))]
public enum ImportStatus
{
    [JsonStringEnumMemberName("running")] Running,
    [JsonStringEnumMemberName("completed")] Completed,
    [JsonStringEnumMemberName("failed")] Failed,
}

/// <summary>A film as Letterboxd names it.</summary>
public sealed record ImportFilm(string Name, int? Year);

/// <param name="DiaryEntriesSkipped">Viewings that were in the diary already (same movie, same day).</param>
/// <param name="WatchlistItemsSkipped">Films that were on the watchlist already.</param>
/// <param name="ManualMovies">Films TMDB does not know (or the server has no TMDB access): added as manual movies.</param>
/// <param name="FailedFilms">Films that could not be looked up because TMDB failed. Not imported; importing again retries them.</param>
/// <param name="Warnings">Rows of the export that were skipped, and why.</param>
public sealed record ImportResult(
    int DiaryEntriesImported,
    int DiaryEntriesSkipped,
    int WatchlistItemsImported,
    int WatchlistItemsSkipped,
    IReadOnlyList<ImportFilm> ManualMovies,
    IReadOnlyList<ImportFilm> FailedFilms,
    IReadOnlyList<string> Warnings);

/// <param name="FilmsTotal">The number of different films in the diary and the watchlist; 0 until the import has started.</param>
public sealed record ImportJob(
    Guid Id,
    ImportStatus Status,
    int FilmsTotal,
    int FilmsProcessed,
    ImportResult? Result,
    string? Error);

/// <summary>The whole diary in numbers, over its whole time, whatever the filters are.</summary>
/// <param name="Viewings">Logged viewings, rewatches included.</param>
/// <param name="Movies">Distinct movies among them: a movie watched three times counts once.</param>
/// <param name="Reviews">Viewings that were written about.</param>
/// <param name="RuntimeMinutes">The runtime of the watched movies, added up, over
/// <paramref name="ViewingsWithKnownRuntime"/> only.</param>
/// <param name="ViewingsWithKnownRuntime">How many viewings the runtime is made of: a movie without a runtime
/// cannot contribute.</param>
/// <param name="AverageRating">In half stars, over <paramref name="RatedViewings"/> only. Null while nothing is
/// rated.</param>
/// <param name="LongestStreakDays">The most days in a row with at least one viewing, ever.</param>
/// <param name="CurrentStreakDays">The days in a row reaching up to today; yesterday still counts.</param>
public sealed record ViewingTotals(
    int Viewings,
    int Movies,
    int Rewatches,
    int Liked,
    int Reviews,
    int RuntimeMinutes,
    int ViewingsWithKnownRuntime,
    decimal? AverageRating,
    int RatedViewings,
    int LongestStreakDays,
    int CurrentStreakDays,
    DateOnly? FirstViewingOn,
    DateOnly? LastViewingOn);

/// <param name="Year">Null if the viewings are those of this month in all years.</param>
/// <param name="Month">From 1 (January) to 12 (December).</param>
public sealed record MonthlyViewings(int? Year, int Month, int Viewings);

/// <param name="Weekday">From 1 (Monday) to 7 (Sunday), as in ISO 8601.</param>
public sealed record WeekdayViewings(int Weekday, int Viewings);

/// <param name="Period">A year ("2025") or "allTime" (the whole diary); null for this year.</param>
/// <param name="Tag">Only viewings with these tags (case does not matter), see <paramref name="TagMatch"/>.</param>
/// <param name="TagMatch">How the tags are combined. Default: any.</param>
public sealed record StatisticsQuery(
    string? Period = null, IReadOnlyList<string>? Tag = null, TagMatch? TagMatch = null);

/// <param name="Rating">In half stars: 1 is half a star, 10 is five stars.</param>
public sealed record RatingCount(int Rating, int Viewings);

/// <param name="Decade">Its first year, so 1970 is the 1970s.</param>
public sealed record DecadeViewings(int Decade, int Viewings);

/// <param name="FromMinutes">The shortest runtime of the band, included.</param>
/// <param name="ToMinutes">The runtime the next band starts at, excluded. Null in the last, open-ended band.</param>
public sealed record RuntimeViewings(int FromMinutes, int? ToMinutes, int Viewings);

/// <param name="AverageRating">In half stars, over the rated viewings of this genre. Null while none is rated.</param>
public sealed record GenreStatistics(string Name, int Viewings, decimal? AverageRating);

/// <param name="Tag">In the normalized form it is stored in.</param>
/// <param name="AverageRating">In half stars, over the rated viewings with this tag. Null while none is rated.</param>
public sealed record TagStatistics(string Tag, int Viewings, decimal? AverageRating);

/// <summary>
/// What the user's diary adds up to. The totals and all tags are those of the whole diary, everything else those of
/// the viewings that match the filters.
/// </summary>
/// <param name="AllTags">Every tag of the diary, most used first: what the viewings can be filtered by.</param>
/// <param name="ThisYear">The year that the period "thisYear" stands for.</param>
/// <param name="ViewingsPerMonth">The twelve months of the period, January first, including the ones without a viewing.</param>
/// <param name="ViewingsPerWeekday">The seven days of the week, Monday first, including the ones without a viewing.</param>
/// <param name="Ratings">How often each rating was given, from half a star to five, lowest first.</param>
/// <param name="Genres">Most watched first. A viewing counts for each genre of its movie.</param>
/// <param name="ViewingsWithoutGenre">Viewings of movies that have no genre, which <paramref name="Genres"/>
/// cannot account for.</param>
/// <param name="Decades">Oldest first, from the oldest watched decade to the newest, with the empty ones in
/// between.</param>
/// <param name="ViewingsWithoutReleaseDate">Viewings of movies that do not say when they came out, which
/// <paramref name="Decades"/> cannot account for.</param>
/// <param name="Runtimes">How long the watched movies are, in fixed bands, shortest first. Only the viewings of
/// movies that say how long they are.</param>
/// <param name="ViewingsWithoutRuntime">Viewings of movies that do not say how long they are, which
/// <paramref name="Runtimes"/> cannot account for.</param>
/// <param name="Tags">The tags of the viewings, most used first.</param>
public sealed record Statistics(
    ViewingTotals Totals,
    IReadOnlyList<string> AllTags,
    int ThisYear,
    IReadOnlyList<MonthlyViewings> ViewingsPerMonth,
    IReadOnlyList<WeekdayViewings> ViewingsPerWeekday,
    IReadOnlyList<RatingCount> Ratings,
    IReadOnlyList<GenreStatistics> Genres,
    int ViewingsWithoutGenre,
    IReadOnlyList<DecadeViewings> Decades,
    int ViewingsWithoutReleaseDate,
    IReadOnlyList<RuntimeViewings> Runtimes,
    int ViewingsWithoutRuntime,
    IReadOnlyList<TagStatistics> Tags);
