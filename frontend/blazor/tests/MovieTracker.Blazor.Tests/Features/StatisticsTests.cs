using System.Net;
using AngleSharp.Dom;
using MovieTracker.Blazor.Tests.Support;
using StatisticsData = MovieTracker.Blazor.Core.Api.Statistics;

namespace MovieTracker.Blazor.Tests.Features;

public class StatisticsTests : AppTest
{
    private static IReadOnlyList<MonthlyViewings> Months(params int[] viewings) => MonthsOf(2026, viewings);

    private static IReadOnlyList<MonthlyViewings> MonthsOf(int? year, params int[] viewings) =>
        viewings.Select((count, index) => new MonthlyViewings(year, index + 1, count)).ToList();

    private static IReadOnlyList<WeekdayViewings> Weekdays(params int[] viewings) =>
        viewings.Select((count, index) => new WeekdayViewings(index + 1, count)).ToList();

    /// <summary>Every rating from half a star to five, so the chart always has its ten bars.</summary>
    private static IReadOnlyList<RatingCount> Ratings(params (int Rating, int Viewings)[] given) =>
        Enumerable
            .Range(1, 10)
            .Select(rating => new RatingCount(
                rating, given.FirstOrDefault(entry => entry.Rating == rating).Viewings))
            .ToList();

    private static ViewingTotals Totals(
        int viewings = 12, decimal? averageRating = 7, int ratedViewings = 12, int viewingsWithKnownRuntime = 12) =>
        new(
            viewings,
            Movies: 10,
            Rewatches: 2,
            Liked: 5,
            Reviews: 3,
            RuntimeMinutes: 1380,
            viewingsWithKnownRuntime,
            averageRating,
            ratedViewings,
            LongestStreakDays: 4,
            CurrentStreakDays: 2,
            FirstViewingOn: new DateOnly(2026, 1, 4),
            LastViewingOn: new DateOnly(2026, 11, 12));

    private static StatisticsData Statistics(
        ViewingTotals? totals = null, int withoutGenre = 0, int withoutReleaseDate = 0, int withoutRuntime = 0) =>
        new(
            totals ?? Totals(),
            ["cinema", "home"],
            2026,
            Months(1, 0, 3, 2, 0, 0, 1, 1, 0, 2, 2, 0),
            Weekdays(1, 0, 1, 0, 3, 5, 2),
            Ratings((7, 6), (8, 4), (10, 2)),
            [new GenreStatistics("Horror", 7, 8), new GenreStatistics("Comedy", 3, null)],
            withoutGenre,
            [new DecadeViewings(1970, 1), new DecadeViewings(1980, 0), new DecadeViewings(1990, 4)],
            withoutReleaseDate,
            [
                new RuntimeViewings(0, 90, 2),
                new RuntimeViewings(90, 120, 5),
                new RuntimeViewings(120, 150, 0),
                new RuntimeViewings(150, null, 1),
            ],
            withoutRuntime,
            [new TagStatistics("cinema", 4, 9)]);

    private async Task<IRenderedComponent<App>> OpenAsync(StatisticsData statistics, string url = "/statistics")
    {
        Backend.Get("/api/statistics", statistics);
        await SignInAsync();
        var app = Open(url);
        app.WaitForAssertion(() => Assert.NotEmpty(app.FindAll("main .level, main .notification")));
        return app;
    }

    private static IElement Find(IRenderedComponent<App> app, string test) =>
        app.Find($"[data-test=\"{test}\"]");

    private static IReadOnlyList<(string? Value, string? Max)> Bars(IRenderedComponent<App> app, string test) =>
        Find(app, test)
            .QuerySelectorAll("progress")
            .Select(bar => (bar.GetAttribute("value"), bar.GetAttribute("max")))
            .ToList();

