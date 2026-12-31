using MovieTracker.Application.Statistics;
using MovieTracker.Application.Tests.Fakes;
using MovieTracker.Domain.Diary;

namespace MovieTracker.Application.Tests;

public sealed class StatisticsServiceTests
{
    /// <summary>A Thursday, so that a streak over a weekend is nothing special.</summary>
    private static readonly DateTimeOffset Now = new(2026, 11, 12, 9, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly Today = new(2026, 11, 12);
    private static readonly Guid Alice = Guid.NewGuid();
    private static readonly Guid Bob = Guid.NewGuid();

    private readonly FakeStatisticsRepository _viewings = new();
    private readonly StatisticsService _service;

    public StatisticsServiceTests() => _service = new StatisticsService(_viewings, new TestClock(Now));

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static ViewingFact Viewing(
        DateOnly? watchedOn = null,
        int? rating = null,
        bool isRewatch = false,
        bool liked = false,
        bool hasReview = false,
        int? runtimeMinutes = null,
        int? releaseYear = null,
        string[]? genres = null,
        string[]? tags = null,
        Guid? movieId = null) =>
        new(
            movieId ?? Guid.NewGuid(),
            watchedOn ?? Today,
            rating is { } halfStars ? new Rating(halfStars) : null,
            isRewatch,
            liked,
            hasReview,
            runtimeMinutes,
            releaseYear,
            genres ?? [],
            tags ?? []);

    private Task<StatisticsView> GetAsync(params ViewingFact[] viewings)
    {
        _viewings.Add(Alice, viewings);
        return _service.GetAsync(Alice, Ct);
    }

    [Fact]
    public async Task An_empty_diary_is_all_zeros_and_still_has_every_bar()
    {
        var statistics = await GetAsync();

        Assert.Equal(0, statistics.Totals.Viewings);
        Assert.Null(statistics.Totals.AverageHalfStars);
        Assert.Null(statistics.Totals.FirstViewingOn);
        Assert.Null(statistics.Totals.LastViewingOn);
        // The page draws these, so they are there even with nothing to show.
        Assert.Equal(11, statistics.ViewingsPerMonth.Count);
        Assert.All(statistics.ViewingsPerMonth, month => Assert.Equal(0, month.Viewings));
        Assert.Equal(10, statistics.Ratings.Count);
        Assert.All(statistics.Ratings, rating => Assert.Equal(0, rating.Viewings));
        Assert.Empty(statistics.Genres);
        Assert.Empty(statistics.Tags);
    }

    [Fact]
    public async Task The_totals_count_the_viewings_and_what_was_marked_on_them()
    {
        var alien = Guid.NewGuid();

        var statistics = await GetAsync(
            Viewing(movieId: alien, liked: true, hasReview: true),
            Viewing(movieId: alien, isRewatch: true, liked: true),
            Viewing(watchedOn: new DateOnly(2026, 1, 2)));

        var totals = statistics.Totals;
        // The same movie twice is two viewings of one movie.
        Assert.Equal((3, 2, 1, 2, 1), (totals.Viewings, totals.Movies, totals.Rewatches, totals.Liked, totals.Reviews));
        Assert.Equal(new DateOnly(2026, 1, 2), totals.FirstViewingOn);
        Assert.Equal(Today, totals.LastViewingOn);
    }

    [Fact]
    public async Task The_runtime_is_added_up_over_the_movies_that_say_one()
    {
        var statistics = await GetAsync(
            Viewing(runtimeMinutes: 117),
            Viewing(runtimeMinutes: 90),
            // A manually added movie that does not say how long it is cannot contribute.
            Viewing(runtimeMinutes: null));

        Assert.Equal(207, statistics.Totals.RuntimeMinutes);
        // So the page can say what the sum is based on instead of passing it off as all of it.
        Assert.Equal(2, statistics.Totals.ViewingsWithKnownRuntime);
        Assert.Equal(3, statistics.Totals.Viewings);
    }

    [Fact]
    public async Task The_average_rating_is_over_the_rated_viewings_only()
    {
        var statistics = await GetAsync(Viewing(rating: 10), Viewing(rating: 7), Viewing(rating: null));

        // In half stars, like every rating: 8.5 of 10 is 4.25 of 5 stars.
        Assert.Equal(8.5m, statistics.Totals.AverageHalfStars);
        Assert.Equal(2, statistics.Totals.RatedViewings);
    }

    [Fact]
    public async Task An_average_is_rounded_rather_than_endless()
    {
        var statistics = await GetAsync(Viewing(rating: 10), Viewing(rating: 7), Viewing(rating: 8));

        Assert.Equal(8.33m, statistics.Totals.AverageHalfStars);
    }

    [Fact]
    public async Task Every_rating_has_a_bar_and_the_given_ones_are_counted()
    {
        var statistics = await GetAsync(
            Viewing(rating: 8), Viewing(rating: 8), Viewing(rating: 1), Viewing(rating: null));

        Assert.Equal(
            Enumerable.Range(1, 10).Select(halfStars => new Rating(halfStars)),
            statistics.Ratings.Select(rating => rating.Rating));
        Assert.Equal(2, statistics.Ratings.Single(rating => rating.Rating.HalfStars == 8).Viewings);
        Assert.Equal(1, statistics.Ratings.Single(rating => rating.Rating.HalfStars == 1).Viewings);
        Assert.Equal(0, statistics.Ratings.Single(rating => rating.Rating.HalfStars == 5).Viewings);
    }

    [Fact]
    public async Task The_months_are_those_of_this_year_in_order_with_their_gaps()
    {
        var statistics = await GetAsync(
            Viewing(watchedOn: Today),
            Viewing(watchedOn: new DateOnly(2026, 11, 1)),
            Viewing(watchedOn: new DateOnly(2026, 9, 30)),
            Viewing(watchedOn: new DateOnly(2025, 12, 31)));

        Assert.Equal(3, statistics.ViewingsPerMonth.Sum(month => month.Viewings));
        Assert.Equal(new DateOnly(2026, 1, 1), statistics.ViewingsPerMonth[0].Month);
        Assert.Equal(new DateOnly(2026, 11, 1), statistics.ViewingsPerMonth[^1].Month);
        Assert.Equal(2, statistics.ViewingsPerMonth[^1].Viewings);
        // October is empty, and says so rather than being left out: a gap is part of the picture.
        Assert.Equal(new DateOnly(2026, 10, 1), statistics.ViewingsPerMonth[^2].Month);
        Assert.Equal(0, statistics.ViewingsPerMonth[^2].Viewings);
        Assert.Equal(1, statistics.ViewingsPerMonth[^3].Viewings);
    }

    private Task<IReadOnlyList<MonthlyViewings>> GetMonthsAsync(
        MonthsPeriod period, string[]? tags = null, TagMatch tagMatch = TagMatch.Any) =>
        _service.GetViewingsPerMonthAsync(Alice, new MonthlyViewingsFilter(period, tags ?? [], tagMatch), Ct);

    [Fact]
    public async Task A_past_year_has_its_twelve_months_and_only_its_own_viewings()
    {
        _viewings.Add(
            Alice,
            Viewing(watchedOn: new DateOnly(2024, 12, 31)),
            Viewing(watchedOn: new DateOnly(2025, 1, 1)),
            Viewing(watchedOn: new DateOnly(2025, 12, 31)),
            Viewing(watchedOn: new DateOnly(2026, 1, 1)));

        var months = await GetMonthsAsync(new MonthsPeriod.CalendarYear(2025));

        Assert.Equal(
            Enumerable.Range(1, 12).Select(month => new DateOnly(2025, month, 1)), months.Select(month => month.Month));
        Assert.Equal([1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 1], months.Select(month => month.Viewings));
    }

    [Fact]
    public async Task The_current_year_ends_with_the_current_month()
    {
        var months = await GetMonthsAsync(new MonthsPeriod.CalendarYear(2026));

        Assert.Equal(new DateOnly(2026, 1, 1), months[0].Month);
        Assert.Equal(new DateOnly(2026, 11, 1), months[^1].Month);
        Assert.Empty(await GetMonthsAsync(new MonthsPeriod.CalendarYear(2027)));
    }

    [Fact]
    public async Task All_time_goes_from_the_first_viewing_to_the_current_month()
    {
        _viewings.Add(
            Alice, Viewing(watchedOn: new DateOnly(2024, 10, 5)), Viewing(watchedOn: new DateOnly(2026, 2, 1), tags: ["cinema"]));
        _viewings.Add(Bob, Viewing(watchedOn: new DateOnly(2010, 1, 1)));

        var months = await GetMonthsAsync(new MonthsPeriod.AllTime());
        Assert.Equal(new DateOnly(2024, 10, 1), months[0].Month);
        Assert.Equal(new DateOnly(2026, 11, 1), months[^1].Month);
        Assert.Equal(26, months.Count);
        Assert.Equal(2, months.Sum(month => month.Viewings));

        // The tags decide what is counted, not which months there are.
        var tagged = await GetMonthsAsync(new MonthsPeriod.AllTime(), ["cinema"]);
        Assert.Equal(26, tagged.Count);
        Assert.Equal(1, tagged.Sum(month => month.Viewings));
    }

    [Fact]
    public async Task All_time_of_an_empty_diary_is_the_current_month() =>
        Assert.Equal(
            [new MonthlyViewings(new DateOnly(2026, 11, 1), 0)], await GetMonthsAsync(new MonthsPeriod.AllTime()));

    [Fact]
    public async Task Several_tags_count_the_viewings_with_any_or_all_of_them_once()
    {
        _viewings.Add(
            Alice,
            Viewing(tags: ["cinema", "date night"]),
            Viewing(tags: ["cinema"]),
            Viewing(tags: ["home"]),
            Viewing());
        var period = new MonthsPeriod.ThisYear();

        Assert.Equal(4, (await GetMonthsAsync(period))[^1].Viewings);
        Assert.Equal(2, (await GetMonthsAsync(period, ["cinema", "date night"]))[^1].Viewings);
        Assert.Equal(1, (await GetMonthsAsync(period, ["cinema", "date night"], TagMatch.All))[^1].Viewings);
        Assert.Equal(11, (await GetMonthsAsync(period, ["unknown"])).Count);
    }

    [Fact]
    public async Task A_viewing_older_than_the_chart_still_counts_in_the_totals()
    {
        var statistics = await GetAsync(Viewing(watchedOn: new DateOnly(2019, 5, 4), rating: 10));

        Assert.All(statistics.ViewingsPerMonth, month => Assert.Equal(0, month.Viewings));
        Assert.Equal(1, statistics.Totals.Viewings);
        Assert.Equal(new DateOnly(2019, 5, 4), statistics.Totals.FirstViewingOn);
    }

    [Fact]
    public async Task Genres_are_counted_per_genre_with_their_own_average()
    {
        var statistics = await GetAsync(
            Viewing(genres: ["Horror", "Science Fiction"], rating: 9),
            Viewing(genres: ["Horror"], rating: 7),
            Viewing(genres: ["Horror"], rating: null),
            Viewing(genres: ["Comedy"], rating: 4));

        Assert.Equal(["Horror", "Comedy", "Science Fiction"], statistics.Genres.Select(genre => genre.Name));
        var horror = statistics.Genres[0];
        // A viewing counts for each of its movie's genres, and the average skips the unrated one.
        Assert.Equal(3, horror.Viewings);
        Assert.Equal(8m, horror.AverageHalfStars);
        Assert.Equal(9m, statistics.Genres.Single(genre => genre.Name == "Science Fiction").AverageHalfStars);
    }

    [Fact]
    public async Task Movies_without_a_genre_are_counted_instead_of_dropped()
    {
        var statistics = await GetAsync(Viewing(genres: ["Horror"]), Viewing(), Viewing());

        Assert.Equal(2, statistics.ViewingsWithoutGenre);
        Assert.Equal("Horror", Assert.Single(statistics.Genres).Name);
    }

    [Fact]
    public async Task A_genre_without_a_single_rating_has_no_average_rather_than_a_zero()
    {
        var statistics = await GetAsync(Viewing(genres: ["Horror"], rating: null));

        Assert.Null(Assert.Single(statistics.Genres).AverageHalfStars);
    }

    [Fact]
    public async Task Decades_run_from_the_oldest_watched_one_to_the_newest()
    {
        var statistics = await GetAsync(
            Viewing(releaseYear: 1979),
            Viewing(releaseYear: 1986),
            Viewing(releaseYear: 2026));

        // The 1990s, 2000s and 2010s are empty, and say so: a decade the user skipped is part of the picture.
        Assert.Equal(
            [(1970, 1), (1980, 1), (1990, 0), (2000, 0), (2010, 0), (2020, 1)],
            statistics.Decades.Select(decade => (decade.Decade, decade.Viewings)));
    }

    [Fact]
    public async Task A_year_counts_for_the_decade_it_starts()
    {
        var statistics = await GetAsync(Viewing(releaseYear: 1980), Viewing(releaseYear: 1989));

        // 1980 and 1989 are both the 1980s; 1990 would not be.
        Assert.Equal(2, Assert.Single(statistics.Decades).Viewings);
        Assert.Equal(1980, statistics.Decades[0].Decade);
    }

    [Fact]
    public async Task Movies_that_do_not_say_when_they_came_out_are_counted_instead_of_dropped()
    {
        var statistics = await GetAsync(Viewing(releaseYear: 1979), Viewing(), Viewing());

        Assert.Equal(2, statistics.ViewingsWithoutReleaseDate);
        Assert.Equal(1, Assert.Single(statistics.Decades).Viewings);
    }

    [Fact]
    public async Task A_diary_without_a_single_release_date_has_no_decades_at_all()
    {
        var statistics = await GetAsync(Viewing(), Viewing());

        // There is no range to draw, as opposed to a range in which nothing was watched.
        Assert.Empty(statistics.Decades);
        Assert.Equal(2, statistics.ViewingsWithoutReleaseDate);
    }

    [Fact]
    public async Task Runtimes_are_counted_in_the_fixed_bands_including_the_empty_ones()
    {
        var statistics = await GetAsync(
            Viewing(runtimeMinutes: 89),
            Viewing(runtimeMinutes: 117),
            Viewing(runtimeMinutes: 170),
            // Says nothing about its runtime, so it is in no band at all.
            Viewing(runtimeMinutes: null));

        Assert.Equal(
            [(0, 90, 1), (90, 120, 1), (120, 150, 0), (150, (int?)null, 1)],
            statistics.Runtimes.Select(band => (band.FromMinutes, band.ToMinutes, band.Viewings)));
    }

    [Theory]
    [InlineData(90, 90)]
    [InlineData(119, 90)]
    [InlineData(120, 120)]
    [InlineData(150, 150)]
    public async Task A_runtime_belongs_to_the_band_it_starts(int runtime, int expectedBand)
    {
        // The upper end of a band is the lower end of the next, so exactly two hours is a "120 to 150" movie.
        var statistics = await GetAsync(Viewing(runtimeMinutes: runtime));

        var band = Assert.Single(statistics.Runtimes, band => band.Viewings == 1);
        Assert.Equal(expectedBand, band.FromMinutes);
    }

    [Fact]
    public async Task Tags_are_counted_with_their_own_average()
    {
        var statistics = await GetAsync(
            Viewing(tags: ["cinema"], rating: 10),
            Viewing(tags: ["cinema", "date night"], rating: 9),
            Viewing(tags: ["home"], rating: 4));

        Assert.Equal(["cinema", "date night", "home"], statistics.Tags.Select(tag => tag.Tag));
        Assert.Equal(2, statistics.Tags[0].Viewings);
        Assert.Equal(9.5m, statistics.Tags[0].AverageHalfStars);
        Assert.Equal(4m, statistics.Tags.Single(tag => tag.Tag == "home").AverageHalfStars);
    }

    [Fact]
    public async Task Every_tag_is_listed_the_most_used_first_and_equally_used_ones_alphabetically()
    {
        // A tag that was used only once must not be missing: the user would think that it was not saved.
        var viewings = Enumerable
            .Range(1, 15)
            .SelectMany(number => Enumerable.Repeat(Viewing(tags: [$"tag-{number:00}"]), number))
            .Append(Viewing(tags: ["another"]))
            .ToArray();

        var statistics = await GetAsync(viewings);

        Assert.Equal(16, statistics.Tags.Count);
        Assert.Equal("tag-15", statistics.Tags[0].Tag);
        Assert.Equal(["another", "tag-01"], statistics.Tags.TakeLast(2).Select(tag => tag.Tag));
    }

    [Fact]
    public async Task The_longest_streak_is_the_longest_run_of_days()
    {
        var statistics = await GetAsync(
            Viewing(watchedOn: new DateOnly(2026, 3, 1)),
            Viewing(watchedOn: new DateOnly(2026, 3, 2)),
            // Twice on one day is still one day of the streak.
            Viewing(watchedOn: new DateOnly(2026, 3, 2)),
            Viewing(watchedOn: new DateOnly(2026, 3, 3)),
            Viewing(watchedOn: new DateOnly(2026, 3, 5)));

        Assert.Equal(3, statistics.Totals.LongestStreakDays);
    }

    [Theory]
    [InlineData(0, 2)]
    [InlineData(1, 2)]
    [InlineData(2, 0)]
    public async Task A_streak_counts_as_current_until_a_whole_day_passed_without_a_viewing(
        int daysSinceLastViewing, int expected)
    {
        var last = Today.AddDays(-daysSinceLastViewing);

        var statistics = await GetAsync(Viewing(watchedOn: last.AddDays(-1)), Viewing(watchedOn: last));

        Assert.Equal(expected, statistics.Totals.CurrentStreakDays);
        Assert.Equal(2, statistics.Totals.LongestStreakDays);
    }

    [Fact]
    public async Task A_user_only_counts_their_own_viewings()
    {
        _viewings.Add(Bob, Viewing(rating: 10), Viewing(rating: 10));

        var statistics = await GetAsync(Viewing(rating: 2));

        Assert.Equal(1, statistics.Totals.Viewings);
        Assert.Equal(2m, statistics.Totals.AverageHalfStars);
    }
}
