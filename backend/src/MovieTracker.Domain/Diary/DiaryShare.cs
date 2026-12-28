using MovieTracker.Domain.Users;

namespace MovieTracker.Domain.Diary;

/// <summary>
/// Lets anyone with the link read a user's whole diary. Every user has at most one, for their whole diary, and it
/// only works while it <see cref="IsEnabled"/>. Turning it off keeps the <see cref="Token"/>, so turning it on
/// again hands out the same link; <see cref="Regenerate"/> is what retires a link that got out.
/// A share never gives access to anything else of the <see cref="User"/>, and never to changing anything.
/// </summary>
public sealed class DiaryShare
{
    private DiaryShare()
    {
        // Required by EF Core.
    }

    /// <summary>Starts out enabled with a fresh token: a user creates a share in order to share.</summary>
    public DiaryShare(Guid userId, DateTimeOffset createdAt)
    {
        Id = Guid.CreateVersion7(createdAt);
        UserId = userId;
        Token = ShareToken.Create();
        IsEnabled = true;
        CreatedAt = createdAt;
        UpdatedAt = createdAt;
    }

    public Guid Id { get; private set; }

    /// <summary>Whose diary this shares. One share per user.</summary>
    public Guid UserId { get; private set; }

    /// <summary>The secret in the link, see <see cref="ShareToken"/>. Treat it as a password, not as an ID.</summary>
    public string Token { get; private set; } = null!;

    /// <summary>Whether the link currently works. While false, the diary is private and the link reads as unknown.</summary>
    public bool IsEnabled { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    /// <summary>When the share was last turned on or off, or given a new token.</summary>
    public DateTimeOffset UpdatedAt { get; private set; }

    /// <summary>Turns the link on or off, keeping the token. False if it was already in this state.</summary>
    public bool SetEnabled(bool enabled, DateTimeOffset now)
    {
        if (IsEnabled == enabled)
        {
            return false;
        }

        IsEnabled = enabled;
        UpdatedAt = now;
        return true;
    }

    /// <summary>
    /// Puts a new secret in the link, which makes every link handed out so far stop working. For a link that
    /// reached someone it should not have; turning the share off and on again deliberately does not do this.
    /// The new token is deliberately not compared to the old one, see <see cref="ShareToken"/>.
    /// </summary>
    public void Regenerate(DateTimeOffset now)
    {
        Token = ShareToken.Create();
        UpdatedAt = now;
    }
}
