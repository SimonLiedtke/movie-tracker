using System.Net;
using System.Net.Http.Json;
using MovieTracker.Api.Contracts;
using MovieTracker.Api.Tests.Infrastructure;

namespace MovieTracker.Api.Tests;

public sealed class StatisticsTests(ApiFactory factory) : ApiTestBase(factory)
{
    /// <summary>The month the test clock stands in, which the chart ends with.</summary>
    private static readonly DateOnly ThisMonth = new(2026, 11, 1);

    private Task<StatisticsResponse> GetAsync() => GetAsync<StatisticsResponse>("/api/statistics");

    private Task<HttpResponseMessage> LogAsync(
        Guid movieId, string watchedOn, int? rating = null, bool isRewatch = false, bool liked = false,
        string? review = null, string[]? tags = null) =>
        Client.PostAsJsonAsync(
            "/api/diary-entries",
            new { movieId, watchedOn, rating, isRewatch, liked, review, tags },
            Ct);

    [Fact]
    public async Task An_empty_diary_answers_with_zeros_and_every_bar()
    {
        var statistics = await GetAsync();

        Assert.Equal(0, statistics.Totals.Viewings);
        Assert.Null(statistics.Totals.AverageRating);
        Assert.Null(statistics.Totals.FirstViewingOn);
        // The page draws these even with nothing to show.
        Assert.Equal(11, statistics.ViewingsPerMonth.Count);
        Assert.Equal(10, statistics.Ratings.Count);
        Assert.Empty(statistics.Genres);
        Assert.Empty(statistics.Tags);
    }

    [Fact]
    public async Task The_totals_add_up_the_whole_diary()
    {
        var movie = await CreateMovieAsync("Alien", runtimeMinutes: 117);
        var other = await CreateMovieAsync("Heat", releaseDate: "1995-12-15", runtimeMinutes: 170);
        await LogAsync(movie.Id, "2026-10-31", rating: 9, liked: true, review: "Still terrifying.");
        await LogAsync(movie.Id, "2026-11-01", rating: 10, isRewatch: true);
        await LogAsync(other.Id, "2026-02-14");

        var totals = (await GetAsync()).Totals;

        Assert.Equal(3, totals.Viewings);
        Assert.Equal(2, totals.Movies);
        Assert.Equal(1, totals.Rewatches);
        Assert.Equal(1, totals.Liked);
        Assert.Equal(1, totals.Reviews);
        Assert.Equal(117 + 117 + 170, totals.RuntimeMinutes);
        Assert.Equal(3, totals.ViewingsWithKnownRuntime);
        // In half stars, over the two rated viewings.
        Assert.Equal(9.5m, totals.AverageRating);
        Assert.Equal(2, totals.RatedViewings);
        Assert.Equal(new DateOnly(2026, 2, 14), totals.FirstViewingOn);
        Assert.Equal(new DateOnly(2026, 11, 1), totals.LastViewingOn);
    }

    [Fact]
    public async Task A_movie_that_does_not_say_how_long_it_is_cannot_be_added_up()
    {
        var movie = await CreateMovieAsync("Home Video", runtimeMinutes: null);
        await LogAsync(movie.Id, "2026-10-31");

        var totals = (await GetAsync()).Totals;

        Assert.Equal(1, totals.Viewings);
        Assert.Equal(0, totals.RuntimeMinutes);
        // So the page can say the sum is based on none of the viewings rather than claim the diary is 0 minutes long.
        Assert.Equal(0, totals.ViewingsWithKnownRuntime);
    }

    [Fact]
    public async Task Ratings_are_counted_in_half_stars()
    {
        var movie = await CreateMovieAsync();
        await LogAsync(movie.Id, "2026-10-30", rating: 9);
        await LogAsync(movie.Id, "2026-10-31", rating: 9);

        var ratings = (await GetAsync()).Ratings;

        Assert.Equal(Enumerable.Range(1, 10), ratings.Select(rating => rating.Rating));
        Assert.Equal(2, ratings.Single(rating => rating.Rating == 9).Viewings);
        Assert.Equal(0, ratings.Single(rating => rating.Rating == 10).Viewings);
    }

