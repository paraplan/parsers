using System.Net.Http.Headers;
using Paraplan.Parsers.Vstu.Api;

namespace Paraplan.Parsers.Vstu.Fetching;

/// <summary>Fetches API responses into the archive.</summary>
/// <remarks>
/// The API sends no ETag and forbids caching, so every response is downloaded; the archive keeps each distinct
/// one once, and the manifest tells new content from the same.
/// </remarks>
public sealed class Source(HttpClient http, Archive archive, Manifest manifest, TimeProvider? time = null)
{
    public const string Extension = ".json";

    private readonly TimeProvider _time = time ?? TimeProvider.System;

    /// <exception cref="HttpRequestException">The request failed or the server answered with an error.</exception>
    /// <exception cref="InvalidDataException">
    /// The answer is not JSON: most likely the bot check now stands in front of the API too.
    /// </exception>
    public async Task<Fetched> FetchAsync(string endpoint, CancellationToken cancellationToken = default)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(Endpoints.Base, endpoint));
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

        using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        response.EnsureSuccessStatusCode();

        var type = response.Content.Headers.ContentType?.MediaType;
        if (!string.Equals(type, "application/json", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidDataException(
                $"expected JSON, got «{type ?? "no content type"}»; the API may be behind the bot check now");
        }

        await using var body = await response.Content.ReadAsStreamAsync(cancellationToken);
        var previous = manifest.Find(endpoint)?.Latest;
        var stored = await archive.PutAsync(body, Extension, cancellationToken);
        manifest.Record(endpoint, stored.Sha256, _time.GetUtcNow());

        var status = previous switch
        {
            null => FetchStatus.New,
            _ when previous == stored.Sha256 => FetchStatus.Unchanged,
            _ => FetchStatus.Changed,
        };
        return new Fetched(endpoint, status, stored.Sha256, stored.Path);
    }
}

public enum FetchStatus
{
    /// <summary>Fetched for the first time.</summary>
    New,
    /// <summary>Differs from the previous response.</summary>
    Changed,
    /// <summary>The same as the previous response.</summary>
    Unchanged,
}

/// <param name="Path">Local path of the response in the archive.</param>
public sealed record Fetched(string Endpoint, FetchStatus Status, string Sha256, string Path);
