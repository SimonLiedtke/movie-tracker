using MovieTracker.Application.Diary;
using MovieTracker.Domain.Diary;

namespace MovieTracker.Application.Tests.Fakes;

/// <summary>
/// In-memory diary shares, following the contract of <see cref="IDiaryShareRepository"/>: one share per user, and
/// a token only resolves to its owner while the share is enabled.
/// </summary>
public sealed class FakeDiaryShareRepository(FakeUserRepository users) : IDiaryShareRepository
{
    public List<DiaryShare> Shares { get; } = [];

    public Task<DiaryShare?> FindByUserAsync(Guid userId, CancellationToken cancellationToken) =>
        Task.FromResult(Shares.FirstOrDefault(share => share.UserId == userId));

    public Task<SharedDiaryOwner?> FindOwnerByTokenAsync(string token, CancellationToken cancellationToken)
    {
        var share = Shares.FirstOrDefault(candidate => candidate.Token == token && candidate.IsEnabled);
        if (share is null)
        {
            return Task.FromResult<SharedDiaryOwner?>(null);
        }

        var owner = users.Users.Single(user => user.Id == share.UserId);
        return Task.FromResult<SharedDiaryOwner?>(new SharedDiaryOwner(owner.Id, owner.Name, share.Token));
    }

    public void Add(DiaryShare share) => Shares.Add(share);
}
