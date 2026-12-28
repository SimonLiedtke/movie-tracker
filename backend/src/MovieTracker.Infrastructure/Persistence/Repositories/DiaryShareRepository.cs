using Microsoft.EntityFrameworkCore;
using MovieTracker.Application.Diary;
using MovieTracker.Domain.Diary;

namespace MovieTracker.Infrastructure.Persistence.Repositories;

internal sealed class DiaryShareRepository(MovieTrackerDbContext db) : IDiaryShareRepository
{
    public async Task<DiaryShare?> FindByUserAsync(Guid userId, CancellationToken cancellationToken) =>
        await db.DiaryShares.SingleOrDefaultAsync(share => share.UserId == userId, cancellationToken);

    public async Task<SharedDiaryOwner?> FindOwnerByTokenAsync(string token, CancellationToken cancellationToken) =>
        await db.DiaryShares
            .AsNoTracking()
            // A share that is turned off answers like an unknown token, so a visitor cannot tell the two apart.
            .Where(share => share.Token == token && share.IsEnabled)
            .Join(
                db.Users,
                share => share.UserId,
                user => user.Id,
                (share, user) => new SharedDiaryOwner(user.Id, user.Name, share.Token))
            .SingleOrDefaultAsync(cancellationToken);

    public void Add(DiaryShare share) => db.DiaryShares.Add(share);
}
