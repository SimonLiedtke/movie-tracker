using System.Text.RegularExpressions;

namespace MovieTracker.Blazor.Core;

public static partial class Tags
{
    /// <summary>The server accepts at most this many different tags per entry, each at most <see cref="MaxTagLength"/> long.</summary>
    public const int MaxTags = 20;

    public const int MaxTagLength = 50;

    /// <summary>
    /// Splits the text of a tags field ("horror, date night") into tags. Blank ones are left out; the server
    /// stores tags trimmed, in lower case and without duplicates.
    /// </summary>
    public static IReadOnlyList<string> Parse(string text) =>
        text.Split(',').Select(tag => tag.Trim()).Where(tag => tag != "").ToList();

    /// <summary>
    /// The tags of the filter in a URL, in their stored form, so that they match those of the server; null if there
    /// is none.
    /// </summary>
    public static IReadOnlyList<string>? Filter(IEnumerable<string>? values)
    {
        var tags = (values ?? [])
            .Select(tag => Whitespace().Replace(tag.Trim(), " ").ToLowerInvariant())
            .Where(tag => tag != "")
            .Distinct()
            .Order(StringComparer.Ordinal)
            .ToList();
        return tags.Count > 0 ? tags : null;
    }

    /// <summary>The tags as the text of a tags field.</summary>
    public static string Format(IEnumerable<string> tags) => string.Join(", ", tags);

    /// <summary>Why the text of a tags field is refused, or null if it is fine. Mirrors the server's rules.</summary>
    public static string? Error(string text)
    {
        var tags = Parse(text);
        if (tags.Any(tag => tag.Length > MaxTagLength))
        {
            return $"A tag can have at most {MaxTagLength} characters.";
        }

        var different = tags.Select(tag => Whitespace().Replace(tag.ToLowerInvariant(), " ")).ToHashSet();
        return different.Count > MaxTags ? $"At most {MaxTags} different tags are allowed." : null;
    }

    /// <summary>
    /// The existing tags that could complete the last tag in the text of a tags field: those containing what is
    /// typed, the ones starting with it first. Tags that are already in the field are left out.
    /// </summary>
    public static IReadOnlyList<string> Suggest(string text, IEnumerable<string> known)
    {
        var parts = text.Split(',').Select(Normalize).ToList();
        var typed = parts[^1];
        var entered = parts.SkipLast(1).ToHashSet();
        return known
            .Where(tag => !entered.Contains(tag) && tag != typed && tag.Contains(typed, StringComparison.Ordinal))
            .OrderBy(tag => tag.StartsWith(typed, StringComparison.Ordinal) ? 0 : 1)
            .ToList();
    }

    /// <summary>The text of a tags field with its last tag replaced by the picked one, ready for the next.</summary>
    public static string Complete(string text, string tag)
    {
        var before = text.Split(',').SkipLast(1).Select(part => part.Trim()).Where(part => part != "");
        return Format(before.Append(tag)) + ", ";
    }

    /// <summary>A tag as the server stores it.</summary>
    private static string Normalize(string tag) => Whitespace().Replace(tag.Trim(), " ").ToLowerInvariant();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();
}
