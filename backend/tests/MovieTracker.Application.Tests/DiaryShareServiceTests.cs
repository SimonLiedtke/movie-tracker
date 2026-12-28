using MovieTracker.Application.Diary;
using MovieTracker.Application.Tests.Fakes;
using MovieTracker.Domain.Diary;
using MovieTracker.Domain.Movies;
using MovieTracker.Domain.Users;
using MovieTracker.TestSupport;

namespace MovieTracker.Application.Tests;

public sealed class DiaryShareServiceTests
{
    // "Now" is 3 November 2026, 12:00 UTC.
    private static readonly DateTimeOffset Start = new(2026, 11, 3, 12, 0, 0, TimeSpan.Zero);

    private readonly FakeMovieRepository _movies = new();
    private readonly FakeUserRepository _users = new();
    private readonly FakeDiaryRepository _diary;
    private readonly FakeDiaryShareRepository _shares;
    private readonly FakeActivityLogRepository _log = new();
    private readonly FakeUnitOfWork _unitOfWork = new();
    private readonly TestClock _clock = new(Start);
    private readonly DiaryShareService _service;
    private readonly User _alice;

    public DiaryShareServiceTests()
    {
        _diary = new FakeDiaryRepository(_movies);
        _shares = new FakeDiaryShareRepository(_users);
        _service = new DiaryShareService(_shares, _diary, _movies, _log, _unitOfWork, _clock);
        _alice = AddUser("alice", "Alice");
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private User AddUser(string subject, string name)
    {
        var user = new User(subject, $"{subject}@example.com", name, null, Start);
        _users.Users.Add(user);
        return user;
    }

    private Movie AddTmdbMovie(int tmdbId = 348, string title = "Alien")
    {
        var movie = Movie.FromTmdb(tmdbId, new MovieDetails(title, null, new DateOnly(1979, 5, 25), 117, null, null), [], Start);
        _movies.Movies.Add(movie);
        return movie;
    }

    private DiaryEntry AddEntry(Guid userId, Movie movie, string watchedOn = "2026-10-31")
    {
        var entry = new DiaryEntry(
            userId,
            new DiaryEntryDetails(movie.Id, DateOnly.Parse(watchedOn), new Rating(8), null, false, false),
            Start);
        _diary.Entries.Add(entry);
        return entry;
    }

    [Fact]
    public async Task A_user_who_never_shared_has_no_share()
    {
        Assert.Null(await _service.GetAsync(_alice.Id, Ct));
    }

    [Fact]
    public async Task Enabling_creates_the_share_with_a_token()
    {
        var share = await _service.SetEnabledAsync(_alice.Id, enabled: true, Ct);

        Assert.True(share.IsEnabled);
        Assert.Equal(ShareToken.Length, share.Token.Length);
        Assert.Equal(Start, share.CreatedAt);
        Assert.Equal(1, _unitOfWork.SaveCount);
        Assert.Equal(share.Token, (await _service.GetAsync(_alice.Id, Ct))?.Token);
    }

    [Fact]
    public async Task Disabling_and_enabling_again_hands_out_the_same_link()
    {
        // This is the point of the on/off switch: a link already sent to someone keeps working after a pause.
        var created = await _service.SetEnabledAsync(_alice.Id, enabled: true, Ct);

        _clock.Advance(TimeSpan.FromHours(1));
        var disabled = await _service.SetEnabledAsync(_alice.Id, enabled: false, Ct);
        var enabled = await _service.SetEnabledAsync(_alice.Id, enabled: true, Ct);

        Assert.False(disabled.IsEnabled);
        Assert.Equal(created.Token, disabled.Token);
        Assert.Equal(created.Token, enabled.Token);
        Assert.True(enabled.IsEnabled);
    }

    [Fact]
    public async Task Regenerating_replaces_the_token()
    {
        var created = await _service.SetEnabledAsync(_alice.Id, enabled: true, Ct);
        AddEntry(_alice.Id, AddTmdbMovie());

        var regenerated = await _service.RegenerateAsync(_alice.Id, Ct);

        Assert.NotEqual(created.Token, regenerated.Token);
        Assert.True(regenerated.IsEnabled);
        // The link that was handed out before stops working.
        Assert.Null(await _service.GetSharedDiaryAsync(created.Token, 1, 20, Ct));
        Assert.NotNull(await _service.GetSharedDiaryAsync(regenerated.Token, 1, 20, Ct));
    }

    [Fact]
    public async Task Regenerating_creates_the_share_if_there_is_none()
    {
        var share = await _service.RegenerateAsync(_alice.Id, Ct);

        Assert.True(share.IsEnabled);
        Assert.Equal(ShareToken.Length, share.Token.Length);
    }

    [Fact]
    public async Task Regenerating_does_not_turn_a_disabled_share_back_on()
    {
        await _service.SetEnabledAsync(_alice.Id, enabled: false, Ct);

        var share = await _service.RegenerateAsync(_alice.Id, Ct);

        Assert.False(share.IsEnabled);
    }

    [Fact]
    public async Task A_shared_diary_lists_the_owners_entries_with_their_name()
    {
        var movie = AddTmdbMovie();
        AddEntry(_alice.Id, movie);
        var share = await _service.SetEnabledAsync(_alice.Id, enabled: true, Ct);

        var shared = await _service.GetSharedDiaryAsync(share.Token, 1, 20, Ct);

        Assert.NotNull(shared);
        Assert.Equal("Alice", shared.OwnerName);
        Assert.Equal(movie.Id, Assert.Single(shared.Entries.Items).Movie.Id);
    }

    [Fact]
    public async Task A_shared_diary_is_not_filtered()
    {
        AddEntry(_alice.Id, AddTmdbMovie());
        var share = await _service.SetEnabledAsync(_alice.Id, enabled: true, Ct);

        await _service.GetSharedDiaryAsync(share.Token, 2, 25, Ct);

        var (userId, filter, page, pageSize) = _diary.LastList!.Value;
        Assert.Equal(_alice.Id, userId);
        Assert.Equal(new DiaryFilter(null, null, null), filter);
        Assert.Equal((2, 25), (page, pageSize));
    }

    [Fact]
    public async Task A_shared_diary_shows_nothing_of_another_user()
    {
        var bob = AddUser("bob", "Bob");
        var movie = AddTmdbMovie();
        AddEntry(_alice.Id, movie);
        AddEntry(bob.Id, movie, watchedOn: "2026-10-30");
        var share = await _service.SetEnabledAsync(_alice.Id, enabled: true, Ct);

        var shared = await _service.GetSharedDiaryAsync(share.Token, 1, 20, Ct);

        Assert.Equal(new DateOnly(2026, 10, 31), Assert.Single(shared!.Entries.Items).WatchedOn);
    }

    [Fact]
    public async Task A_disabled_share_reads_like_an_unknown_link()
    {
        AddEntry(_alice.Id, AddTmdbMovie());
        var share = await _service.SetEnabledAsync(_alice.Id, enabled: true, Ct);
        await _service.SetEnabledAsync(_alice.Id, enabled: false, Ct);

        Assert.Null(await _service.GetSharedDiaryAsync(share.Token, 1, 20, Ct));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not-a-token")]
    [InlineData("ABCDEFGHJKMNPQRSTVWXYZ0123456789")]
    public async Task An_unknown_or_malformed_token_shares_nothing(string? token)
    {
        AddEntry(_alice.Id, AddTmdbMovie());
        await _service.SetEnabledAsync(_alice.Id, enabled: true, Ct);

        Assert.Null(await _service.GetSharedDiaryAsync(token, 1, 20, Ct));
    }

    [Fact]
    public async Task A_link_works_when_its_token_was_typed_again()
    {
        AddEntry(_alice.Id, AddTmdbMovie());
        var share = await _service.SetEnabledAsync(_alice.Id, enabled: true, Ct);

        var shared = await _service.GetSharedDiaryAsync(share.Token.ToLowerInvariant(), 1, 20, Ct);

        Assert.NotNull(shared);
    }

    [Fact]
    public async Task A_visitor_sees_the_uploaded_poster_of_a_movie_in_the_diary()
    {
        var movie = Movie.CreateManual(_alice.Id, new MovieDetails("Home Video", null, null, null, null, null), [], Start);
        _movies.Movies.Add(movie);
        _movies.Posters.Add(MoviePoster.TryCreate(movie.Id, TestImages.Png(), Start)!);
        AddEntry(_alice.Id, movie);
        var share = await _service.SetEnabledAsync(_alice.Id, enabled: true, Ct);

        var poster = await _service.GetSharedPosterAsync(share.Token, movie.Id, Ct);

        Assert.Equal(MoviePoster.PngContentType, poster?.ContentType);
    }

    [Fact]
    public async Task A_visitor_gets_no_poster_of_a_movie_that_is_not_in_the_diary()
    {
        // The token opens the diary, not the owner's whole collection.
        var movie = Movie.CreateManual(_alice.Id, new MovieDetails("Home Video", null, null, null, null, null), [], Start);
        _movies.Movies.Add(movie);
        _movies.Posters.Add(MoviePoster.TryCreate(movie.Id, TestImages.Png(), Start)!);
        var share = await _service.SetEnabledAsync(_alice.Id, enabled: true, Ct);

        Assert.Null(await _service.GetSharedPosterAsync(share.Token, movie.Id, Ct));
    }

    [Fact]
    public async Task A_disabled_share_serves_no_posters()
    {
        var movie = Movie.CreateManual(_alice.Id, new MovieDetails("Home Video", null, null, null, null, null), [], Start);
        _movies.Movies.Add(movie);
        _movies.Posters.Add(MoviePoster.TryCreate(movie.Id, TestImages.Png(), Start)!);
        AddEntry(_alice.Id, movie);
        var share = await _service.SetEnabledAsync(_alice.Id, enabled: true, Ct);
        await _service.SetEnabledAsync(_alice.Id, enabled: false, Ct);

        Assert.Null(await _service.GetSharedPosterAsync(share.Token, movie.Id, Ct));
    }
}
