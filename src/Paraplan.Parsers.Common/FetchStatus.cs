namespace Paraplan.Parsers.Common;

/// <summary>What a request brought compared with the version the archive had.</summary>
public enum FetchStatus
{
    /// <summary>Seen for the first time.</summary>
    New,
    /// <summary>Content differs from the previous version.</summary>
    Changed,
    /// <summary>Downloaded again, but the content is the same.</summary>
    Unchanged,
    /// <summary>The server confirmed the content has not changed; nothing was downloaded.</summary>
    NotModified,
}

public static class FetchStatuses
{
    /// <summary>What downloaded content <paramref name="sha256"/> is to the version before it.</summary>
    /// <param name="previous">SHA-256 of the previous version; null when there was none.</param>
    public static FetchStatus Compare(string? previous, string sha256) =>
        previous is null ? FetchStatus.New
        : previous == sha256 ? FetchStatus.Unchanged
        : FetchStatus.Changed;
}
