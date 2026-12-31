namespace MovieTracker.Blazor.Core.Api;

/// <summary>Typed clients for the API's endpoints.</summary>
public sealed class Api(ApiClient client)
{
    public GenresApi Genres { get; } = new(client);
    public MoviesApi Movies { get; } = new(client);
    public DiaryApi Diary { get; } = new(client);
    public DiaryShareApi DiaryShare { get; } = new(client);
    public SharedDiaryApi SharedDiary { get; } = new(client);
    public WatchlistApi Watchlist { get; } = new(client);
    public LetterboxdImportApi LetterboxdImport { get; } = new(client);
    public ActivityLogApi ActivityLog { get; } = new(client);
    public StatisticsApi Statistics { get; } = new(client);
}

public sealed class GenresApi(ApiClient client)
{
    // Genres are seeded and do not change at runtime, so one request per session is enough.
    private Task<Genre[]>? genres;

    public async Task<IReadOnlyList<Genre>> ListAsync()
    {
        var pending = genres ??= client.GetAsync("/api/genres", ApiJson.Default.GenreArray);
        try
        {
            return await pending;
        }
        catch
        {
            genres = null; // Try again the next time.
            throw;
        }
    }
}

public sealed class MoviesApi(ApiClient client)
{
    /// <summary>The user's movies: added manually, logged or on the watchlist.</summary>
    public Task<PagedResponse<MovieSummary>> ListAsync(MovieQuery? query = null)
    {
        query ??= new MovieQuery();
        return client.GetAsync(
            "/api/movies" + QueryString.Build(
                ("search", query.Search),
                ("genreId", query.GenreId),
                ("tag", query.Tag),
                ("tagMatch", query.Tag is { Count: > 0 } && query.TagMatch == TagMatch.All ? "all" : null),
                ("watched", query.Watched),
                ("yearFrom", query.YearFrom),
                ("yearTo", query.YearTo),
                ("ratingFrom", query.RatingFrom),
                ("ratingTo", query.RatingTo),
                ("sort", query.Sort),
                ("page", query.Page),
                ("pageSize", query.PageSize)),
            ApiJson.Default.PagedResponseMovieSummary);
    }

    /// <summary>Finds movies to log or watchlist: the user's manual movies and TMDB's results.</summary>
    public Task<MovieSearchResponse> SearchAsync(string query) =>
        client.GetAsync("/api/movies/search" + QueryString.Build(("query", query)), ApiJson.Default.MovieSearchResponse);

    /// <summary>Makes a TMDB movie available for diary and watchlist. Returns the existing movie if it was imported before.</summary>
    public Task<Movie> ImportFromTmdbAsync(int tmdbId) =>
        client.PostAsync($"/api/movies/tmdb/{tmdbId}", ApiJson.Default.Movie);

    public Task<Movie> GetAsync(Guid id) => client.GetAsync($"/api/movies/{id}", ApiJson.Default.Movie);

    /// <summary>Adds a movie manually. Only the signed-in user sees it.</summary>
    public Task<Movie> CreateAsync(MovieRequest request) =>
        client.PostJsonAsync("/api/movies", request, ApiJson.Default.MovieRequest, ApiJson.Default.Movie);

    public Task<Movie> UpdateAsync(Guid id, MovieRequest request) =>
        client.PutJsonAsync($"/api/movies/{id}", request, ApiJson.Default.MovieRequest, ApiJson.Default.Movie);

    public Task DeleteAsync(Guid id) => client.SendAsync(HttpMethod.Delete, $"/api/movies/{id}");

    /// <summary>
    /// Sets the poster of a manually added movie from an image (the formats and the size limit are those of
    /// <c>PUT /api/movies/{movieId}/poster</c>), replacing its previous poster. Returns the movie, whose
    /// <c>PosterUrl</c> is then the image's URL.
    /// </summary>
    public Task<Movie> UploadPosterAsync(Guid id, string fileName, string contentType, Stream image) =>
        client.PutAsync($"/api/movies/{id}/poster", FileForm(fileName, contentType, image), ApiJson.Default.Movie);

