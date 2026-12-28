namespace MovieTracker.Blazor.Core;

/// <summary>
/// Something a movie may not say, which leaves its viewings out of a part of the statistics. Filtering the diary
/// by it answers which movies those are, so they can be completed.
/// </summary>
public static class MissingFilter
{
    /// <summary>Choices for the filter, which are the only values the API accepts.</summary>
    public static IReadOnlyList<MissingOption> Options { get; } =
    [
        new("releaseDate", "Release date"),
        new("runtime", "Runtime"),
        new("genre", "Genre"),
    ];

    /// <summary>The value if the API knows it, otherwise null: it answers 400 for anything else.</summary>
    public static string? Parse(string? value) =>
        Options.FirstOrDefault(option => option.Value == value)?.Value;
}

public sealed record MissingOption(string Value, string Label);
