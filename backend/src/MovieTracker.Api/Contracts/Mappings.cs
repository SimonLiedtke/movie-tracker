using MovieTracker.Application;
using MovieTracker.Application.Diary;
using MovieTracker.Application.Movies;
using MovieTracker.Application.Statistics;
using MovieTracker.Application.Watchlist;
using MovieTracker.Domain.Activity;
using MovieTracker.Domain.Movies;

namespace MovieTracker.Api.Contracts;

/// <summary>Maps what the Application layer returns to the responses of the API.</summary>
internal static class Mappings
{
    public static PagedResponse<TResponse> ToResponse<TItem, TResponse>(
        this PagedResult<TItem> result, Func<TItem, TResponse> map) =>
        new(result.Items.Select(map).ToList(), result.Page, result.PageSize, result.TotalCount);

    public static ActivityLogEntryResponse ToResponse(this ActivityLogEntry entry) => new(
        entry.Id, entry.Type.ToResponse(), entry.OccurredAt, entry.MovieId, entry.MovieTitle, entry.Detail);

    private static ActivityLogType ToResponse(this ActivityType type) => type switch
    {
        ActivityType.DiaryEntryAdded => ActivityLogType.DiaryEntryAdded,
        ActivityType.DiaryEntryUpdated => ActivityLogType.DiaryEntryUpdated,
        ActivityType.DiaryEntryDeleted => ActivityLogType.DiaryEntryDeleted,
        ActivityType.DiaryShareEnabled => ActivityLogType.DiaryShareEnabled,
        ActivityType.DiaryShareDisabled => ActivityLogType.DiaryShareDisabled,
        ActivityType.DiaryShareLinkReplaced => ActivityLogType.DiaryShareLinkReplaced,
        ActivityType.WatchlistItemAdded => ActivityLogType.WatchlistItemAdded,
        ActivityType.WatchlistNoteChanged => ActivityLogType.WatchlistNoteChanged,
        ActivityType.WatchlistTagsChanged => ActivityLogType.WatchlistTagsChanged,
        ActivityType.WatchlistItemRemoved => ActivityLogType.WatchlistItemRemoved,
        ActivityType.MovieImported => ActivityLogType.MovieImported,
        ActivityType.MovieAdded => ActivityLogType.MovieAdded,
        ActivityType.MovieUpdated => ActivityLogType.MovieUpdated,
        ActivityType.MovieDeleted => ActivityLogType.MovieDeleted,
        ActivityType.LetterboxdImported => ActivityLogType.LetterboxdImported,
        _ => throw new ArgumentOutOfRangeException(nameof(type), type, "Unknown activity type."),
    };

    public static GenreResponse ToResponse(this Genre genre) => new(genre.Id, genre.Name);

    public static MovieRefResponse ToResponse(this MovieRef movie) => new(movie.Id, movie.Title, movie.ReleaseDate, movie.PosterUrl);

    public static DiaryEntryResponse ToResponse(this DiaryEntryView entry) => new(
        entry.Id,
        entry.Movie.ToResponse(),
        entry.WatchedOn,
        entry.Rating?.HalfStars,
        entry.Review,
        entry.IsRewatch,
        entry.Liked,
        entry.Tags,
        entry.CreatedAt);

    public static DiaryShareResponse ToResponse(this DiaryShareView share) => new(
        share.Token, share.IsEnabled, share.CreatedAt, share.UpdatedAt);

    /// <summary>
    /// A diary entry for a visitor of a share link. They have no session, so the URL of an uploaded poster (which
    /// only its owner may read) is replaced by the one the share serves the same image at.
    /// </summary>
    public static DiaryEntryResponse ToSharedResponse(this DiaryEntryView entry, string token)
    {
        var response = entry.ToResponse();
        if (entry.Movie.PosterUrl?.StartsWith(MoviePosterUrl.PathPrefix, StringComparison.Ordinal) != true)
        {
            return response;
        }

        return response with
        {
            Movie = response.Movie with { PosterUrl = MoviePosterUrl.ForSharedDiary(token, entry.Movie.Id) },
        };
    }

    public static WatchlistItemResponse ToResponse(this WatchlistItemView item) => new(
        item.Movie.ToResponse(),
        item.AddedAt,
        item.Note,
        item.Tags,
        item.Genres.Select(ToResponse).ToList(),
        item.RuntimeMinutes);

    public static WatchlistPageResponse ToResponse(this WatchlistPage page) => new(
        page.Items.Select(item => item.ToResponse()).ToList(), page.Page, page.PageSize, page.TotalCount, page.UnfilteredCount);

    public static MovieSummaryResponse ToResponse(this MovieSummary movie) => new(
        movie.Id,
        movie.Title,
        movie.ReleaseDate,
        movie.PosterUrl,
        movie.Genres.Select(ToResponse).ToList(),
        movie.LatestRating?.HalfStars,
        movie.WatchCount,
        movie.OnWatchlist,
        movie.Tags);

    public static MovieResponse ToResponse(this MovieDetail movie) => new(
        movie.Id,
        movie.Title,
        movie.OriginalTitle,
        movie.ReleaseDate,
        movie.RuntimeMinutes,
        movie.Overview,
        movie.PosterUrl,
        movie.TmdbId,
        movie.Genres.Select(ToResponse).ToList(),
        movie.LatestRating?.HalfStars,
        movie.WatchCount,
        movie.OnWatchlist,
        movie.LastWatchedOn,
        movie.CreatedAt);

    public static MovieSearchResult ToResponse(this MovieSearchHit hit) => new(
        hit.MovieId, hit.TmdbId, hit.Title, hit.OriginalTitle, hit.ReleaseDate, hit.PosterUrl);

    public static StatisticsResponse ToResponse(this StatisticsView statistics) => new(
        statistics.Totals.ToResponse(),
        statistics.AllTags,
        statistics.ThisYear,
        statistics.ViewingsPerMonth
            .Select(month => new MonthlyViewingsResponse(month.Year, month.Month, month.Viewings))
            .ToList(),
        statistics.ViewingsPerWeekday
            .Select(weekday => new WeekdayViewingsResponse(weekday.Weekday, weekday.Viewings))
            .ToList(),
        statistics.Ratings.Select(rating => new RatingCountResponse(rating.Rating.HalfStars, rating.Viewings)).ToList(),
        statistics.Genres
            .Select(genre => new GenreStatisticsResponse(genre.Name, genre.Viewings, genre.AverageHalfStars))
            .ToList(),
        statistics.ViewingsWithoutGenre,
        statistics.Decades.Select(decade => new DecadeViewingsResponse(decade.Decade, decade.Viewings)).ToList(),
        statistics.ViewingsWithoutReleaseDate,
        statistics.Runtimes
            .Select(runtime => new RuntimeViewingsResponse(runtime.FromMinutes, runtime.ToMinutes, runtime.Viewings))
            .ToList(),
        statistics.ViewingsWithoutRuntime,
        statistics.Tags.Select(tag => new TagStatisticsResponse(tag.Tag, tag.Viewings, tag.AverageHalfStars)).ToList());

    private static ViewingTotalsResponse ToResponse(this ViewingTotals totals) => new(
        totals.Viewings,
        totals.Movies,
        totals.Rewatches,
        totals.Liked,
        totals.Reviews,
        totals.RuntimeMinutes,
        totals.ViewingsWithKnownRuntime,
        totals.AverageHalfStars,
        totals.RatedViewings,
        totals.LongestStreakDays,
        totals.CurrentStreakDays,
        totals.FirstViewingOn,
        totals.LastViewingOn);
}