    public Task<DiaryEntry[]> DiaryEntriesAsync(Guid id) =>
        client.GetAsync($"/api/movies/{id}/diary-entries", ApiJson.Default.DiaryEntryArray);

    /// <summary>A multipart form with the file in the field "file".</summary>
    internal static MultipartFormDataContent FileForm(string fileName, string contentType, Stream content)
    {
        var file = new StreamContent(content);
        if (!string.IsNullOrEmpty(contentType))
        {
            file.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue(contentType);
        }

        return new MultipartFormDataContent { { file, "file", fileName } };
    }
}

public sealed class DiaryApi(ApiClient client)
{
    public Task<PagedResponse<DiaryEntry>> ListAsync(DiaryQuery? query = null)
    {
        query ??= new DiaryQuery();
        return client.GetAsync(
            "/api/diary-entries" + QueryString.Build(
                ("from", query.From),
                ("to", query.To),
                ("movieId", query.MovieId),
                ("tag", query.Tag),
                ("tagMatch", query.Tag is { Count: > 0 } && query.TagMatch == TagMatch.All ? "all" : null),
                ("ratingFrom", query.RatingFrom),
                ("ratingTo", query.RatingTo),
                ("missing", query.Missing),
                ("untagged", query.Untagged ? true : null),
                ("page", query.Page),
                ("pageSize", query.PageSize)),
            ApiJson.Default.PagedResponseDiaryEntry);
    }

    /// <summary>The different tags in the diary, alphabetically: what the tag filter can offer.</summary>
    public Task<string[]> TagsAsync() => client.GetAsync("/api/diary-entries/tags", ApiJson.Default.StringArray);

    public Task<DiaryEntry> GetAsync(Guid id) => client.GetAsync($"/api/diary-entries/{id}", ApiJson.Default.DiaryEntry);

    public Task<DiaryEntry> CreateAsync(DiaryEntryRequest request) =>
        client.PostJsonAsync("/api/diary-entries", request, ApiJson.Default.DiaryEntryRequest, ApiJson.Default.DiaryEntry);

    public Task<DiaryEntry> UpdateAsync(Guid id, DiaryEntryRequest request) =>
        client.PutJsonAsync($"/api/diary-entries/{id}", request, ApiJson.Default.DiaryEntryRequest, ApiJson.Default.DiaryEntry);

    public Task DeleteAsync(Guid id) => client.SendAsync(HttpMethod.Delete, $"/api/diary-entries/{id}");
}

public sealed class DiaryShareApi(ApiClient client)
{
    /// <summary>The share of the user's diary. Fails with 404 while they have never shared it.</summary>
    public Task<DiaryShare> GetAsync() => client.GetAsync("/api/diary-share", ApiJson.Default.DiaryShare);

    /// <summary>
    /// Turns the link on or off, creating it with a token the first time. The token survives being turned off, so
    /// turning the share on again hands out the same link.
    /// </summary>
    public Task<DiaryShare> SetEnabledAsync(bool isEnabled) => client.PutJsonAsync(
        "/api/diary-share", new DiaryShareRequest(isEnabled), ApiJson.Default.DiaryShareRequest, ApiJson.Default.DiaryShare);

    /// <summary>Puts a new token in the link, which makes every link handed out so far stop working.</summary>
    public Task<DiaryShare> RegenerateAsync() =>
        client.PostAsync("/api/diary-share/token", ApiJson.Default.DiaryShare);
}

public sealed class SharedDiaryApi(ApiClient client)
{
    /// <summary>A diary somebody shared by link. Needs no session; 404 if the link is unknown or turned off.</summary>
    public Task<SharedDiary> GetAsync(string token, PageQuery? query = null)
    {
        query ??= new PageQuery();
        return client.GetAsync(
            $"/api/shared-diaries/{Uri.EscapeDataString(token)}"
                + QueryString.Build(("page", query.Page), ("pageSize", query.PageSize)),
            ApiJson.Default.SharedDiary);
    }
}

