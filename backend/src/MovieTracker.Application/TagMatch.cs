namespace MovieTracker.Application;

/// <summary>How the tags of a filter are combined.</summary>
public enum TagMatch
{
    /// <summary>At least one of the tags.</summary>
    Any,

    /// <summary>Every one of the tags (and possibly more).</summary>
    All,
}
