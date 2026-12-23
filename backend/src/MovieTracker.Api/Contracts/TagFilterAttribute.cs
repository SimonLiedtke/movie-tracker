using System.ComponentModel.DataAnnotations;
using MovieTracker.Domain.Tags;

namespace MovieTracker.Api.Contracts;

/// <summary>
/// Validates the tags a list is filtered by: each at most <see cref="TagList.MaxTagLength"/> characters long. Unlike the
/// tags of an entry (<see cref="ValidTagsAttribute"/>), there is no limit on how many of them can be selected.
/// </summary>
[AttributeUsage(AttributeTargets.Parameter)]
public sealed class TagFilterAttribute : ValidationAttribute
{
    public TagFilterAttribute()
        : base($"A tag must not be longer than {TagList.MaxTagLength} characters.")
    {
    }

    public override bool IsValid(object? value) =>
        value is not IEnumerable<string?> tags
        || tags.All(tag => TagList.NormalizeTag(tag).Length <= TagList.MaxTagLength);
}