public sealed class WatchlistApi(ApiClient client)
{
    public Task<WatchlistPage> ListAsync(WatchlistQuery? query = null)
    {
        query ??= new WatchlistQuery();
        var filtered = query.GenreIds is { Count: > 0 };
        return client.GetAsync(
            "/api/watchlist" + QueryString.Build(
                ("page", query.Page),
                ("pageSize", query.PageSize),
                ("genreId", query.GenreIds),
                // The match mode means nothing without genres.
                ("genreMatch", filtered ? (query.GenreMatch ?? GenreMatch.Any).ToString().ToLowerInvariant() : null),
                ("releasedFrom", query.ReleasedFrom),
                ("releasedTo", query.ReleasedTo),
                ("addedFrom", query.AddedFrom),
                ("addedTo", query.AddedTo),
                ("runtimeFrom", query.RuntimeFrom),
                ("runtimeTo", query.RuntimeTo),
                ("search", query.Search?.Trim()),
                ("tag", query.Tag),
                ("tagMatch", query.Tag is { Count: > 0 } && query.TagMatch == TagMatch.All ? "all" : null),
                ("watched", query.Watched ? true : null)),
            ApiJson.Default.WatchlistPage);
    }

    /// <summary>The different tags on the watchlist, alphabetically: what the tag filter can offer.</summary>
    public Task<string[]> TagsAsync() => client.GetAsync("/api/watchlist/tags", ApiJson.Default.StringArray);

    /// <summary>Adds the movie to the watchlist, or replaces its note and tags if it is already on it.</summary>
    public Task<WatchlistItem> PutAsync(Guid movieId, string? note, IReadOnlyList<string>? tags = null) =>
        client.PutJsonAsync(
            $"/api/watchlist/{movieId}",
            new WatchlistItemRequest(note, tags ?? []),
            ApiJson.Default.WatchlistItemRequest,
            ApiJson.Default.WatchlistItem);

    public Task RemoveAsync(Guid movieId) => client.SendAsync(HttpMethod.Delete, $"/api/watchlist/{movieId}");
}

public sealed class LetterboxdImportApi(ApiClient client)
{
    /// <summary>Uploads the ZIP archive of a Letterboxd export. The import runs on the server in the background.</summary>
    public Task<ImportJob> StartAsync(string fileName, string contentType, Stream archive) =>
        client.PostAsync("/api/imports/letterboxd", MoviesApi.FileForm(fileName, contentType, archive), ApiJson.Default.ImportJob);

    /// <summary>The progress of an import, or its result. 404 if the server does not know the import (any more).</summary>
    public Task<ImportJob> GetAsync(Guid id) => client.GetAsync($"/api/imports/letterboxd/{id}", ApiJson.Default.ImportJob);
}

public sealed class ActivityLogApi(ApiClient client)
{
    /// <summary>What the user did that modified the database, most recent first.</summary>
    public Task<PagedResponse<ActivityLogEntry>> ListAsync(PageQuery? query = null)
    {
        query ??= new PageQuery();
        return client.GetAsync(
            "/api/activity-log" + QueryString.Build(("page", query.Page), ("pageSize", query.PageSize)),
            ApiJson.Default.PagedResponseActivityLogEntry);
    }
}

public sealed class StatisticsApi(ApiClient client)
{
    /// <summary>What the user's diary adds up to, for the viewings that match the filters.</summary>
    public Task<Statistics> GetAsync(StatisticsQuery query) =>
        client.GetAsync(
            "/api/statistics" + QueryString.Build(
                ("period", query.Period),
                ("tag", query.Tag),
                ("tagMatch", query.Tag is { Count: > 0 } && query.TagMatch == TagMatch.All ? "all" : null)),
            ApiJson.Default.Statistics);
}