    [Fact]
    public async Task Shows_the_totals_with_the_hours_in_whole_hours_and_the_rating_in_stars()
    {
        var app = await OpenAsync(Statistics());

        Assert.Equal("12", Find(app, "viewings").Text());
        Assert.Equal("23", Find(app, "hours").Text());
        // The API counts in half stars, the page shows stars.
        Assert.Equal("3.5", Find(app, "average").Text());
        Assert.Equal("2", Find(app, "streak").Text());
        Assert.Contains("2 rewatches", app.Find("main").Text());
        Assert.Contains("longest streak 4 days", app.Find("main").Text());
    }

    [Fact]
    public async Task Says_what_a_number_is_based_on_when_it_cannot_cover_every_viewing()
    {
        var app = await OpenAsync(Statistics(Totals(ratedViewings: 8, viewingsWithKnownRuntime: 9)));

        var footnotes = Find(app, "footnotes").Text();
        Assert.Contains("average over 8 rated", footnotes);
        Assert.Contains("hours over 9 of 12 viewings", footnotes);
    }

    [Fact]
    public async Task Draws_every_month_and_every_rating_scaled_to_the_busiest_one()
    {
        var app = await OpenAsync(Statistics());

        var months = Bars(app, "months");
        Assert.Equal(12, months.Count);
        // Scaled against the busiest month, so the tallest bar fills its track.
        Assert.Equal(("3", "3"), months[2]);
        Assert.Equal(("0", "3"), months[1]);
        Assert.Equal(10, Bars(app, "ratings").Count);
        Assert.Contains("March 2026", Find(app, "months").Text());
    }

    [Fact]
    public async Task Draws_the_weekdays_from_monday_to_sunday_scaled_to_the_busiest_one()
    {
        var app = await OpenAsync(Statistics());

        Assert.Equal(
            [("1", "5"), ("0", "5"), ("1", "5"), ("0", "5"), ("3", "5"), ("5", "5"), ("2", "5")],
            Bars(app, "weekdays"));
        Assert.Equal(
            ["Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday", "Sunday"],
            Find(app, "weekdays").QuerySelectorAll("span:first-child").Select(label => label.Text()));
    }

    private const string StatisticsPath = "/api/statistics";

    private static StatisticsData WithMonths(IReadOnlyList<MonthlyViewings> months) =>
        Statistics() with { AllTags = ["cinema", "horror"], ViewingsPerMonth = months };

    private static IElement TagButton(IRenderedComponent<App> app, string label) =>
        app.FindAll("[aria-labelledby=tag-filter-label] button, [aria-labelledby=tag-match-label] button")
            .Single(button => button.Text() == label);

    private void AssertMonths(IRenderedComponent<App> app, string query, params (string?, string?)[] bars) =>
        app.WaitForAssertion(() =>
        {
            Assert.Equal(query, Backend.Last(HttpMethod.Get, StatisticsPath).Query);
            Assert.Equal(bars, Bars(app, "months"));
        });

    /// <summary>Opens the page with a backend whose answer depends on the filters.</summary>
    private async Task<IRenderedComponent<App>> OpenAsync(Func<string, StatisticsData> respond, string url = "/statistics")
    {
        Backend.On(HttpMethod.Get, StatisticsPath, request => FakeBackend.JsonResponse(respond(request.Query)));
        await SignInAsync();
        var app = Open(url);
        app.WaitForAssertion(() => Assert.NotEmpty(app.FindAll("main .level")));
        return app;
    }

