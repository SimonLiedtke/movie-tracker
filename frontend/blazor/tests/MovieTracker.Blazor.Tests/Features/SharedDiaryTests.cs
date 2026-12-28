using System.Net;
using AngleSharp.Dom;
using MovieTracker.Blazor.Tests.Support;
using SharedView = MovieTracker.Blazor.Core.Api.SharedDiary;

namespace MovieTracker.Blazor.Tests.Features;

public class SharedDiaryTests : AppTest
{
    private const string Token = "ABCDEFGHJKMNPQRSTVWXYZ0123456789";
    private const string Path = $"/api/shared-diaries/{Token}";

    private static readonly DiaryEntry[] Entries =
    [
        Samples.Entry(1, movie: 1, watchedOn: new DateOnly(2026, 10, 31), rating: 9, review: "Still terrifying.", liked: true, tags: ["cinema"]),
        Samples.Entry(2, movie: 2, watchedOn: new DateOnly(2026, 9, 30), isRewatch: true),
    ];

    private static SharedView SharedDiary(IReadOnlyList<DiaryEntry> entries, int page = 1, int? total = null) =>
        new("Alice", Samples.Page(entries, page, total: total));

    /// <summary>Opens the link as a visitor: nobody is signed in, which is the normal case for a share link.</summary>
    private async Task<IRenderedComponent<App>> OpenAsync(SharedView diary, string url = $"/shared/diary/{Token}")
    {
        Backend.Get(Path, diary);
        await SignedOutAsync();
        var app = Open(url);
        app.WaitForAssertion(() => Assert.NotEmpty(app.FindAll("main h1, main .notification")));
        return app;
    }

    private static IReadOnlyList<IElement> Rows(IRenderedComponent<App> app) => app.FindAll("tbody tr");

    [Fact]
    public async Task Shows_the_owner_and_their_viewings_grouped_by_month()
    {
        var app = await OpenAsync(SharedDiary(Entries));

        Assert.Contains("Alice", app.Find("main h1").Text());
        Assert.Contains("2 viewings", app.Find("main .subtitle").Text());
        Assert.Equal(2, app.FindAll("tbody").Count);
        Assert.Equal(["October 2026", "September 2026"], app.FindAll("tbody th").Select(cell => cell.Text()));
        Assert.Contains("Still terrifying.", app.Markup);
        Assert.Contains("cinema", app.Markup);
    }

    [Fact]
    public async Task Needs_no_session_and_shows_no_navigation()
    {
        var app = await OpenAsync(SharedDiary(Entries));

        // The visitor is not sent to the sign-in page, and sees nothing of the signed-in app around the diary.
        Assert.Equal($"/shared/diary/{Token}", CurrentUrl);
        Assert.Empty(app.FindAll("nav.navbar"));
    }

    [Fact]
    public async Task Offers_nothing_to_click_into_the_owners_account()
    {
        var app = await OpenAsync(SharedDiary(Entries));

        // A visitor has no session, so there is nothing for them on the movie or edit pages.
        Assert.Empty(Rows(app).SelectMany(row => row.QuerySelectorAll("a")));
        Assert.Empty(app.FindAll("tbody button"));
    }

    [Fact]
    public async Task Says_that_an_unknown_or_switched_off_link_does_not_work()
    {
        Backend.Problem(HttpMethod.Get, Path, HttpStatusCode.NotFound, "Not found");
        await SignedOutAsync();

        var app = Open($"/shared/diary/{Token}");

        app.WaitForAssertion(() => Assert.Contains("This link does not work", app.Markup));
        Assert.Empty(app.FindAll("table"));
        // 404 is the normal answer for a link that was turned off, not an error to report.
        Assert.Empty(app.FindAll(".notification.is-danger"));
    }

    [Fact]
    public async Task Shows_an_empty_diary_without_pretending_the_link_is_broken()
    {
        var app = await OpenAsync(SharedDiary([]));

        Assert.Contains("This diary has no entries yet", app.Markup);
        Assert.DoesNotContain("This link does not work", app.Markup);
    }

    [Fact]
    public async Task Pages_through_a_long_diary()
    {
        var app = await OpenAsync(SharedDiary([Entries[0]], total: 30));

        Backend.Get(Path, SharedDiary([Entries[1]], page: 2, total: 30));
        app.Find(".pagination-next").Click();

        app.WaitForAssertion(() => Assert.Equal($"/shared/diary/{Token}?page=2", CurrentUrl));
        app.WaitForAssertion(() => Assert.Equal("2", Backend.Last(HttpMethod.Get, Path).Query.Split("page=")[1].Split('&')[0]));
    }

    [Fact]
    public async Task Asks_for_the_poster_the_share_serves_not_the_owners_private_one()
    {
        var posterUrl = $"{Path}/movies/{Samples.Id(1)}/poster";
        var entry = Samples.Entry(1, movie: 1) with { Movie = Samples.Ref(1, "Home Video", posterUrl) };

        var app = await OpenAsync(SharedDiary([entry]));

        Assert.Equal(posterUrl, app.Find("tbody img").GetAttribute("src"));
    }
}
