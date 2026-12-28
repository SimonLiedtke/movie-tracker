using MovieTracker.Application.Movies;
using MovieTracker.Domain.Diary;

namespace MovieTracker.Application.Diary;

/// <summary>
/// Sharing a whole diary by link. The owner turns the link on and off, which keeps its token, and can give it a new
/// token; a visitor of the link reads that diary, and nothing else, without signing in.
/// </summary>
public sealed class DiaryShareService(
    IDiaryShareRepository shares,
    IDiaryRepository diary,
    IMovieRepository movies,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider)
{
    /// <summary>The state of the user's share, or null if they have never shared their diary.</summary>
    public async Task<DiaryShareView?> GetAsync(Guid userId, CancellationToken cancellationToken) =>
        ToView(await shares.FindByUserAsync(userId, cancellationToken));

    /// <summary>
    /// Turns the user's share on or off, creating it on first use. The token stays the same, so a link that was
    /// turned off works again once it is turned on; use <see cref="RegenerateAsync"/> to retire it instead.
    /// </summary>
    public async Task<DiaryShareView> SetEnabledAsync(Guid userId, bool enabled, CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        var share = await shares.FindByUserAsync(userId, cancellationToken);
        if (share is null)
        {
            share = new DiaryShare(userId, now);
            share.SetEnabled(enabled, now);
            shares.Add(share);
        }
        else
        {
            share.SetEnabled(enabled, now);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return ToView(share)!;
    }

    /// <summary>
    /// Puts a new token in the user's link, so every link they handed out so far stops working, and creates the
    /// share if they never shared before. Whether the share is on or off does not change.
    /// </summary>
    public async Task<DiaryShareView> RegenerateAsync(Guid userId, CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        var share = await shares.FindByUserAsync(userId, cancellationToken);
        if (share is null)
        {
            share = new DiaryShare(userId, now);
            shares.Add(share);
        }
        else
        {
            share.Regenerate(now);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return ToView(share)!;
    }

    /// <summary>
    /// A page of the diary the link shares, newest viewing first. Null if the token belongs to no share or to one
    /// that is turned off, which a visitor cannot tell apart.
    /// </summary>
    public async Task<SharedDiaryView?> GetSharedDiaryAsync(
        string? token, int page, int pageSize, CancellationToken cancellationToken)
    {
        if (await FindOwnerAsync(token, cancellationToken) is not { } owner)
        {
            return null;
        }

        // No filters: a shared diary is the whole diary, and the visitor has nothing to filter it by.
        var entries = await diary.ListAsync(
            owner.UserId, new DiaryFilter(From: null, To: null, MovieId: null), page, pageSize, cancellationToken);

        return new SharedDiaryView(owner.Token, owner.Name, entries);
    }

    /// <summary>
    /// The uploaded poster of a movie in the shared diary, so a visitor sees the posters of manually added movies
    /// too (their URL is otherwise only readable by their owner). Null unless the diary the token shares has an
    /// entry about this movie: the token opens that diary, not the owner's whole collection.
    /// </summary>
    public async Task<PosterImage?> GetSharedPosterAsync(string? token, Guid movieId, CancellationToken cancellationToken)
    {
        if (await FindOwnerAsync(token, cancellationToken) is not { } owner
            || !await diary.ContainsMovieAsync(owner.UserId, movieId, cancellationToken))
        {
            return null;
        }

        return await movies.GetPosterAsync(owner.UserId, movieId, cancellationToken);
    }

    private async Task<SharedDiaryOwner?> FindOwnerAsync(string? token, CancellationToken cancellationToken) =>
        ShareToken.Normalize(token) is { } normalized
            ? await shares.FindOwnerByTokenAsync(normalized, cancellationToken)
            : null;

    private static DiaryShareView? ToView(DiaryShare? share) =>
        share is null ? null : new DiaryShareView(share.Token, share.IsEnabled, share.CreatedAt, share.UpdatedAt);
}