    [Fact]
    public async Task Shows_the_statistics_of_a_year_or_of_all_time()
    {
        var totals = Totals() with { FirstViewingOn = new DateOnly(2024, 5, 1) };
        var app = await OpenAsync(query => Statistics(totals) with
        {
            ViewingsPerMonth = query switch
            {
                "?period=2025" => MonthsOf(2025, 4, 2),
                "?period=allTime" => MonthsOf(null, 5),
                _ => Months(1, 2, 3),
            },
        });
        string[] options = ["This year", "All time", "2025", "2024"];
        Assert.Equal(options, app.FindAll("#period option").Select(option => option.Text()));

        app.Find("#period").Change("2025");
        AssertMonths(app, "?period=2025", ("4", "4"), ("2", "4"));
        Assert.Equal("/statistics?period=2025", CurrentUrl);
        Assert.Equal(options, app.FindAll("#period option").Select(option => option.Text()));

        app.Find("#period").Change("allTime");
        AssertMonths(app, "?period=allTime", ("5", "5"));
        // The month of all years, so it says none.
        Assert.Equal("January", Find(app, "months").QuerySelector("span")!.Text());

        app.Find("#period").Change("");
        AssertMonths(app, "", ("1", "3"), ("2", "3"), ("3", "3"));
        Assert.Equal("/statistics", CurrentUrl);
    }

    [Fact]
    public async Task Counts_the_viewings_with_any_or_all_of_several_tags()
    {
        var app = await OpenAsync(query => WithMonths(query.Contains("tagMatch=all") ? Months(1) : Months(3)));

        TagButton(app, "horror").Click();
        AssertMonths(app, "?tag=horror", ("3", "3"));
        TagButton(app, "cinema").Click();
        AssertMonths(app, "?tag=cinema&tag=horror", ("3", "3"));
        Assert.Equal("true", TagButton(app, "cinema").GetAttribute("aria-pressed"));
        TagButton(app, "All of them").Click();
        AssertMonths(app, "?tag=cinema&tag=horror&tagMatch=all", ("1", "1"));

        Assert.Equal("/statistics?tag=cinema&tag=horror&tagMatch=all", CurrentUrl);
        // The totals are those of the whole diary.
        Assert.Equal("12", Find(app, "viewings").Text());
    }

    [Fact]
    public async Task Takes_the_filters_from_the_url()
    {
        var app = await OpenAsync(WithMonths(Months(7)), "/statistics?period=2019&tag=cinema");

        AssertMonths(app, "?period=2019&tag=cinema", ("7", "7"));
        Assert.Equal("2019", app.Find("#period").GetAttribute("value"));
        Assert.Contains("2019", app.FindAll("#period option").Select(option => option.Text()));
        Assert.Equal("true", TagButton(app, "cinema").GetAttribute("aria-pressed"));
    }

    [Fact]
    public async Task Ignores_a_period_it_does_not_know()
    {
        var app = await OpenAsync(Statistics(), "/statistics?period=forever");

        Assert.Equal(12, Bars(app, "months").Count);
        Assert.Equal("", Assert.Single(Backend.Sent(HttpMethod.Get, StatisticsPath)).Query);
    }

    [Fact]
    public async Task Applies_the_filters_to_every_view_but_not_to_the_totals()
    {
        var app = await OpenAsync(query => query == "" ? Statistics() : Statistics(withoutGenre: 2, withoutRuntime: 1) with
        {
            Ratings = Ratings(),
            Genres = [],
            Decades = [],
            Runtimes = [new RuntimeViewings(0, 90, 1)],
            Tags = [new TagStatistics("home", 2, null)],
        });

        TagButton(app, "home").Click();

        app.WaitForAssertion(() => Assert.Contains("No rated viewings.", Find(app, "ratings").Text()));
        Assert.Equal("12", Find(app, "viewings").Text());
        Assert.Empty(Bars(app, "genres"));
        Assert.Contains("Nothing to show.", Find(app, "decades").Text());
        Assert.Contains("Over 1 of 2 viewings", Find(app, "without-runtime").Text());
        Assert.Contains("home", Find(app, "tags").Text());
        // The other tags can still be selected, although nothing that is shown has them.
        Assert.NotNull(TagButton(app, "cinema"));
        // The links list what is left out of what is shown.
        Assert.Equal(
            "/diary?missing=genre&from=2026-01-01&to=2026-12-31&tag=home",
            Find(app, "without-genre").QuerySelector("a")!.GetAttribute("href"));
    }

