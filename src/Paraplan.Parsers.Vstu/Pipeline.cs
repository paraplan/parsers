using System.Diagnostics;
using System.Text.Json;
using Paraplan.Parsers.Vstu.Api;
using Paraplan.Parsers.Vstu.Fetching;
using Paraplan.Parsers.Vstu.Parsing;
using Polly.Timeout;

namespace Paraplan.Parsers.Vstu;

/// <summary>Fetch → Parse. The result is the process exit code.</summary>
/// <param name="log">Shows the run; the pipeline itself never writes to the console.</param>
/// <param name="data">Where the archive and the manifest live.</param>
/// <param name="offline">Skip fetching; parse what the last run fetched.</param>
/// <param name="includePast">Keep the past; by default the output starts yesterday.</param>
/// <param name="output">Where to write the parsed data as JSON, if anywhere.</param>
/// <param name="delay">The pause between requests, so the parser never hammers the site.</param>
internal sealed class Pipeline(Log log, DirectoryInfo data, bool offline, bool includePast, FileInfo? output, TimeSpan delay)
{
    // The client's own timeout stops at response headers; this one also covers reading the body, retries included.
    private static readonly TimeSpan RequestTimeout = TimeSpan.FromMinutes(3);

    // How many groups between progress lines.
    private const int ProgressEvery = 10;

    private readonly List<string> _errors = [];

    /// <summary>
    /// Where the output starts by default. A day of margin instead of a time zone: wherever the parser runs,
    /// today in Vitebsk is never cut off.
    /// </summary>
    private static DateOnly Yesterday() => DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-1);

    public async Task<int> RunAsync(CancellationToken cancellationToken)
    {
        log.Start();
        var started = Stopwatch.GetTimestamp();
        var manifest = Manifest.Load(Path.Combine(data.FullName, "manifest.json"));
        var archive = new Archive(data.FullName);

        var sources = offline
            ? FromArchive(manifest, archive)
            : await FromApiAsync(manifest, archive, cancellationToken);

        var parseStarted = Stopwatch.GetTimestamp();
        var responses = new Dictionary<string, string>();
        foreach (var source in sources)
            responses[source.Endpoint] = await File.ReadAllTextAsync(archive.PathOf(source.Sha256, Source.Extension), cancellationToken);

        var from = includePast ? (DateOnly?)null : Yesterday();
        var parsed = Parser.Parse(Snapshot.Read(responses), from);
        _errors.AddRange(parsed.Problems);
        log.Parsed(parsed, from, Stopwatch.GetElapsedTime(parseStarted));

        if (output is not null)
        {
            Report.Write(output, parsed, sources, from);
            log.Written(output);
        }

        log.Finished(_errors, Stopwatch.GetElapsedTime(started));

        // A non-zero exit code tells CI that something is wrong with the source.
        return _errors.Count == 0 && parsed.Groups.Count > 0 ? 0 : 1;
    }

    private List<SourceResponse> FromArchive(Manifest manifest, Archive archive)
    {
        var latest = manifest.LatestRun()
            .Where(r => File.Exists(archive.PathOf(r.Sha256, Source.Extension)))
            .Select(r => new SourceResponse(r.Endpoint, r.Sha256))
            .ToList();

        log.ReadArchive(data, latest.Count);
        if (latest.Count == 0)
            _errors.Add($"No responses in {data.FullName}: run without --offline first.");

        return latest;
    }

    /// <summary>
    /// The week and the group lists first, then each group's schedule and session, one request at a time.
    /// A request that fails is an error, and the response of the last run stands in for it if there is one.
    /// </summary>
    private async Task<List<SourceResponse>> FromApiAsync(Manifest manifest, Archive archive, CancellationToken cancellationToken)
    {
        using var http = Http.Create(onRetry: log.Retry);
        var source = new Source(http, archive, manifest);
        var responses = new List<SourceResponse>();
        var fetched = new List<Fetched>();
        var failed = 0;
        var first = true;

        // The local path of the response, fresh or archived; null when there is neither.
        async Task<string?> FetchAsync(string endpoint)
        {
            if (!first)
                await Task.Delay(delay, cancellationToken);
            first = false;

            try
            {
                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                timeout.CancelAfter(RequestTimeout);
                var result = await source.FetchAsync(endpoint, timeout.Token);
                fetched.Add(result);
                responses.Add(new SourceResponse(endpoint, result.Sha256));
                return result.Path;
            }
            catch (Exception e) when (e is HttpRequestException or InvalidDataException or TimeoutRejectedException or OperationCanceledException
                                      && !cancellationToken.IsCancellationRequested)
            {
                failed++;
                _errors.Add($"{endpoint}: {e.Message}");

                var sha256 = manifest.Find(endpoint)?.Latest;
                var archived = sha256 is not null && File.Exists(archive.PathOf(sha256, Source.Extension));
                log.Failed(endpoint, e.Message, archived);
                if (!archived)
                    return null;

                responses.Add(new SourceResponse(endpoint, sha256!, e.Message));
                return archive.PathOf(sha256!, Source.Extension);
            }
        }

        var fetchStarted = Stopwatch.GetTimestamp();
        try
        {
            log.Stage("Fetching the week and the group lists from schedule.vstu.by");
            await FetchAsync(Endpoints.Week);

            var groups = new SortedSet<int>();
            foreach (var list in Enum.GetValues<GroupList>())
            {
                if (await FetchAsync(Endpoints.List(list)) is { } path)
                    groups.UnionWith(GroupIds(path));
            }

            log.Stage($"Fetching the schedules and sessions of {groups.Count} groups");
            var done = 0;
            foreach (var group in groups)
            {
                await FetchAsync(Endpoints.Schedule(group));
                await FetchAsync(Endpoints.Session(group));

                // Two requests a group, one at a time: a minute or two in all, so show that it moves.
                if (++done % ProgressEvery == 0 || done == groups.Count)
                    log.Progress(done, groups.Count, Stopwatch.GetElapsedTime(fetchStarted));
            }
        }
        finally
        {
            // Keep what was fetched even if the run is interrupted.
            manifest.Save();
        }

        log.FetchFinished(fetched, failed, Stopwatch.GetElapsedTime(fetchStarted));
        return responses;
    }

    /// <summary>Ids of the groups in a list; none when it cannot be read, which parsing reports.</summary>
    private static IEnumerable<int> GroupIds(string path)
    {
        try
        {
            return JsonSerializer.Deserialize<List<ApiGroup>>(File.ReadAllText(path), Snapshot.Json)?.Select(g => g.Id) ?? Enumerable.Empty<int>();
        }
        catch (JsonException)
        {
            return [];
        }
    }
}
