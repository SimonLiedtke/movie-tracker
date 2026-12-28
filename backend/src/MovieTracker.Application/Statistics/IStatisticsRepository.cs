using MovieTracker.Domain.Diary;

namespace MovieTracker.Application.Statistics;

/// <summary>Reads what the statistics are counted from. Every method only sees the viewings of the given user.</summary>
public interface IStatisticsRepository
{
    /// <summary>
    /// One fact per logged viewing, in no particular order. The statistics are counted from these in
    /// <see cref="StatisticsService"/> rather than by the database, so that the counting is one testable place;
    /// a personal diary stays small enough for that to be the cheaper trade.
    /// </summary>
    Task<IReadOnlyList<ViewingFact>> ListViewingsAsync(Guid userId, CancellationToken cancellationToken);
}

/// <summary>
/// What one viewing contributes to the statistics: its own fields, and of its movie only what is counted.
/// </summary>
/// <param name="MovieId">To count distinct movies; a movie watched twice gives two facts with the same ID.</param>
/// <param name="HasReview">Whether something was written, not what: the text itself is never counted.</param>
/// <param name="RuntimeMinutes">Of the movie, null if it does not say.</param>
/// <param name="ReleaseYear">Of the movie, null if it does not say. Only the year, since only the decade is counted.</param>
/// <param name="GenreNames">Of the movie, empty if it has none.</param>
/// <param name="Tags">Of the viewing, in their normalized form.</param>
public sealed record ViewingFact(
    Guid MovieId,
    DateOnly WatchedOn,
    Rating? Rating,
    bool IsRewatch,
    bool Liked,
    bool HasReview,
    int? RuntimeMinutes,
    int? ReleaseYear,
    IReadOnlyList<string> GenreNames,
    IReadOnlyList<string> Tags);
