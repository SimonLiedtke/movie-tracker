using MovieTracker.Application.Statistics;

namespace MovieTracker.Application.Tests.Fakes;

/// <summary>
/// In-memory viewings that follow the contract of <see cref="IStatisticsRepository"/>: every user only sees
/// their own.
/// </summary>
public sealed class FakeStatisticsRepository : IStatisticsRepository
{
    public List<(Guid UserId, ViewingFact Viewing)> Viewings { get; } = [];

    public void Add(Guid userId, params ViewingFact[] viewings) =>
        Viewings.AddRange(viewings.Select(viewing => (userId, viewing)));

    public Task<IReadOnlyList<ViewingFact>> ListViewingsAsync(Guid userId, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<ViewingFact>>(
            Viewings.Where(row => row.UserId == userId).Select(row => row.Viewing).ToList());
}
