namespace MovieTracker.Api.Contracts;

/// <summary>The totals and all tags are those of the whole diary, everything else those of the filtered viewings.</summary>
/// <param name="AllTags">Every tag of the diary, most used first: what the viewings can be filtered by.</param>
/// <param name="ThisYear">The year that the period <c>thisYear</c> stands for.</param>
/// <param name="ViewingsPerMonth">The twelve months of the period, January first, including the ones without a viewing.</param>
/// <param name="ViewingsPerWeekday">The seven days of the week, Monday first, including the ones without a viewing.</param>
/// <param name="Ratings">How often each rating was given, from half a star to five, lowest first.</param>
/// <param name="Genres">The genres of the watched movies, most watched first. A viewing counts for each genre of
/// its movie, so these add up to more than the viewings.</param>
/// <param name="ViewingsWithoutGenre">Viewings of movies that have no genre, which <paramref name="Genres"/> cannot
/// account for.</param>
/// <param name="Decades">The decades the watched movies came out in, oldest first, from the oldest watched decade
/// to the newest and including the ones in between that nothing was watched from.</param>
/// <param name="ViewingsWithoutReleaseDate">Viewings of movies that do not say when they came out, which
/// <paramref name="Decades"/> cannot account for.</param>
/// <param name="Runtimes">How long the watched movies are, in fixed bands, shortest first. Only the viewings of
/// movies that say how long they are.</param>
/// <param name="ViewingsWithoutRuntime">Viewings of movies that do not say how long they are, which
/// <paramref name="Runtimes"/> cannot account for.</param>
/// <param name="Tags">The tags of the viewings, most used first.</param>
public sealed record StatisticsResponse(
    ViewingTotalsResponse Totals,
    IReadOnlyList<string> AllTags,
    int ThisYear,
    IReadOnlyList<MonthlyViewingsResponse> ViewingsPerMonth,
    IReadOnlyList<WeekdayViewingsResponse> ViewingsPerWeekday,
    IReadOnlyList<RatingCountResponse> Ratings,
    IReadOnlyList<GenreStatisticsResponse> Genres,
    int ViewingsWithoutGenre,
    IReadOnlyList<DecadeViewingsResponse> Decades,
    int ViewingsWithoutReleaseDate,
    IReadOnlyList<RuntimeViewingsResponse> Runtimes,
    int ViewingsWithoutRuntime,
    IReadOnlyList<TagStatisticsResponse> Tags);

/// <summary>The whole diary in numbers, over its whole time, whatever the filters are.</summary>
/// <param name="Viewings">Logged viewings, rewatches included.</param>
/// <param name="Movies">Distinct movies among them: a movie watched three times counts once.</param>
/// <param name="Rewatches">Viewings marked as a rewatch.</param>
/// <param name="Liked">Viewings marked as liked.</param>
/// <param name="Reviews">Viewings that were written about.</param>
/// <param name="RuntimeMinutes">The runtime of the watched movies, added up, over the
/// <paramref name="ViewingsWithKnownRuntime"/> only.</param>
/// <param name="ViewingsWithKnownRuntime">How many viewings <paramref name="RuntimeMinutes"/> is made of. A movie
/// without a runtime cannot contribute, so this says what the sum is based on.</param>
/// <param name="AverageRating">In half stars like every rating of this API, so 7.5 means 3.75 of 5 stars. Over the
/// <paramref name="RatedViewings"/> only; null while nothing is rated.</param>
/// <param name="RatedViewings">How many viewings carry a rating at all.</param>
/// <param name="LongestStreakDays">The most days in a row with at least one viewing, ever.</param>
/// <param name="CurrentStreakDays">The days in a row with a viewing reaching up to today. Yesterday still counts,
/// so a streak is only broken once a whole day passed without a viewing.</param>
/// <param name="FirstViewingOn">The oldest logged viewing; null while there is none.</param>
/// <param name="LastViewingOn">The most recent logged viewing; null while there is none.</param>
public sealed record ViewingTotalsResponse(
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

/// <param name="Year">The year of the month. Null if the viewings are those of this month in all years.</param>
/// <param name="Month">From 1 (January) to 12 (December).</param>
public sealed record MonthlyViewingsResponse(int? Year, int Month, int Viewings);

/// <param name="Weekday">From 1 (Monday) to 7 (Sunday), as in ISO 8601.</param>
public sealed record WeekdayViewingsResponse(int Weekday, int Viewings);

/// <param name="Rating">In half stars: 1 is half a star, 10 is five stars.</param>
public sealed record RatingCountResponse(int Rating, int Viewings);

/// <param name="Decade">Its first year, so 1970 is the 1970s.</param>
public sealed record DecadeViewingsResponse(int Decade, int Viewings);

/// <param name="FromMinutes">The shortest runtime of the band, included.</param>
/// <param name="ToMinutes">The runtime the next band starts at, excluded. Null in the last, open-ended band.</param>
public sealed record RuntimeViewingsResponse(int FromMinutes, int? ToMinutes, int Viewings);

/// <param name="AverageRating">In half stars, over the rated viewings of this genre; null while none is rated.</param>
public sealed record GenreStatisticsResponse(string Name, int Viewings, decimal? AverageRating);

/// <param name="AverageRating">In half stars, over the rated viewings with this tag; null while none is rated.</param>
public sealed record TagStatisticsResponse(string Tag, int Viewings, decimal? AverageRating);
