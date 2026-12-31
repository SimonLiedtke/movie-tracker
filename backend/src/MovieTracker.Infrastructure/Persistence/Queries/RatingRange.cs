using MovieTracker.Domain.Diary;

namespace MovieTracker.Infrastructure.Persistence.Queries;

internal static class RatingRange
{
    /// <summary>
    /// Every rating in the range (both ends included, null: open). Rating is value-converted, so EF Core can only
    /// compare it for equality: queries check whether the rating is one of these. Empty if the range is reversed.
    /// </summary>
    public static Rating[] Between(Rating? from, Rating? to)
    {
        var lowest = from?.HalfStars ?? Rating.MinHalfStars;
        var highest = to?.HalfStars ?? Rating.MaxHalfStars;
        return Enumerable.Range(lowest, Math.Max(0, highest - lowest + 1))
            .Select(halfStars => new Rating(halfStars))
            .ToArray();
    }
}
