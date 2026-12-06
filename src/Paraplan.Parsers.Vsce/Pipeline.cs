using System.Diagnostics;
using Paraplan.Parsers.Vsce.Api;
using Paraplan.Parsers.Vsce.Fetching;
using Paraplan.Parsers.Vsce.Parsing;
using Paraplan.Parsers.Vsce.Views;

namespace Paraplan.Parsers.Vsce;

/// <summary>Fetch → Parse. The result is the process exit code.</summary>
/// <param name="view">Shows the run; the pipeline itself never writes to the console.</param>
/// <param name="data">Where the archive and the manifest live.</param>
/// <param name="offline">Skip fetching; parse what the last run fetched.</param>
/// <param name="from">The first day of the output; null keeps the past, back to the start of the academic year.</param>
/// <param name="output">Where to write the parsed data as JSON, if anywhere.</param>
/// <param name="delay">The pause between requests, so the parser never hammers the server.</param>
/// <param name="daysAhead">How many days after today to ask for: the college publishes a few days ahead.</param>
/// <param name="apiKey">The API key; null or empty when it is not set.</param>
internal sealed class Pipeline(
    VsceView view, DirectoryInfo data, bool offline, DateOnly? from, FileInfo? output, TimeSpan delay, int daysAhead, string? apiKey)
{
    private readonly List<string> _errors = [];

    public async Task<int> RunAsync(CancellationToken cancellationToken)
    {
        view.Start(offline, data);
        var started = Stopwatch.GetTimestamp();
        var manifest = Manifest.Load(Path.Combine(data.FullName, "manifest.json"));
        var archive = new Archive(data.FullName);

        var sources = offline
            ? FromArchive(manifest, archive)
            : await FromApiAsync(manifest, archive, cancellationToken);

        var parsed = await view.StageAsync("Parse", async progress =>
        {
            var responses = new Dictionary<string, string>();
            foreach (var source in sources)
            {
                responses[source.Day] = await File.ReadAllTextAsync(archive.PathOf(source.Sha256, Source.Extension), cancellationToken);
                progress.Advance(source.Day);
            }

            progress.Show("hours into classes");
            return Parser.Parse(Snapshot.Read(responses), from);
        }, sources.Count, "days");
        _errors.AddRange(parsed.Problems);
        view.Parsed(parsed, from);

        if (output is not null)
            Report.Write(output, parsed, sources, from);

        view.Finished(_errors, parsed, output, Stopwatch.GetElapsedTime(started));

        // A non-zero exit code tells CI that something is wrong with the source. No schedule at all is not:
        // it is the holidays, and the run says so in a warning.
        return _errors.Count == 0 ? 0 : 1;
    }

    /// <summary>The first day to ask for when the past is kept: the start of the academic year, 1 September.</summary>
    internal static DateOnly AcademicYearStart(DateOnly today) => new(today.Month >= 8 ? today.Year : today.Year - 1, 9, 1);

    private List<SourceResponse> FromArchive(Manifest manifest, Archive archive)
    {
        var latest = manifest.LatestRun()
            .Where(r => File.Exists(archive.PathOf(r.Sha256, Source.Extension)))
            .Select(r => new SourceResponse(r.Day, r.Sha256))
            .OrderBy(r => r.Day, StringComparer.Ordinal)
            .ToList();

        view.ReadArchive(latest.Count);
        if (latest.Count == 0)
            _errors.Add($"No responses in {data.FullName}: run without --offline first.");

        return latest;
    }

    /// <summary>
    /// Every day from <c>from</c> to <c>daysAhead</c> days after today, one request at a time. A request that fails is
    /// an error, and the response of the last run stands in for it if there is one. A refusal that holds for every
    /// request, a changed certificate or a refused key, ends the fetching there.
    /// </summary>
    private async Task<List<SourceResponse>> FromApiAsync(Manifest manifest, Archive archive, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            _errors.Add($"No API key: set the environment variable {Endpoints.ApiKeyVariable}, or run with --offline.");
            view.NoApiKey();
            return [];
        }

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var first = from ?? AcademicYearStart(today);
        var last = today.AddDays(Math.Max(0, daysAhead));
        var dates = Enumerable.Range(0, Math.Max(0, last.DayNumber - first.DayNumber + 1)).Select(first.AddDays).ToList();

        var pin = new CertificatePin();
        using var http = Http.Create(onRetry: view.Retry, transport: pin.CreateHandler(), version: VsceBrand.Brand.Version);
        var source = new Source(http, archive, manifest, apiKey.Trim(), pin);
        var responses = new List<SourceResponse>();
        var fetched = new List<Fetched>();
        var failures = new List<FetchFailure>();
        var skipped = 0;

        try
        {
            await view.StageAsync("Days", async progress =>
            {
                for (var i = 0; i < dates.Count; i++)
                {
                    var date = dates[i];
                    var day = Endpoints.Key(date);
                    progress.Show(day);
                    if (i > 0)
                        await Task.Delay(delay, cancellationToken);

                    try
                    {
                        var result = await Http.WithinTimeAsync(token => source.FetchAsync(date, token), cancellationToken);
                        fetched.Add(result);
                        responses.Add(new SourceResponse(day, result.Sha256, result.Published));
                    }
                    catch (Exception e) when (e is InvalidDataException || Http.IsRequestFailure(e, cancellationToken))
                    {
                        _errors.Add($"{day}: {e.Message}");

                        var sha256 = manifest.Find(day)?.Latest;
                        var archived = sha256 is not null && File.Exists(archive.PathOf(sha256, Source.Extension));
                        failures.Add(new FetchFailure(day, e.Message, archived));
                        if (archived)
                            responses.Add(new SourceResponse(day, sha256!, null, e.Message));

                        if (e is RefusedException)
                        {
                            skipped = dates.Count - i - 1;
                            break;
                        }
                    }

                    progress.Advance();
                }

                return fetched.Count;
            }, dates.Count, "days");
            view.Fetched(first, last, fetched, failures, skipped);
        }
        finally
        {
            // Keep what was fetched even if the run is interrupted.
            manifest.Save();
        }

        return responses;
    }
}
