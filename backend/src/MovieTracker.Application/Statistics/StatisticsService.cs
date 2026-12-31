using MovieTracker.Domain.Diary;

namespace MovieTracker.Application.Statistics;

/// <summary>
/// Counts a user's own diary into the numbers of the statistics page. It only reads, so there is nothing to save.
/// </summary>
public sealed class StatisticsService(IStatisticsRepository statistics, TimeProvider timeProvider)
{
    /// <summary>
    /// The runtime bands of <see cref="StatisticsView.Runtimes"/>: from (included) and to (excluded), so a movie of
    /// exactly two hours is in the band that starts at 120. The last one is open-ended.
    /// </summary>
    private static readonly (int From, int? To)[] RuntimeBands = [(0, 90), (90, 120), (120, 150), (150, null)];

    public async Task<StatisticsView> GetAsync(
        Guid userId, StatisticsFilter filter, CancellationToken cancellationToken)
    {
        var diary = await statistics.ListViewingsAsync(userId, cancellationToken);
        var today = DateOnly.FromDateTime(timeProvider.GetUtcNow().UtcDateTime);
        int? year = filter.Period switch
        {
            StatisticsPeriod.AllTime => null,
            StatisticsPeriod.CalendarYear(var calendarYear) => calendarYear,
            _ => today.Year,
        };
        var viewings = diary
            .Where(viewing => (year is null || viewing.WatchedOn.Year == year) && HasTags(viewing, filter))
            .ToList();

        return new StatisticsView(
            Totals(diary, today),
            PerTag(diary).Select(tag => tag.Tag).ToList(),
            today.Year,
            PerMonth(viewings, year),
            PerWeekday(viewings),
            PerRating(viewings),
            PerGenre(viewings),
            viewings.Count(viewing => viewing.GenreNames.Count == 0),
            PerDecade(viewings),
            viewings.Count(viewing => viewing.ReleaseYear is null),
            PerRuntime(viewings),
            viewings.Count(viewing => viewing.RuntimeMinutes is null),
            PerTag(viewings));
    }

    private static bool HasTags(ViewingFact viewing, StatisticsFilter filter) =>
        filter.Tags.Count == 0
        || (filter.TagMatch == TagMatch.All
            ? filter.Tags.All(viewing.Tags.Contains)
            : filter.Tags.Any(viewing.Tags.Contains));

    private static ViewingTotals Totals(IReadOnlyList<ViewingFact> viewings, DateOnly today)
    {
        var (longest, current) = Streaks(viewings, today);
        var withRuntime = viewings.Where(viewing => viewing.RuntimeMinutes is not null).ToList();

        return new ViewingTotals(
            viewings.Count,
            viewings.Select(viewing => viewing.MovieId).Distinct().Count(),
            viewings.Count(viewing => viewing.IsRewatch),
            viewings.Count(viewing => viewing.Liked),
            viewings.Count(viewing => viewing.HasReview),
            withRuntime.Sum(viewing => viewing.RuntimeMinutes!.Value),
            withRuntime.Count,
            AverageHalfStars(viewings),
            viewings.Count(viewing => viewing.Rating is not null),
            longest,
            current,
            viewings.Count == 0 ? null : viewings.Min(viewing => viewing.WatchedOn),
            viewings.Count == 0 ? null : viewings.Max(viewing => viewing.WatchedOn));
    }

    /// <summary>January to December, including the months nothing was watched in: a gap is part of the picture.</summary>
    /// <param name="year">The year the viewings are of. Null: each month is the sum of that month in all years.</param>
    private static IReadOnlyList<MonthlyViewings> PerMonth(IReadOnlyList<ViewingFact> viewings, int? year)
    {
        var counts = viewings
            .GroupBy(viewing => viewing.WatchedOn.Month)
            .ToDictionary(group => group.Key, group => group.Count());

        return Enumerable
            .Range(1, 12)
            .Select(month => new MonthlyViewings(year, month, counts.GetValueOrDefault(month)))
            .ToList();
    }

    /// <summary>Monday to Sunday, including the days nothing was ever watched on.</summary>
    private static IReadOnlyList<WeekdayViewings> PerWeekday(IReadOnlyList<ViewingFact> viewings)
    {
        var counts = viewings
            .GroupBy(viewing => IsoWeekday(viewing.WatchedOn))
            .ToDictionary(group => group.Key, group => group.Count());

        return Enumerable
            .Range(1, 7)
            .Select(weekday => new WeekdayViewings(weekday, counts.GetValueOrDefault(weekday)))
            .ToList();
    }

    /// <summary>From 1 (Monday) to 7 (Sunday). .NET starts the week with Sunday, as 0.</summary>
    private static int IsoWeekday(DateOnly date) => date.DayOfWeek == DayOfWeek.Sunday ? 7 : (int)date.DayOfWeek;

