using MovieTracker.Domain.Diary;

namespace MovieTracker.Domain.Tests;

public sealed class DiaryShareTests
{
    private static readonly DateTimeOffset CreatedAt = new(2026, 11, 3, 12, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Later = CreatedAt.AddHours(1);

    [Fact]
    public void Starts_out_enabled_with_a_token()
    {
        var userId = Guid.NewGuid();

        var share = new DiaryShare(userId, CreatedAt);

        Assert.Equal(7, share.Id.Version);
        Assert.Equal(userId, share.UserId);
        Assert.Equal(ShareToken.Length, share.Token.Length);
        Assert.True(share.IsEnabled);
        Assert.Equal(CreatedAt, share.CreatedAt);
        Assert.Equal(CreatedAt, share.UpdatedAt);
    }

    [Fact]
    public void Gives_every_share_its_own_token()
    {
        var first = new DiaryShare(Guid.NewGuid(), CreatedAt);
        var second = new DiaryShare(Guid.NewGuid(), CreatedAt);

        Assert.NotEqual(first.Token, second.Token);
    }

    [Fact]
    public void Turning_it_off_keeps_the_token_so_turning_it_on_restores_the_same_link()
    {
        var share = new DiaryShare(Guid.NewGuid(), CreatedAt);
        var token = share.Token;

        Assert.True(share.SetEnabled(false, Later));
        Assert.False(share.IsEnabled);
        Assert.Equal(token, share.Token);
        Assert.Equal(Later, share.UpdatedAt);

        Assert.True(share.SetEnabled(true, Later.AddHours(1)));
        Assert.True(share.IsEnabled);
        Assert.Equal(token, share.Token);
    }

    [Fact]
    public void Setting_the_state_it_already_has_changes_nothing()
    {
        var share = new DiaryShare(Guid.NewGuid(), CreatedAt);

        Assert.False(share.SetEnabled(true, Later));
        Assert.Equal(CreatedAt, share.UpdatedAt);
    }

    [Fact]
    public void Regenerating_retires_the_previous_token()
    {
        var share = new DiaryShare(Guid.NewGuid(), CreatedAt);
        var before = share.Token;

        share.Regenerate(Later);

        Assert.NotEqual(before, share.Token);
        Assert.Equal(ShareToken.Length, share.Token.Length);
        Assert.Equal(Later, share.UpdatedAt);
    }

    [Fact]
    public void Regenerating_leaves_a_disabled_share_disabled()
    {
        // A new token is about the link that got out, not about turning sharing back on.
        var share = new DiaryShare(Guid.NewGuid(), CreatedAt);
        share.SetEnabled(false, Later);

        share.Regenerate(Later.AddHours(1));

        Assert.False(share.IsEnabled);
    }
}
