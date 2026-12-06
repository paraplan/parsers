using System.Net;
using System.Net.Http.Headers;
using Paraplan.Parsers.Vsu.Discovery;

namespace Paraplan.Parsers.Vsu.Fetching;

/// <summary>Downloads schedule files, skipping the ones that have not changed.</summary>
/// <remarks>
/// Files are served with an ETag, so a repeated request carries <c>If-None-Match</c>
/// and an unchanged file costs a bodiless <c>304 Not Modified</c>.
/// Content is still compared by hash: a re-upload of the same file is not a change.
/// The <c>Last-Modified</c> header is kept too: it tells which of two files is newer.
/// </remarks>
public sealed class Fetcher(HttpClient http, Archive archive, Manifest manifest, TimeProvider? time = null)
{
    private readonly TimeProvider _time = time ?? TimeProvider.System;

    public async Task<FetchResult> FetchAsync(ScheduleFile file, CancellationToken cancellationToken = default)
    {
        var now = _time.GetUtcNow();
        var extension = Path.GetExtension(file.Url.AbsolutePath).ToLowerInvariant();
        var entry = manifest.Find(file.Url);
        var previous = entry?.Latest; // Captured now: Record below mutates the entry.

        // Ask for "only if changed" only when we still have the previous version on disk,
        // otherwise a 304 would leave us with nothing, and know its date: a 304 may come without one,
        // so a file recorded before dates were kept is downloaded once more to learn it.
        var cached = previous is null ? null : archive.PathOf(previous, extension);
        var canRevalidate = cached is not null && File.Exists(cached) && entry?.LastModified is not null;

        using var request = new HttpRequestMessage(HttpMethod.Get, file.Url);
        if (canRevalidate && entry?.ETag is { } etag && EntityTagHeaderValue.TryParse(etag, out var tag))
            request.Headers.IfNoneMatch.Add(tag);

        using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);

        if (response.StatusCode == HttpStatusCode.NotModified && canRevalidate)
        {
            var touched = manifest.Touch(file, now);
            touched.LastModified = response.Content.Headers.LastModified ?? touched.LastModified;
            return new FetchResult(file, FetchStatus.NotModified, cached!);
        }

        response.EnsureSuccessStatusCode();

        await using var body = await response.Content.ReadAsStreamAsync(cancellationToken);
        var stored = await archive.PutAsync(body, extension, cancellationToken);
        manifest.Record(file, response.Headers.ETag?.ToString(), response.Content.Headers.LastModified, stored.Sha256, now);

        return new FetchResult(file, FetchStatuses.Compare(previous, stored.Sha256), stored.Path);
    }
}

/// <param name="Path">Local path of the file content in the archive.</param>
public sealed record FetchResult(ScheduleFile File, FetchStatus Status, string Path)
{
    public bool HasNewContent => Status is FetchStatus.New or FetchStatus.Changed;
}