    /// <summary>Every rating, including the ones never given: an empty bar is what makes the shape readable.</summary>
    private static IReadOnlyList<RatingCount> PerRating(IReadOnlyList<ViewingFact> viewings)
    {
        var counts = viewings
            .Where(viewing => viewing.Rating is { } rating)
            .GroupBy(viewing => viewing.Rating!.Value.HalfStars)
            .ToDictionary(group => group.Key, group => group.Count());

        return Enumerable
            .Range(Rating.MinHalfStars, Rating.MaxHalfStars - Rating.MinHalfStars + 1)
            .Select(halfStars => new RatingCount(new Rating(halfStars), counts.GetValueOrDefault(halfStars)))
            .ToList();
    }

    /// <summary>
    /// The decades from the oldest watched one to the newest, including the ones in between that nothing was
    /// watched from: a decade the user skipped is part of the picture, one they never reached is not.
    /// </summary>
    private static IReadOnlyList<DecadeViewings> PerDecade(IReadOnlyList<ViewingFact> viewings)
    {
        var counts = viewings
            .Where(viewing => viewing.ReleaseYear is not null)
            .GroupBy(viewing => viewing.ReleaseYear!.Value / 10 * 10)
            .ToDictionary(group => group.Key, group => group.Count());

        if (counts.Count == 0)
        {
            return [];
        }

        var oldest = counts.Keys.Min();
        var newest = counts.Keys.Max();
        return Enumerable
            .Range(0, (newest - oldest) / 10 + 1)
            .Select(step => oldest + (step * 10))
            .Select(decade => new DecadeViewings(decade, counts.GetValueOrDefault(decade)))
            .ToList();
    }

    /// <summary>
    /// The fixed bands, including the empty ones. Only movies that say how long they are can be put in one.
    /// </summary>
    private static IReadOnlyList<RuntimeViewings> PerRuntime(IReadOnlyList<ViewingFact> viewings) =>
        RuntimeBands
            .Select(band => new RuntimeViewings(
                band.From,
                band.To,
                viewings.Count(viewing =>
                    viewing.RuntimeMinutes is { } runtime && runtime >= band.From && (band.To is not { } to || runtime < to))))
            .ToList();

    /// <summary>A viewing counts for each genre of its movie, so the counts add up to more than the viewings.</summary>
    private static IReadOnlyList<GenreStatistics> PerGenre(IReadOnlyList<ViewingFact> viewings) =>
        viewings
            .SelectMany(viewing => viewing.GenreNames.Select(name => (Name: name, Viewing: viewing)))
            .GroupBy(pair => pair.Name)
            .Select(group => new GenreStatistics(
                group.Key, group.Count(), AverageHalfStars(group.Select(pair => pair.Viewing))))
            .OrderByDescending(genre => genre.Viewings)
            .ThenBy(genre => genre.Name, StringComparer.Ordinal)
            .ToList();

    /// <summary>Like <see cref="PerGenre"/>: every tag, however many there are. The page decides how many it shows at first.</summary>
    private static IReadOnlyList<TagStatistics> PerTag(IReadOnlyList<ViewingFact> viewings) =>
        viewings
            .SelectMany(viewing => viewing.Tags.Select(tag => (Tag: tag, Viewing: viewing)))
            .GroupBy(pair => pair.Tag)
            .Select(group => new TagStatistics(
                group.Key, group.Count(), AverageHalfStars(group.Select(pair => pair.Viewing))))
            .OrderByDescending(tag => tag.Viewings)
            .ThenBy(tag => tag.Tag, StringComparer.Ordinal)
            .ToList();

    /// <summary>In half stars, over the rated viewings only. Null if none of them is rated.</summary>
    private static decimal? AverageHalfStars(IEnumerable<ViewingFact> viewings)
    {
        var ratings = viewings
            .Where(viewing => viewing.Rating is not null)
            .Select(viewing => viewing.Rating!.Value.HalfStars)
            .ToList();

        return ratings.Count == 0 ? null : Math.Round(ratings.Sum() / (decimal)ratings.Count, 2);
    }

    /// <summary>
    /// The longest run of days with a viewing, and the run reaching up to today. A day counts once, however much
    /// was watched on it.
    /// </summary>
    private static (int Longest, int Current) Streaks(IReadOnlyList<ViewingFact> viewings, DateOnly today)
    {
        var days = viewings.Select(viewing => viewing.WatchedOn).Distinct().Order().ToList();
        if (days.Count == 0)
        {
            return (0, 0);
        }

        var longest = 1;
        var run = 1;
        for (var day = 1; day < days.Count; day++)
        {
            run = days[day] == days[day - 1].AddDays(1) ? run + 1 : 1;
            longest = Math.Max(longest, run);
        }

        // The run at the end is only still going while it reaches today or yesterday: a streak should not look
        // broken every morning until something is logged, but a whole day without one does break it.
        var isLive = days[^1] == today || days[^1] == today.AddDays(-1);
        return (longest, isLive ? run : 0);
    }
}
