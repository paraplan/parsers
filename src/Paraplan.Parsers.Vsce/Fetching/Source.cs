using System.Net;
using System.Net.Http.Headers;
using System.Text;
using Paraplan.Parsers.Vsce.Api;

namespace Paraplan.Parsers.Vsce.Fetching;

/// <summary>Fetches days from the API into the archive.</summary>
/// <remarks>
/// The API sends no ETag and forbids caching, so every day is downloaded; the archive keeps each distinct answer
/// once, and the manifest tells new content from the same. A day without a schedule is an answer too, and is kept.
/// </remarks>
public sealed class Source(HttpClient http, Archive archive, Manifest manifest, string apiKey, CertificatePin? pin = null, TimeProvider? time = null)
{
    public const string Extension = ".json";

    private readonly TimeProvider _time = time ?? TimeProvider.System;

    /// <exception cref="RefusedException">
    /// The server's certificate has changed, or the API refuses the key: every other day would fail the same way.
    /// </exception>
    /// <exception cref="HttpRequestException">The request failed or the server answered with an error.</exception>
    /// <exception cref="InvalidDataException">The answer is not the JSON expected.</exception>
    public async Task<Fetched> FetchAsync(DateOnly date, CancellationToken cancellationToken = default)
    {
        var day = Endpoints.Key(date);
        using var request = new HttpRequestMessage(HttpMethod.Get, Endpoints.Day(date, apiKey));
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

        HttpResponseMessage response;
        try
        {
            response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        }
        catch (HttpRequestException) when (pin?.Refused is { } refused)
        {
            throw new RefusedException(
                $"the server's certificate has changed: its key is {refused}, the parser trusts {CertificatePin.Key}. " +
                $"If the college has renewed it, check it and update {nameof(CertificatePin)}.{nameof(CertificatePin.Key)}");
        }

        using (response)
        {
            // The content type is text/html whatever the body, so the body itself tells what it is.
            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            var answer = Snapshot.Classify(body);
            var published = (response.StatusCode, answer) switch
            {
                (HttpStatusCode.OK, ApiDay) => true,
                (HttpStatusCode.BadRequest, ApiError { IsNoSchedule: true }) => false,
                (_, ApiError { Code: < 0 } refusal) => throw new RefusedException(
                    $"the API refuses the request: «{refusal.Message}» (code {refusal.Code}); check {Endpoints.ApiKeyVariable}"),
                (_, ApiError error) => throw new HttpRequestException(
                    $"HTTP {(int)response.StatusCode}: «{error.Message}» (code {error.Code})", null, response.StatusCode),
                (HttpStatusCode.OK, string problem) => throw new InvalidDataException(problem),
                _ => throw new HttpRequestException($"HTTP {(int)response.StatusCode}", null, response.StatusCode),
            };

            var previous = manifest.Find(day)?.Latest;
            using var content = new MemoryStream(Encoding.UTF8.GetBytes(body));
            var stored = await archive.PutAsync(content, Extension, cancellationToken);
            manifest.Record(day, stored.Sha256, _time.GetUtcNow());

            return new Fetched(date, published, FetchStatuses.Compare(previous, stored.Sha256), stored.Sha256, stored.Path);
        }
    }
}

/// <param name="Published">Whether the day has a schedule; false when the API has none for it.</param>
/// <param name="Path">Local path of the response in the archive.</param>
public sealed record Fetched(DateOnly Date, bool Published, FetchStatus Status, string Sha256, string Path);

/// <summary>A request the source refuses for a reason that holds for every other request too.</summary>
public sealed class RefusedException(string message) : HttpRequestException(message);
