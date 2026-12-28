using Microsoft.EntityFrameworkCore;
using MovieTracker.Application.Statistics;
using MovieTracker.Domain.Diary;

namespace MovieTracker.Infrastructure.Persistence.Repositories;

internal sealed class StatisticsRepository(MovieTrackerDbContext db) : IStatisticsRepository
{
    public async Task<IReadOnlyList<ViewingFact>> ListViewingsAsync(Guid userId, CancellationToken cancellationToken)
    {
        var rows = await db.DiaryEntries
            .AsNoTracking()
            .Where(entry => entry.UserId == userId)
            .Select(entry => new ViewingRow(
                entry.MovieId,
                entry.WatchedOn,
                entry.Rating,
                entry.IsRewatch,
                entry.Liked,
                entry.Review != null,
                entry.Movie.RuntimeMinutes,
                entry.Movie.ReleaseDate,
                entry.Movie.Genres.Select(genre => genre.Name).ToArray(),
                entry.Tags))
            .ToListAsync(cancellationToken);

        return rows.Select(row => row.ToModel()).ToList();
    }
}

/// <summary>
/// Like <see cref="Queries.DiaryEntryRow"/>: Rating is a value-converted type that EF Core cannot dereference in
/// SQL, and the arrays are the columns as they come, so the query projects into a row and the model is built from it.
/// </summary>
internal sealed record ViewingRow(
    Guid MovieId,
    DateOnly WatchedOn,
    Rating? Rating,
    bool IsRewatch,
    bool Liked,
    bool HasReview,
    int? RuntimeMinutes,
    DateOnly? ReleaseDate,
    string[] GenreNames,
    string[] Tags)
{
    public ViewingFact ToModel() => new(
        MovieId,
        WatchedOn,
        Rating,
        IsRewatch,
        Liked,
        HasReview,
        RuntimeMinutes,
        ReleaseDate?.Year,
        GenreNames,
        Tags);
}