    [Fact]
    public async Task Links_to_the_diary_without_a_period_for_all_time()
    {
        var app = await OpenAsync(
            Statistics(withoutGenre: 1) with { ViewingsPerMonth = MonthsOf(null, 5) }, "/statistics?period=allTime");

        Assert.Equal("/diary?missing=genre", Find(app, "without-genre").QuerySelector("a")!.GetAttribute("href"));
    }

    [Fact]
    public async Task Keeps_the_totals_and_the_filters_when_the_filtered_statistics_cannot_be_loaded()
    {
        Backend.On(HttpMethod.Get, StatisticsPath, request => request.Query == ""
            ? FakeBackend.JsonResponse(Statistics())
            : FakeBackend.Problem(HttpStatusCode.InternalServerError, "Server error"));
        await SignInAsync();
        var app = Open("/statistics");
        app.WaitForAssertion(() => Assert.NotEmpty(app.FindAll("main .level")));

        TagButton(app, "cinema").Click();

        app.WaitForAssertion(() => Assert.NotEmpty(app.FindAll(".notification.is-danger")));
        Assert.Equal("12", Find(app, "viewings").Text());
        // These would be the ones of the previous filters.
        Assert.Empty(app.FindAll("[data-test=\"views\"]"));

        TagButton(app, "cinema").Click();
        app.WaitForAssertion(() => Assert.NotEmpty(app.FindAll("[data-test=\"views\"]")));
        Assert.Empty(app.FindAll(".notification.is-danger"));
    }

    [Fact]
    public async Task Has_the_filters_above_the_views_each_of_which_can_be_collapsed()
    {
        var app = await OpenAsync(Statistics());

        var views = app.FindAll("main details");
        Assert.Equal(
            ["Viewings per month", "Viewings per weekday", "Ratings", "Genres", "Decades", "Runtimes", "Tags"],
            views.Select(view => view.QuerySelector("summary")!.Text().Trim()));
        Assert.All(views, view => Assert.True(view.HasAttribute("open")));
        Assert.True(
            Find(app, "filters").CompareDocumentPosition(views[0]).HasFlag(DocumentPositions.Following));
    }

    [Fact]
    public async Task Shows_genres_and_tags_with_their_own_average_rating()
    {
        var app = await OpenAsync(Statistics());

        var genres = Find(app, "genres").Text();
        Assert.Contains("Horror", genres);
        Assert.Contains("7 · 4.0", genres);
        // A genre nothing was rated in shows no average rather than a zero.
        Assert.Contains("3 · –", genres);
        Assert.Contains("cinema", Find(app, "tags").Text());
        Assert.Contains("4 · 4.5", Find(app, "tags").Text());
    }

    /// <summary>"tag 1" is the most used one.</summary>
    private static StatisticsData WithTags(int count) => Statistics() with
    {
        Tags = Enumerable.Range(1, count).Select(number => new TagStatistics($"tag {number}", count - number + 1, null)).ToList(),
    };

    [Fact]
    public async Task Shows_the_ten_most_used_tags_and_all_of_them_on_request()
    {
        var app = await OpenAsync(WithTags(12));
        IElement Button() => Find(app, "tags").QuerySelector("button")!;

        Assert.Equal(10, Bars(app, "tags").Count);
        Assert.DoesNotContain("tag 11", Find(app, "tags").Text());
        Assert.Equal("Show all 12 tags", Button().Text().Trim());
        Assert.Equal("false", Button().GetAttribute("aria-expanded"));

        Button().Click();
        Assert.Equal(12, Bars(app, "tags").Count);
        Assert.Equal(("1", "12"), Bars(app, "tags")[11]);
        Assert.Equal("true", Button().GetAttribute("aria-expanded"));

        Assert.Equal("Show top 10", Button().Text().Trim());
        Button().Click();
        Assert.Equal(10, Bars(app, "tags").Count);
    }

    [Fact]
    public async Task Has_no_button_when_every_tag_is_shown_already()
    {
        var app = await OpenAsync(WithTags(10));

        Assert.Equal(10, Bars(app, "tags").Count);
        Assert.Null(Find(app, "tags").QuerySelector("button"));
    }