    [Fact]
    public async Task The_chart_goes_from_january_to_the_current_month()
    {
        var movie = await CreateMovieAsync();
        await LogAsync(movie.Id, "2026-11-01");
        await LogAsync(movie.Id, "2026-09-30");

        var months = (await GetAsync()).ViewingsPerMonth;

        Assert.Equal(ThisMonth, months[^1].Month);
        Assert.Equal(new DateOnly(2026, 1, 1), months[0].Month);
        Assert.Equal(1, months[^1].Viewings);
        // October has nothing and says so, instead of being left out.
        Assert.Equal(0, months[^2].Viewings);
        Assert.Equal(1, months[^3].Viewings);
    }

    private Task<List<MonthlyViewingsResponse>> GetMonthsAsync(string query) =>
        GetAsync<List<MonthlyViewingsResponse>>("/api/statistics/viewings-per-month" + query);

    [Fact]
    public async Task The_viewings_per_month_can_be_those_of_a_year_or_of_all_time()
    {
        var movie = await CreateMovieAsync();
        await LogAsync(movie.Id, "2024-12-31");
        await LogAsync(movie.Id, "2025-03-01");
        await LogAsync(movie.Id, "2026-11-01");

        var year = await GetMonthsAsync("?period=2025");
        Assert.Equal(12, year.Count);
        Assert.Equal(new DateOnly(2025, 1, 1), year[0].Month);
        Assert.Equal(1, year[2].Viewings);
        Assert.Equal(1, year.Sum(month => month.Viewings));

        var allTime = await GetMonthsAsync("?period=allTime");
        Assert.Equal(new DateOnly(2024, 12, 1), allTime[0].Month);
        Assert.Equal(ThisMonth, allTime[^1].Month);
        Assert.Equal(3, allTime.Sum(month => month.Viewings));

        // Without a filter they are those of the statistics.
        Assert.Equal((await GetAsync()).ViewingsPerMonth, await GetMonthsAsync(""));
    }

    [Fact]
    public async Task The_viewings_per_month_can_be_those_with_any_or_all_of_several_tags()
    {
        var movie = await CreateMovieAsync();
        await LogAsync(movie.Id, "2026-10-31", tags: ["cinema"]);
        await LogAsync(movie.Id, "2026-10-30", tags: ["cinema", "date night"]);
        await LogAsync(movie.Id, "2026-10-29");

        Assert.Equal(2, (await GetMonthsAsync("?tag=Cinema&tag=date%20night"))[^2].Viewings);
        Assert.Equal(1, (await GetMonthsAsync("?tag=Cinema&tag=date%20night&tagMatch=all"))[^2].Viewings);
    }

