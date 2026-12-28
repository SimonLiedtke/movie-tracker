using System.Security.Cryptography;

namespace MovieTracker.Domain.Diary;

/// <summary>
/// The secret of a diary's share link: whoever knows it may read that diary, so it is 160 random bits from the
/// cryptographic RNG and says nothing about its owner or when it was made.
/// It is written in Crockford's base32 alphabet, which leaves out I, L, O and U and ignores case, so a link
/// survives being read aloud, written down or typed again (see <see cref="Normalize"/>).
/// </summary>
public static class ShareToken
{
    /// <summary>Crockford's base32 alphabet: the ten digits and the letters without I, L, O and U.</summary>
    private const string Alphabet = "0123456789ABCDEFGHJKMNPQRSTVWXYZ";

    /// <summary>
    /// 160 bits: a whole number of 5-byte groups, and far beyond both guessing a token and drawing one twice.
    /// Those two are the same chance, and the share link already rests on the first being out of reach, which is
    /// why <see cref="Create"/> is called without comparing its result to the token it replaces.
    /// </summary>
    private const int RandomBytes = 20;

    /// <summary>The number of characters of every token: one per 5 of the <see cref="RandomBytes"/> * 8 bits.</summary>
    public const int Length = RandomBytes * 8 / 5;

    /// <summary>A new token. Never guess it from anything else: it is random on purpose.</summary>
    public static string Create() => Encode(RandomNumberGenerator.GetBytes(RandomBytes));

    /// <summary>
    /// The token as it is stored, from what a link carried: upper case, without the hyphens that may group it, and
    /// with the characters Crockford's alphabet leaves out mapped to the ones they are confused with (I and L to 1,
    /// O to 0). Null if <paramref name="candidate"/> cannot be a token at all, so a lookup can be skipped.
    /// </summary>
    public static string? Normalize(string? candidate)
    {
        if (string.IsNullOrEmpty(candidate))
        {
            return null;
        }

        var token = new char[Length];
        var length = 0;
        foreach (var character in candidate)
        {
            if (character == '-')
            {
                // Crockford allows hyphens to group a token; they are not part of it.
                continue;
            }

            if (length == Length)
            {
                return null;
            }

            var normalized = char.ToUpperInvariant(character) switch
            {
                'I' or 'L' => '1',
                'O' => '0',
                var other => other,
            };
            if (!Alphabet.Contains(normalized, StringComparison.Ordinal))
            {
                return null;
            }

            token[length++] = normalized;
        }

        return length == Length ? new string(token) : null;
    }

    /// <summary>Base32 in groups of 5 bytes, each of which becomes 8 characters, most significant bits first.</summary>
    private static string Encode(ReadOnlySpan<byte> bytes)
    {
        var token = new char[Length];
        for (var group = 0; group < bytes.Length / 5; group++)
        {
            var source = bytes.Slice(group * 5, 5);
            var bits = ((ulong)source[0] << 32)
                | ((ulong)source[1] << 24)
                | ((ulong)source[2] << 16)
                | ((ulong)source[3] << 8)
                | source[4];

            for (var offset = 0; offset < 8; offset++)
            {
                token[(group * 8) + offset] = Alphabet[(int)((bits >> (35 - (offset * 5))) & 0x1F)];
            }
        }

        return new string(token);
    }
}