    [Fact]
    public async Task Names_the_decades_and_the_runtime_bands_scaled_to_the_busiest_one()
    {
        var app = await OpenAsync(Statistics());

        Assert.Contains("1970s", Find(app, "decades").Text());
        Assert.Equal([("1", "4"), ("0", "4"), ("4", "4")], Bars(app, "decades"));
        // The band labels are read off the bounds the API describes them with.
        var runtimes = Find(app, "runtimes").Text();
        Assert.Contains("Under 90 min", runtimes);
        Assert.Contains("90\u2013120 min", runtimes);
        Assert.Contains("150 min and up", runtimes);
    }

    [Fact]
    public async Task Says_what_the_decades_and_the_runtime_bands_leave_out()
    {
        var app = await OpenAsync(
            Statistics(withoutRuntime: 4, withoutReleaseDate: 2));

        Assert.Contains(
            "2 viewings of movies that do not say when they came out",
            Find(app, "without-release-date").Text());
        Assert.Contains("Over 8 of 12 viewings", Find(app, "without-runtime").Text());
    }

    [Fact]
    public async Task Counts_movies_without_a_genre_instead_of_dropping_them()
    {
        var app = await OpenAsync(Statistics(withoutGenre: 3));

        Assert.Contains("3 viewings of movies without a genre", Find(app, "without-genre").Text());
    }

    [Fact]
    public async Task Each_footnote_links_to_the_diary_entries_it_leaves_out()
    {
        // "1 viewings of movies that do not say when they came out" should answer *which*.
        var app = await OpenAsync(
            Statistics(withoutRuntime: 4, withoutReleaseDate: 2, withoutGenre: 3));

        Assert.Equal(
            "/diary?missing=genre&from=2026-01-01&to=2026-12-31",
            Find(app, "without-genre").QuerySelector("a")!.GetAttribute("href"));
        Assert.Equal(
            "/diary?missing=releaseDate&from=2026-01-01&to=2026-12-31",
            Find(app, "without-release-date").QuerySelector("a")!.GetAttribute("href"));
        Assert.Equal(
            "/diary?missing=runtime&from=2026-01-01&to=2026-12-31",
            Find(app, "without-runtime").QuerySelector("a")!.GetAttribute("href"));
    }

    [Fact]
    public async Task Invites_the_user_to_log_something_when_the_diary_is_empty()
    {
        var app = await OpenAsync(new StatisticsData(
            new ViewingTotals(0, 0, 0, 0, 0, 0, 0, null, 0, 0, 0, null, null),
            [],
            2026,
            Months(0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0),
            Weekdays(0, 0, 0, 0, 0, 0, 0),
            Ratings(),
            [],
            0,
            [],
            0,
            [],
            0,
            []));

        Assert.Contains("Log a viewing and this page fills up", app.Markup);
        Assert.Empty(app.FindAll("[data-test=\"months\"]"));
    }

    [Fact]
    public async Task Reports_a_failure_instead_of_showing_an_empty_page()
    {
        Backend.Problem(HttpMethod.Get, "/api/statistics", HttpStatusCode.InternalServerError, "Server error");
        await SignInAsync();

        var app = Open("/statistics");

        app.WaitForAssertion(() => Assert.NotEmpty(app.FindAll(".notification.is-danger")));
        Assert.Contains("Server error", app.Find(".notification.is-danger").Text());
        Assert.Empty(app.FindAll("[data-test=\"viewings\"]"));
    }

    [Fact]
    public async Task The_navigation_links_to_the_page()
    {
        var app = await OpenAsync(Statistics());

        var link = app.FindAll(".navbar-start a").Single(item => item.Text() == "Statistics");
        Assert.Equal("/statistics", link.GetAttribute("href"));
        Assert.Contains("is-selected", link.ClassName);
    }
}
