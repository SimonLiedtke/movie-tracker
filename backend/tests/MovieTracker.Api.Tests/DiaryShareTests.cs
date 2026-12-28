using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using MovieTracker.Api.Contracts;
using MovieTracker.Api.Tests.Infrastructure;
using MovieTracker.TestSupport;

namespace MovieTracker.Api.Tests;

public sealed class DiaryShareTests(ApiFactory factory) : ApiTestBase(factory)
{
    /// <summary>Well-formed (32 characters of the alphabet), but no share has it.</summary>
    private const string UnknownToken = "ABCDEFGHJKMNPQRSTVWXYZ0123456789";

    private async Task<DiaryShareResponse> ShareAsync(bool enabled = true, HttpClient? client = null)
    {
        var response = await (client ?? Client).PutAsJsonAsync("/api/diary-share", new { isEnabled = enabled }, Ct);
        return await ReadAsync<DiaryShareResponse>(response, HttpStatusCode.OK);
    }

    private async Task<SharedDiaryResponse> ReadSharedAsync(string token, string query = "")
    {
        // Anonymous: whoever has the link may read the diary, without a session of their own.
        var response = await Anonymous.GetAsync($"/api/shared-diaries/{token}{query}", Ct);
        return await ReadAsync<SharedDiaryResponse>(response, HttpStatusCode.OK);
    }