    [Theory]
    [InlineData("?period=forever")]
    [InlineData("?period=0000")]
    [InlineData("?period=20255")]
    [InlineData("?tagMatch=some")]
    public async Task An_unknown_filter_of_the_viewings_per_month_is_refused(string query)
    {
        var response = await Client.GetAsync("/api/statistics/viewings-per-month" + query, Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Genres_come_from_the_watched_movies()
    {
        var movie = await CreateMovieAsync(genreIds: [Horror, ScienceFiction]);
        var drama = await CreateMovieAsync("Heat", releaseDate: "1995-12-15", genreIds: [Drama]);
        await LogAsync(movie.Id, "2026-10-31", rating: 9);
        await LogAsync(drama.Id, "2026-10-30", rating: 5);

        var genres = (await GetAsync()).Genres;

        // A viewing counts for each genre of its movie, so two viewings make three genre counts.
        Assert.Equal(3, genres.Sum(genre => genre.Viewings));
        var horror = genres.Single(genre => genre.Name == "Horror");
        Assert.Equal(1, horror.Viewings);
        Assert.Equal(9m, horror.AverageRating);
        Assert.Equal(5m, genres.Single(genre => genre.Name == "Drama").AverageRating);
        Assert.Equal(0, (await GetAsync()).ViewingsWithoutGenre);
    }

    [Fact]
    public async Task A_movie_without_a_genre_is_counted_apart_instead_of_dropped()
    {
        var movie = await CreateMovieAsync("Home Video", genreIds: []);
        await LogAsync(movie.Id, "2026-10-31");

        var statistics = await GetAsync();

        Assert.Empty(statistics.Genres);
        Assert.Equal(1, statistics.ViewingsWithoutGenre);
    }

    [Fact]
    public async Task Decades_come_from_when_the_watched_movies_came_out()
    {
        var alien = await CreateMovieAsync("Alien", releaseDate: "1979-05-25");
        var heat = await CreateMovieAsync("Heat", releaseDate: "1995-12-15");
        await LogAsync(alien.Id, "2026-10-31");
        await LogAsync(heat.Id, "2026-10-30");

        var statistics = await GetAsync();

        // The 1980s are in between and say they are empty.
        Assert.Equal(
            [(1970, 1), (1980, 0), (1990, 1)],
            statistics.Decades.Select(decade => (decade.Decade, decade.Viewings)));
        Assert.Equal(0, statistics.ViewingsWithoutReleaseDate);
    }

    [Fact]
    public async Task A_movie_without_a_release_date_is_counted_apart_instead_of_dropped()
    {
        var movie = await CreateMovieAsync("Home Video", releaseDate: null);
        await LogAsync(movie.Id, "2026-10-31");

        var statistics = await GetAsync();

        // There is no range of decades to draw at all, as opposed to one nothing was watched in.
        Assert.Empty(statistics.Decades);
        Assert.Equal(1, statistics.ViewingsWithoutReleaseDate);
    }

    [Fact]
    public async Task Runtimes_are_counted_in_the_fixed_bands()
    {
        var short_ = await CreateMovieAsync("Short", runtimeMinutes: 89);
        var long_ = await CreateMovieAsync("Heat", releaseDate: "1995-12-15", runtimeMinutes: 170);
        var unknown = await CreateMovieAsync("Home Video", releaseDate: null, runtimeMinutes: null);
        await LogAsync(short_.Id, "2026-10-31");
        await LogAsync(long_.Id, "2026-10-30");
        await LogAsync(unknown.Id, "2026-10-29");

        var runtimes = (await GetAsync()).Runtimes;

        Assert.Equal(
            [(0, 90, 1), (90, 120, 0), (120, 150, 0), (150, (int?)null, 1)],
            runtimes.Select(band => (band.FromMinutes, band.ToMinutes, band.Viewings)));
        // The movie that does not say how long it is, is in no band.
        Assert.Equal(2, runtimes.Sum(band => band.Viewings));
    }

    [Fact]
    public async Task Tags_are_counted_in_the_form_they_are_stored_in()
    {
        var movie = await CreateMovieAsync();
        await LogAsync(movie.Id, "2026-10-31", rating: 10, tags: ["Cinema"]);
        await LogAsync(movie.Id, "2026-10-30", rating: 8, tags: ["cinema", "date night"]);

        var tags = (await GetAsync()).Tags;

        // The tags are normalized when they are saved, so "Cinema" and "cinema" are one tag here.
        var cinema = tags.Single(tag => tag.Tag == "cinema");
        Assert.Equal(2, cinema.Viewings);
        Assert.Equal(9m, cinema.AverageRating);
        Assert.Equal(1, tags.Single(tag => tag.Tag == "date night").Viewings);
    }

    [Fact]
    public async Task Streaks_count_the_days_in_a_row()
    {
        var movie = await CreateMovieAsync();
        // Today is 2026-11-03, so this streak reaches up to today.
        await LogAsync(movie.Id, "2026-11-01");
        await LogAsync(movie.Id, "2026-11-02");
        await LogAsync(movie.Id, "2026-11-03");

        var totals = (await GetAsync()).Totals;

        Assert.Equal(3, totals.LongestStreakDays);
        Assert.Equal(3, totals.CurrentStreakDays);
    }

    [Fact]
    public async Task A_user_only_sees_their_own_diary()
    {
        var movie = await CreateMovieAsync();
        await LogAsync(movie.Id, "2026-10-31", rating: 2);
        // Bob needs a movie of his own: a manually added movie is only visible to the user who added it.
        var bobsMovie = await CreateMovieAsync("Heat", releaseDate: "1995-12-15", client: Bob);
        await Bob.PostAsJsonAsync(
            "/api/diary-entries", new { movieId = bobsMovie.Id, watchedOn = "2026-10-31", rating = 10 }, Ct);

        var mine = await GetAsync();
        var bobs = await ReadAsync<StatisticsResponse>(await Bob.GetAsync("/api/statistics", Ct), HttpStatusCode.OK);

        Assert.Equal(1, mine.Totals.Viewings);
        Assert.Equal(2m, mine.Totals.AverageRating);
        Assert.Equal(1, bobs.Totals.Viewings);
        Assert.Equal(10m, bobs.Totals.AverageRating);
    }
}
