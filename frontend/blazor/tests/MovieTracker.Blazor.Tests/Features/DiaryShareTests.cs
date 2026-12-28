using System.Net;
using AngleSharp.Dom;
using MovieTracker.Blazor.Tests.Support;
using Share = MovieTracker.Blazor.Core.Api.DiaryShare;

namespace MovieTracker.Blazor.Tests.Features;

public class DiaryShareTests : AppTest
{
    private const string Token = "ABCDEFGHJKMNPQRSTVWXYZ0123456789";

    private static readonly DateTimeOffset Created = new(2026, 11, 3, 12, 0, 0, TimeSpan.Zero);
    private static readonly Share Enabled = new(Token, IsEnabled: true, Created, Created);

    /// <summary>Opens the page; <paramref name="share"/> null means 404: the diary was never shared.</summary>
    private async Task<IRenderedComponent<App>> OpenAsync(Share? share)
    {
        if (share is null)
        {
            Backend.Problem(HttpMethod.Get, "/api/diary-share", HttpStatusCode.NotFound, "Not found");
        }
        else
        {
            Backend.Get("/api/diary-share", share);
        }

        await SignInAsync();
        var app = Open("/diary/share");
        app.WaitForAssertion(() => Assert.NotEmpty(app.FindAll("main .box")));
        return app;
    }

    private static IElement Button(IRenderedComponent<App> app, string label) =>
        app.FindAll("button").Single(button => button.Text() == label);

    private static IElement? LinkField(IRenderedComponent<App> app) => app.FindAll("#share-url").SingleOrDefault();

    [Fact]
    public async Task Offers_to_create_a_link_while_the_diary_has_never_been_shared()
    {
        var app = await OpenAsync(null);

        Assert.Null(LinkField(app));
        Assert.Contains("Your diary is private", app.Markup);

        Backend.Json(HttpMethod.Put, "/api/diary-share", Enabled);
        Button(app, "Create a share link").Click();

        app.WaitForAssertion(() => Assert.NotNull(LinkField(app)));
        Assert.Equal("{\"isEnabled\":true}", Backend.Last(HttpMethod.Put, "/api/diary-share").Body);
        Assert.Contains($"/shared/diary/{Token}", LinkField(app)!.GetAttribute("value"));
    }

    [Fact]
    public async Task Shows_the_link_and_copies_it_to_the_clipboard()
    {
        var copy = JSInterop.SetupVoid("navigator.clipboard.writeText", _ => true);
        copy.SetVoidResult();
        var app = await OpenAsync(Enabled);

        Assert.Equal($"http://localhost/shared/diary/{Token}", LinkField(app)!.GetAttribute("value"));

        Button(app, "Copy").Click();

        app.WaitForAssertion(() => Assert.NotNull(Button(app, "Copied")));
        Assert.Equal($"http://localhost/shared/diary/{Token}", Assert.Single(copy.Invocations).Arguments[0]);
    }

    [Fact]
    public async Task Keeps_the_link_when_sharing_is_turned_off()
    {
        var app = await OpenAsync(Enabled);

        // The server keeps the token, so the same link comes back.
        Backend.Json(HttpMethod.Put, "/api/diary-share", Enabled with { IsEnabled = false, UpdatedAt = Created.AddHours(1) });
        Button(app, "Turn sharing off").Click();

        app.WaitForAssertion(() => Assert.Contains("Sharing is off", app.Markup));
        Assert.Equal("{\"isEnabled\":false}", Backend.Last(HttpMethod.Put, "/api/diary-share").Body);
        Assert.Contains($"/shared/diary/{Token}", LinkField(app)!.GetAttribute("value"));
        Assert.True(Button(app, "Copy").HasAttribute("disabled"));
        Assert.NotNull(Button(app, "Turn sharing on"));
    }

    [Fact]
    public async Task Replaces_the_link_only_after_it_is_confirmed()
    {
        AnswerConfirm(false);
        var app = await OpenAsync(Enabled);

        Button(app, "New link").Click();

        // Refused: nothing was sent.
        Assert.Empty(Backend.Sent(HttpMethod.Post, "/api/diary-share/token"));
        Assert.Contains(Token, LinkField(app)!.GetAttribute("value"));
    }

    [Fact]
    public async Task Replaces_the_link_when_it_is_confirmed()
    {
        AnswerConfirm(true);
        var app = await OpenAsync(Enabled);
        const string replacement = "0123456789ZYXWVTSRQPNMKJHGFEDCBA";
        Backend.Json(HttpMethod.Post, "/api/diary-share/token", Enabled with { Token = replacement });

        Button(app, "New link").Click();

        app.WaitForAssertion(() => Assert.Contains(replacement, LinkField(app)!.GetAttribute("value")));
        Assert.Single(Backend.Sent(HttpMethod.Post, "/api/diary-share/token"));
    }

    [Fact]
    public async Task Reports_a_failure_instead_of_pretending_the_diary_is_private()
    {
        Backend.Problem(HttpMethod.Get, "/api/diary-share", HttpStatusCode.InternalServerError, "Server error");
        await SignInAsync();

        var app = Open("/diary/share");

        app.WaitForAssertion(() => Assert.NotEmpty(app.FindAll(".notification.is-danger")));
        Assert.Contains("Server error", app.Find(".notification.is-danger").Text());
        Assert.Empty(app.FindAll("#share-url"));
    }

    [Fact]
    public async Task The_diary_links_to_the_share_page()
    {
        Backend.Get("/api/diary-entries", Samples.Page<DiaryEntry>([]));
        Backend.Get("/api/diary-entries/tags", Array.Empty<string>());
        await SignInAsync();

        var app = Open("/diary");

        app.WaitForAssertion(() => Assert.NotEmpty(app.FindAll("main .box")));
        var share = app.FindAll("a").Single(link => link.Text() == "Share");
        Assert.Equal("/diary/share", share.GetAttribute("href"));
    }
}