    [Fact]
    public async Task There_is_no_share_before_the_diary_is_shared()
    {
        var response = await Client.GetAsync("/api/diary-share", Ct);

        await ReadProblemAsync(response, HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Enabling_creates_the_share_and_returns_its_token()
    {
        var share = await ShareAsync();

        Assert.True(share.IsEnabled);
        Assert.Equal(32, share.Token.Length);
        Assert.Equal(ApiFactory.StartTime, share.CreatedAt);
        Assert.Equal(ApiFactory.StartTime, share.UpdatedAt);
        Assert.Equal(share, await GetAsync<DiaryShareResponse>("/api/diary-share"));
    }

    [Fact]
    public async Task Every_user_gets_their_own_token()
    {
        var alice = await ShareAsync();
        var bob = await ShareAsync(client: Bob);

        Assert.NotEqual(alice.Token, bob.Token);
    }

    [Fact]
    public async Task Sharing_again_keeps_the_token()
    {
        var created = await ShareAsync();

        var again = await ShareAsync();

        Assert.Equal(created.Token, again.Token);
        // Nothing changed, so the share was not touched.
        Assert.Equal(created.UpdatedAt, again.UpdatedAt);
    }

    [Fact]
    public async Task Turning_the_share_off_and_on_again_hands_out_the_same_link()
    {
        var movie = await CreateMovieAsync();
        await CreateDiaryEntryAsync(movie.Id);
        var created = await ShareAsync();

        Factory.Clock.Advance(TimeSpan.FromHours(1));
        var disabled = await ShareAsync(enabled: false);
        var enabled = await ShareAsync();

        Assert.False(disabled.IsEnabled);
        Assert.Equal(created.Token, enabled.Token);
        Assert.Equal(ApiFactory.StartTime.AddHours(1), disabled.UpdatedAt);
        Assert.Single((await ReadSharedAsync(created.Token)).Entries.Items);
    }

    [Fact]
    public async Task A_share_that_is_turned_off_reads_like_an_unknown_link()
    {
        var movie = await CreateMovieAsync();
        await CreateDiaryEntryAsync(movie.Id);
        var share = await ShareAsync();

        await ShareAsync(enabled: false);

        var response = await Anonymous.GetAsync($"/api/shared-diaries/{share.Token}", Ct);
        await ReadProblemAsync(response, HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Regenerating_retires_the_previous_link()
    {
        var movie = await CreateMovieAsync();
        await CreateDiaryEntryAsync(movie.Id);
        var created = await ShareAsync();

        var response = await Client.PostAsync("/api/diary-share/token", content: null, Ct);

        var regenerated = await ReadAsync<DiaryShareResponse>(response, HttpStatusCode.OK);
        Assert.NotEqual(created.Token, regenerated.Token);
        Assert.True(regenerated.IsEnabled);
        Assert.Equal(HttpStatusCode.NotFound, (await Anonymous.GetAsync($"/api/shared-diaries/{created.Token}", Ct)).StatusCode);
        Assert.Single((await ReadSharedAsync(regenerated.Token)).Entries.Items);
    }

    [Fact]
    public async Task Regenerating_creates_the_share_if_the_diary_was_never_shared()
    {
        var response = await Client.PostAsync("/api/diary-share/token", content: null, Ct);

        var share = await ReadAsync<DiaryShareResponse>(response, HttpStatusCode.OK);
        Assert.True(share.IsEnabled);
        Assert.Equal(32, share.Token.Length);
    }

    [Fact]
    public async Task A_shared_diary_lists_the_owners_entries_with_their_name()
    {
        var movie = await CreateMovieAsync();
        var entry = await CreateDiaryEntryAsync(movie.Id, rating: 9, review: "Still terrifying.");
        var share = await ShareAsync();

        var shared = await ReadSharedAsync(share.Token);

        // TestAuthHandler signs "alice" in; the share shows the owner's display name, never their email address.
        Assert.Equal("alice", shared.OwnerName);
        var shown = Assert.Single(shared.Entries.Items);
        Assert.Equal(entry.Id, shown.Id);
        Assert.Equal("Alien", shown.Movie.Title);
        Assert.Equal(9, shown.Rating);
        Assert.Equal("Still terrifying.", shown.Review);
    }

    [Fact]
    public async Task A_shared_diary_shows_nothing_of_anybody_else()
    {
        var movie = await ImportTmdbMovieAsync();
        await CreateDiaryEntryAsync(movie.Id, watchedOn: "2026-10-31");
        await Bob.PostAsJsonAsync("/api/diary-entries", new { movieId = movie.Id, watchedOn = "2026-10-30" }, Ct);
        var share = await ShareAsync();

        var shared = await ReadSharedAsync(share.Token);

        Assert.Equal(new DateOnly(2026, 10, 31), Assert.Single(shared.Entries.Items).WatchedOn);
    }

    [Fact]
    public async Task A_shared_diary_is_paged_newest_first()
    {
        var movie = await CreateMovieAsync();
        await CreateDiaryEntryAsync(movie.Id, watchedOn: "2026-10-29");
        await CreateDiaryEntryAsync(movie.Id, watchedOn: "2026-10-31");
        await CreateDiaryEntryAsync(movie.Id, watchedOn: "2026-10-30");
        var share = await ShareAsync();

        var first = await ReadSharedAsync(share.Token, "?page=1&pageSize=2");
        var second = await ReadSharedAsync(share.Token, "?page=2&pageSize=2");

        Assert.Equal(3, first.Entries.TotalCount);
        Assert.Equal(
            [new DateOnly(2026, 10, 31), new DateOnly(2026, 10, 30)],
            first.Entries.Items.Select(entry => entry.WatchedOn));
        Assert.Equal(new DateOnly(2026, 10, 29), Assert.Single(second.Entries.Items).WatchedOn);
    }

    [Theory]
    [InlineData("?page=0")]
    [InlineData("?pageSize=0")]
    [InlineData("?pageSize=101")]
    public async Task A_shared_diary_refuses_impossible_paging(string query)
    {
        var share = await ShareAsync();

        var response = await Anonymous.GetAsync($"/api/shared-diaries/{share.Token}{query}", Ct);

        await ReadValidationProblemAsync(response);
    }

    [Fact]
    public async Task A_link_works_when_its_token_was_typed_again()
    {
        var movie = await CreateMovieAsync();
        await CreateDiaryEntryAsync(movie.Id);
        var share = await ShareAsync();

        // Lower case and grouped with hyphens, as somebody might write it down and type it again.
        var typed = string.Join('-', Enumerable.Range(0, 4).Select(group => share.Token.Substring(group * 8, 8)));
        var shared = await ReadSharedAsync(typed.ToLowerInvariant());

        Assert.Single(shared.Entries.Items);
    }

    [Theory]
    [InlineData(UnknownToken)]
    [InlineData("too-short")]
    [InlineData("ABCDEFGHJKMNPQRSTVWXYZ012345678!")]
    public async Task An_unknown_or_malformed_token_shares_nothing(string token)
    {
        var movie = await CreateMovieAsync();
        await CreateDiaryEntryAsync(movie.Id);
        await ShareAsync();

        var response = await Anonymous.GetAsync($"/api/shared-diaries/{token}", Ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task A_visitor_sees_the_uploaded_poster_of_a_movie_in_the_diary()
    {
        // A manual movie's poster is served from this app and is otherwise readable by its owner only, so the
        // shared diary points at the poster URL of the share instead.
        var movie = await CreateMovieAsync(title: "Home Video");
        await UploadPosterAsync(movie.Id);
        await CreateDiaryEntryAsync(movie.Id);
        var share = await ShareAsync();

        var shared = await ReadSharedAsync(share.Token);

        var posterUrl = Assert.Single(shared.Entries.Items).Movie.PosterUrl;
        Assert.Equal($"/api/shared-diaries/{share.Token}/movies/{movie.Id}/poster", posterUrl);
        var image = await Anonymous.GetAsync(posterUrl, Ct);
        Assert.Equal(HttpStatusCode.OK, image.StatusCode);
        Assert.Equal("image/png", image.Content.Headers.ContentType?.MediaType);
        Assert.Equal(TestImages.Png(), await image.Content.ReadAsByteArrayAsync(Ct));
    }

    [Fact]
    public async Task A_visitor_gets_no_poster_of_a_movie_that_is_not_in_the_diary()
    {
        // The token opens the diary, not the owner's whole collection.
        var movie = await CreateMovieAsync(title: "Home Video");
        await UploadPosterAsync(movie.Id);
        var share = await ShareAsync();

        var response = await Anonymous.GetAsync($"/api/shared-diaries/{share.Token}/movies/{movie.Id}/poster", Ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task A_disabled_share_serves_no_posters()
    {
        var movie = await CreateMovieAsync(title: "Home Video");
        await UploadPosterAsync(movie.Id);
        await CreateDiaryEntryAsync(movie.Id);
        var share = await ShareAsync();
        await ShareAsync(enabled: false);

        var response = await Anonymous.GetAsync($"/api/shared-diaries/{share.Token}/movies/{movie.Id}/poster", Ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task A_shared_diary_keeps_the_poster_url_of_a_tmdb_movie()
    {
        // TMDB posters are external URLs that any browser may load, so there is nothing to rewrite.
        var movie = await ImportTmdbMovieAsync();
        await CreateDiaryEntryAsync(movie.Id);
        var share = await ShareAsync();

        var shared = await ReadSharedAsync(share.Token);

        Assert.Equal(movie.PosterUrl, Assert.Single(shared.Entries.Items).Movie.PosterUrl);
    }

    [Fact]
    public async Task A_share_belongs_to_its_owner_only()
    {
        await ShareAsync();

        var response = await Bob.GetAsync("/api/diary-share", Ct);

        await ReadProblemAsync(response, HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Sharing_needs_to_say_whether_the_link_is_on()
    {
        var response = await Client.PutAsJsonAsync("/api/diary-share", new { }, Ct);

        var problem = await ReadValidationProblemAsync(response);
        Assert.Contains("isEnabled", problem.Errors.Keys);
    }

    private async Task UploadPosterAsync(Guid movieId)
    {
        var file = new ByteArrayContent(TestImages.Png());
        file.Headers.ContentType = new MediaTypeHeaderValue("image/png");
        using var content = new MultipartFormDataContent { { file, "file", "poster.png" } };
        var response = await Client.PutAsync($"/api/movies/{movieId}/poster", content, Ct);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}
