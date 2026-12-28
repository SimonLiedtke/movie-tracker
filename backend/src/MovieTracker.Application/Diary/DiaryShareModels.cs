namespace MovieTracker.Application.Diary;

/// <summary>
/// The state of a user's diary share, for its owner. <paramref name="Token"/> is the secret of the link, so this
/// never leaves the owner's own requests.
/// </summary>
public sealed record DiaryShareView(string Token, bool IsEnabled, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt);

/// <summary>
/// A shared diary as a visitor of the link sees it: whose it is, and a page of its entries.
/// <paramref name="Token"/> is the token of the share in its stored form, whatever the link spelled it like,
/// so that URLs built from it (e.g. of the posters) are the same for every visitor.
/// </summary>
public sealed record SharedDiaryView(string Token, string OwnerName, PagedResult<DiaryEntryView> Entries);
