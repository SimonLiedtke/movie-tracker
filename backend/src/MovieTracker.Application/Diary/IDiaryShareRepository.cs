using MovieTracker.Domain.Diary;

namespace MovieTracker.Application.Diary;

public interface IDiaryShareRepository
{
    /// <summary>
    /// The user's share, for changing it (saved with <see cref="IUnitOfWork"/>); null if they have never shared
    /// their diary. Disabled shares are returned too: their owner may turn them on again.
    /// </summary>
    Task<DiaryShare?> FindByUserAsync(Guid userId, CancellationToken cancellationToken);

    /// <summary>
    /// Whose diary the link with this token shares, or null if no enabled share has it. A disabled share answers
    /// null as well, so a link that is turned off is indistinguishable from one that never existed.
    /// </summary>
    /// <param name="token">Normalized, see <see cref="ShareToken.Normalize"/>.</param>
    Task<SharedDiaryOwner?> FindOwnerByTokenAsync(string token, CancellationToken cancellationToken);

    /// <summary>Saved with <see cref="IUnitOfWork"/>.</summary>
    void Add(DiaryShare share);
}

/// <summary>
/// Who a shared diary belongs to, and the token it was found by. Only the name: a share never gives away the
/// owner's email address.
/// </summary>
public sealed record SharedDiaryOwner(Guid UserId, string Name, string Token);
