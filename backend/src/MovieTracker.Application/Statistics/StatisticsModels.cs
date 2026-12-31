using MovieTracker.Domain.Diary;

namespace MovieTracker.Application.Statistics;

/// <summary>
/// What a user's diary adds up to. Every number is about their own viewings only, and a user who has logged
/// nothing yet gets zeros and empty lists rather than nothing at all. The <paramref name="Totals"/> and
/// <paramref name="AllTags"/> are those of the whole diary, everything else only counts the viewings that match the
/// <see cref="StatisticsFilter"/>.
/// </summary>
/// <param name="AllTags">Every tag of the diary, most used first: what the viewings can be filtered by.</param>
/// <param name="ThisYear">The year that is now, which is the one <see cref="StatisticsPeriod.ThisYear"/> stands for.</param>
/// <param name="ViewingsPerMonth">The twelve months of the period, January first, including the ones without a viewing.</param>
/// <param name="ViewingsPerWeekday">The seven days of the week, Monday first, including the ones without a viewing.</param>
/// <param name="Ratings">How often each rating was given, every rating from half a star to five, lowest first.</param>
/// <param name="Genres">The genres of the watched movies, most watched first.</param>
/// <param name="ViewingsWithoutGenre">
/// Viewings of movies that have no genre at all, which <paramref name="Genres"/> cannot account for. Manually
/// added movies often have none, so leaving this out would quietly drop them from the breakdown.
/// </param>
/// <param name="Decades">
/// The decades the watched movies were released in, oldest first, from the oldest watched decade to the newest and
/// including the ones in between that nothing was watched from.
/// </param>
/// <param name="ViewingsWithoutReleaseDate">
/// Viewings of movies that do not say when they came out, which <paramref name="Decades"/> cannot account for.
/// </param>
/// <param name="Runtimes">
/// How long the watched movies are, in fixed bands, shortest first. Only the viewings of movies that say how long
/// they are.
/// </param>
/// <param name="ViewingsWithoutRuntime">
/// Viewings of movies that do not say how long they are, which <paramref name="Runtimes"/> cannot account for.
/// </param>
/// <param name="Tags">The tags of the matching viewings, most used first.</param>
public sealed record StatisticsView(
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

/// <summary>
/// The whole diary in numbers, over its whole time, whatever the <see cref="StatisticsFilter"/> is.
/// </summary>
/// <param name="Viewings">Logged viewings, rewatches included.</param>
/// <param name="Movies">Distinct movies among them, so a movie watched three times counts once.</param>
/// <param name="Rewatches">Viewings marked as a rewatch.</param>
/// <param name="Liked">Viewings marked as liked.</param>
/// <param name="Reviews">Viewings that were written about.</param>
/// <param name="RuntimeMinutes">
/// The runtime of the watched movies, added up. Only of the <paramref name="ViewingsWithKnownRuntime"/>: a movie
/// without a runtime, which manually added ones often are, cannot contribute.
/// </param>
/// <param name="ViewingsWithKnownRuntime">
/// How many viewings <paramref name="RuntimeMinutes"/> is made of, so the page can say what it is based on instead
/// of presenting an incomplete sum as the whole truth.
/// </param>
/// <param name="AverageHalfStars">
/// The average rating, over the <paramref name="RatedViewings"/> only. Null while nothing is rated. In half stars,
/// like every other rating of the API, so 7.5 means 3.75 of 5 stars.
/// </param>
/// <param name="RatedViewings">How many viewings carry a rating at all.</param>
/// <param name="LongestStreakDays">The most days in a row with at least one viewing, ever.</param>
/// <param name="CurrentStreakDays">
/// The days in a row with a viewing that reach up to today. Yesterday still counts, so a streak is only broken
/// once a whole day passed without a viewing, rather than every morning until something is logged.
/// </param>
/// <param name="FirstViewingOn">The oldest logged viewing, null while there is none.</param>
/// <param name="LastViewingOn">The most recent logged viewing, null while there is none.</param>
public sealed record ViewingTotals(
    int Viewings,
    int Movies,
    int Rewatches,
    int Liked,
    int Reviews,
    int RuntimeMinutes,
    int ViewingsWithKnownRuntime,
    decimal? AverageHalfStars,
    int RatedViewings,
    int LongestStreakDays,
    int CurrentStreakDays,
    DateOnly? FirstViewingOn,
    DateOnly? LastViewingOn);

/// <param name="Year">The year of the month. Null if the viewings are those of this month in all years.</param>
/// <param name="Month">From 1 (January) to 12 (December).</param>
public sealed record MonthlyViewings(int? Year, int Month, int Viewings);

/// <param name="Weekday">From 1 (Monday) to 7 (Sunday), as in ISO 8601.</param>
public sealed record WeekdayViewings(int Weekday, int Viewings);

/// <summary>The time the viewings are counted in. Whichever it is, the viewings per month have twelve months.</summary>
public abstract record StatisticsPeriod
{
    private StatisticsPeriod()
    {
    }

    /// <summary>The current year.</summary>
    public sealed record ThisYear : StatisticsPeriod;

    /// <summary>The whole diary: each month is the sum of that month in all years.</summary>
    public sealed record AllTime : StatisticsPeriod;

    public sealed record CalendarYear(int Year) : StatisticsPeriod;
}

/// <param name="Tags">
/// Only viewings with these tags (see <paramref name="TagMatch"/>), in their normalized form
/// (<see cref="Domain.Tags.TagList"/>). Empty: no restriction.
/// </param>
public sealed record StatisticsFilter(
    StatisticsPeriod Period, IReadOnlyList<string> Tags, TagMatch TagMatch = TagMatch.Any);

public sealed record RatingCount(Rating Rating, int Viewings);

/// <param name="Decade">Its first year, so 1970 is the 1970s.</param>
public sealed record DecadeViewings(int Decade, int Viewings);

/// <param name="FromMinutes">The shortest runtime of the band, included.</param>
/// <param name="ToMinutes">The runtime the next band starts at, excluded. Null in the last, open-ended band.</param>
public sealed record RuntimeViewings(int FromMinutes, int? ToMinutes, int Viewings);

/// <param name="AverageHalfStars">Over the rated viewings of this genre only; null while none of them is rated.</param>
public sealed record GenreStatistics(string Name, int Viewings, decimal? AverageHalfStars);

/// <param name="Tag">In its normalized form, as it is stored.</param>
/// <param name="AverageHalfStars">Over the rated viewings with this tag only; null while none of them is rated.</param>
public sealed record TagStatistics(string Tag, int Viewings, decimal? AverageHalfStars);
