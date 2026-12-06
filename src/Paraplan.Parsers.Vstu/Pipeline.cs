using System.Diagnostics;
using System.Text.Json;
using Paraplan.Parsers.Vstu.Api;
using Paraplan.Parsers.Vstu.Fetching;
using Paraplan.Parsers.Vstu.Parsing;
using Paraplan.Parsers.Vstu.Views;
using Polly.Timeout;

namespace Paraplan.Parsers.Vstu;

/// <summary>Fetch → Parse. The result is the process exit code.</summary>
/// <param name="view">Shows the run; the pipeline itself never writes to the console.</param>
/// <param name="data">Where the archive and the manifest live.</param>
/// <param name="offline">Skip fetching; parse what the last run fetched.</param>
/// <param name="includePast">Keep the past; by default the output starts yesterday.</param>
/// <param name="output">Where to write the parsed data as JSON, if anywhere.</param>
/// <param name="delay">The pause between requests, so the parser never hammers the site.</param>
internal sealed class Pipeline(VstuView view, DirectoryInfo data, bool offline, bool includePast, FileInfo? output, TimeSpan delay)
{
    // The client's own timeout stops at response headers; this one also covers reading the body, retries included.
    private static readonly TimeSpan RequestTimeout = TimeSpan.FromMinutes(3);

    private readonly List<string> _errors = [];

    /// <summary>
    /// Where the output starts by default. A day of margin instead of a time zone: wherever the parser runs,
    /// today in Vitebsk is never cut off.
    /// </summary>
    private static DateOnly Yesterday() => DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-1);

    public async Task<int> RunAsync(CancellationToken cancellationToken)
    {
        view.Start(offline, data);
        var started = Stopwatch.GetTimestamp();
        var manifest = Manifest.Load(Path.Combine(data.FullName, "manifest.json"));
        var archive = new Archive(data.FullName);

        var sources = offline
            ? FromArchive(manifest, archive)
            : await FromApiAsync(manifest, archive, cancellationToken);

        var from = includePast ? (DateOnly?)null : Yesterday();
        var parsed = await view.StageAsync("Parse", async progress =>
        {
            var responses = new Dictionary<string, string>();
            foreach (var source in sources)
            {
                responses[source.Endpoint] = await File.ReadAllTextAsync(archive.PathOf(source.Sha256, Source.Extension), cancellationToken);
                progress.Advance(source.Endpoint);
            }

            progress.Show("rules into classes by date");
            return Parser.Parse(Snapshot.Read(responses), from);
        }, sources.Count, "responses");
        _errors.AddRange(parsed.Problems);
        view.Parsed(parsed, from);

        if (output is not null)
            Report.Write(output, parsed, sources, from);

        view.Finished(_errors, parsed, output, Stopwatch.GetElapsedTime(started));

        // A non-zero exit code tells CI that something is wrong with the source.
        return _errors.Count == 0 && parsed.Groups.Count > 0 ? 0 : 1;
    }

    private List<SourceResponse> FromArchive(Manifest manifest, Archive archive)
    {
        var latest = manifest.LatestRun()
            .Where(r => File.Exists(archive.PathOf(r.Sha256, Source.Extension)))
            .Select(r => new SourceResponse(r.Endpoint, r.Sha256))
            .ToList();

        view.ReadArchive(latest.Count);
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
        using var http = Http.Create(onRetry: view.Retry, version: VstuBrand.Brand.Version);
        var source = new Source(http, archive, manifest);
        var responses = new List<SourceResponse>();

        // What became of the requests of the running stage, shown when it ends.
        var fetched = new List<Fetched>();
        var failures = new List<FetchFailure>();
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
                _errors.Add($"{endpoint}: {e.Message}");

                var sha256 = manifest.Find(endpoint)?.Latest;
                var archived = sha256 is not null && File.Exists(archive.PathOf(sha256, Source.Extension));
                failures.Add(new FetchFailure(endpoint, e.Message, archived));
                if (!archived)
                    return null;

                responses.Add(new SourceResponse(endpoint, sha256!, e.Message));
                return archive.PathOf(sha256!, Source.Extension);
            }
        }

        try
        {
            var lists = Enum.GetValues<GroupList>();
            var groups = await view.StageAsync("Lists", async progress =>
            {
                progress.Show(Endpoints.Week);
                await FetchAsync(Endpoints.Week);
                progress.Advance();

                var found = new Dictionary<GroupList, IReadOnlyList<ApiGroup>>();
                foreach (var list in lists)
                {
                    progress.Show(Endpoints.List(list));
                    found[list] = await FetchAsync(Endpoints.List(list)) is { } path ? GroupsIn(path) : [];
                    progress.Advance();
                }

                return found;
            }, 1 + lists.Length, "requests");
            view.Listed(groups.ToDictionary(g => g.Key, g => g.Value.Count), fetched, failures);
            fetched.Clear();
            failures.Clear();

            // A group is in one list, but by id each is fetched once whatever the lists say.
            var all = groups.Values.SelectMany(g => g).DistinctBy(g => g.Id).OrderBy(g => g.Id).ToList();
            await view.StageAsync("Groups", async progress =>
            {
                foreach (var group in all)
                {
                    progress.Show(group.Name);
                    await FetchAsync(Endpoints.Schedule(group.Id));
                    await FetchAsync(Endpoints.Session(group.Id));
                    progress.Advance();
                }

                return all.Count;
            }, all.Count, "groups");
            view.Fetched(fetched, failures);
        }
        finally
        {
            // Keep what was fetched even if the run is interrupted.
            manifest.Save();
        }

        return responses;
    }

    /// <summary>The groups in a list; none when it cannot be read, which parsing reports.</summary>
    private static IReadOnlyList<ApiGroup> GroupsIn(string path)
    {
        try
        {
            return JsonSerializer.Deserialize<List<ApiGroup>>(File.ReadAllText(path), Snapshot.Json) ?? [];
        }
        catch (JsonException)
        {
            return [];
        }
    }
}
