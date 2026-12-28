using MovieTracker.Domain.Diary;

namespace MovieTracker.Domain.Tests;

public sealed class ShareTokenTests
{
    /// <summary>Crockford's alphabet: the digits and the letters without I, L, O and U.</summary>
    private const string Alphabet = "0123456789ABCDEFGHJKMNPQRSTVWXYZ";

    [Fact]
    public void Creates_a_token_of_the_documented_length_from_its_alphabet()
    {
        var token = ShareToken.Create();

        Assert.Equal(32, ShareToken.Length);
        Assert.Equal(ShareToken.Length, token.Length);
        Assert.All(token, character => Assert.True(Alphabet.Contains(character), $"'{character}' is not in the alphabet"));
    }

    [Fact]
    public void Creates_a_different_token_every_time()
    {
        // 160 random bits: a repeat would mean the randomness is broken, not bad luck.
        var tokens = Enumerable.Range(0, 100).Select(_ => ShareToken.Create()).ToList();

        Assert.Equal(tokens.Count, tokens.Distinct().Count());
    }

    [Fact]
    public void Uses_the_whole_alphabet()
    {
        // Catches an encoder that only ever fills part of the 5 bits, which would cut the entropy down.
        var characters = string.Concat(Enumerable.Range(0, 200).Select(_ => ShareToken.Create())).Distinct();

        Assert.Empty(Alphabet.Except(characters));
    }

    [Fact]
    public void Normalizes_a_token_it_created_to_itself()
    {
        var token = ShareToken.Create();

        Assert.Equal(token, ShareToken.Normalize(token));
    }

    [Theory]
    [InlineData("abcdefghjkmnpqrstvwxyz0123456789", "ABCDEFGHJKMNPQRSTVWXYZ0123456789")]
    [InlineData("ABCDEFGH-JKMNPQRS-TVWXYZ01-23456789", "ABCDEFGHJKMNPQRSTVWXYZ0123456789")]
    [InlineData("iLABCDEFGHJKMNPQRSTVWXYZ01234567", "11ABCDEFGHJKMNPQRSTVWXYZ01234567")]
    [InlineData("oOABCDEFGHJKMNPQRSTVWXYZ01234567", "00ABCDEFGHJKMNPQRSTVWXYZ01234567")]
    public void Reads_a_token_that_was_typed_again(string typed, string expected)
    {
        // Lower case, the hyphens that may group it, and the characters the alphabet leaves out because they
        // are confused with 1 and 0: a link survives being read aloud or written down.
        Assert.Equal(expected, ShareToken.Normalize(typed));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("ABCDEFGHJKMNPQRSTVWXYZ0123456")]
    [InlineData("ABCDEFGHJKMNPQRSTVWXYZ012345678")]
    [InlineData("ABCDEFGHJKMNPQRSTVWXYZ0123456789A")]
    [InlineData("ABCDEFGHJKMNPQRSTVWXYZ012345678!")]
    [InlineData("ABCDEFGHJKMNPQRSTVWXYZ012345678 ")]
    public void Refuses_what_cannot_be_a_token(string? candidate)
    {
        // The lookup is then skipped: too short, too long, or characters no token contains.
        Assert.Null(ShareToken.Normalize(candidate));
    }
}
