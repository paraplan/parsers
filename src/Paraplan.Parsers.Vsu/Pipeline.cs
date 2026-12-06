using System.Diagnostics;
using ExcelDataReader.Exceptions;
using Paraplan.Parsers.Vsu.Discovery;
using Paraplan.Parsers.Vsu.Fetching;
using Paraplan.Parsers.Vsu.Merging;
using Paraplan.Parsers.Vsu.Parsing;
using Paraplan.Parsers.Terminal;
using Paraplan.Parsers.Vsu.Views;
using Polly.Timeout;

namespace Paraplan.Parsers.Vsu;

/// <summary>Discovery → Fetch → Parse → Merge. The result is the process exit code.</summary>
/// <param name="view">Shows the run; the pipeline itself never writes to the console.</param>
/// <param name="data">Where the archive and the manifest live.</param>
/// <param name="offline">Skip Discovery and Fetch; parse what the last run downloaded.</param>
/// <param name="includePast">Keep the past; by default the output starts yesterday.</param>
/// <param name="output">Where to write the parsed data as JSON, if anywhere.</param>
internal sealed class Pipeline(VsuView view, DirectoryInfo data, bool offline, bool includePast, FileInfo? output)
{
    // The client's own timeout stops at response headers; this one also covers reading the body, retries included.
    private static readonly TimeSpan FileTimeout = TimeSpan.FromMinutes(3);

    // Files slower than this to parse are pointed out: usually a sign of trouble in a parser.
    private static readonly TimeSpan SlowParse = TimeSpan.FromSeconds(1);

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

        var files = offline
            ? FromArchive(manifest, archive)
            : await FromSiteAsync(manifest, archive, cancellationToken);

        var (parsed, slow) = await view.StageAsync(
            "Parse", progress => Task.FromResult(Parse(files, progress)), files.Count, "files");
        view.Parsed(parsed, slow);

        var from = includePast ? (DateOnly?)null : Yesterday();
        var merged = await view.StageAsync(
            "Merge", _ => Task.FromResult(Merger.Merge(parsed.Where(p => p.Error is null).ToList(), from)));
        view.Merged(merged, from);

        if (output is not null)
            Report.Write(output, parsed, merged, from);

        view.Finished(_errors, merged, output, Stopwatch.GetElapsedTime(started));

        // A non-zero exit code tells CI that something is wrong with the source.
        return _errors.Count == 0 && files.Count > 0 ? 0 : 1;
    }

    private async Task<List<LocalFile>> FromSiteAsync(Manifest manifest, Archive archive, CancellationToken cancellationToken)
    {
        using var http = Http.Create(onRetry: view.Retry, version: VsuBrand.Brand.Version);

        var crawl = await view.StageAsync("Discovery", progress =>
            new Crawler(http).CrawlAsync(step =>
            {
                // The faculty list tells how many pages follow: one per faculty, and the master's one.
                if (step.Faculty is null)
                    progress.SetTotal(step.Found + 2);
                progress.Advance(step.Faculty?.Name ?? "faculty list");
            }, cancellationToken), unit: "pages");
        _errors.AddRange(crawl.Errors.Select(e => $"{e.Page}: {e.Message}"));
        view.Discovered(crawl);

        var fetcher = new Fetcher(http, archive, manifest);
        var fetched = new List<FetchedFile>();
        var files = new List<LocalFile>();

        try
        {
            await view.StageAsync("Fetch", async progress =>
            {
                // Page by page, so the output follows the site.
                foreach (var file in crawl.Faculties.SelectMany(faculty => crawl.Files.Where(f => f.Faculty == faculty)))
                {
                    progress.Show($"{file.Faculty.Name} › {file.Title}");
                    var fileStarted = Stopwatch.GetTimestamp();
                    var outcome = await FetchAsync(fetcher, manifest, archive, file, files, cancellationToken);
                    fetched.Add(new FetchedFile(file, outcome, Stopwatch.GetElapsedTime(fileStarted)));
                    progress.Advance();
                }

                return fetched;
            }, crawl.Files.Count, "files");
        }
        finally
        {
            // Keep what was fetched even if the run is interrupted.
            manifest.Save();
        }

        view.Fetched(crawl.Faculties, fetched);
        return files;
    }

    /// <summary>Downloads one file and adds it to <paramref name="files"/>, or its archived version if the download fails.</summary>
    private async Task<FetchOutcome> FetchAsync(
        Fetcher fetcher, Manifest manifest, Archive archive, ScheduleFile file, List<LocalFile> files, CancellationToken cancellationToken)
    {
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(FileTimeout);
            var result = await fetcher.FetchAsync(file, timeout.Token);
            files.Add(new LocalFile(file, result.Path, manifest.Find(file.Url)?.Published ?? DateTimeOffset.UtcNow));

            return result.Status switch
            {
                FetchStatus.New => FetchOutcome.New,
                FetchStatus.Changed => FetchOutcome.Changed,
                _ => FetchOutcome.Unchanged,
            };
        }
        catch (Exception ex) when (ex is HttpRequestException or TimeoutRejectedException ||
                                   (ex is OperationCanceledException && !cancellationToken.IsCancellationRequested))
        {
            _errors.Add($"{file.Url}: {ex.Message}");

            // Without the file, a weekly change would silently lose to the monthly schedule:
            // the version from the last run is better than nothing, and the merge says it is used.
            if (Archived(manifest, archive, file) is not { } path)
                return FetchOutcome.Failed;

            manifest.Touch(file, DateTimeOffset.UtcNow); // Still linked on the site.
            files.Add(new LocalFile(file, path, manifest.Find(file.Url)!.Published, ex.Message));
            return FetchOutcome.Kept;
        }
    }

    /// <summary>Where the archive keeps the last downloaded version of <paramref name="file"/>; null when it has none.</summary>
    private static string? Archived(Manifest manifest, Archive archive, ScheduleFile file)
    {
        if (manifest.Find(file.Url)?.Latest is not { } sha256)
            return null;

        var path = archive.PathOf(sha256, Path.GetExtension(file.Url.AbsolutePath).ToLowerInvariant());
        return File.Exists(path) ? path : null;
    }

    private List<LocalFile> FromArchive(Manifest manifest, Archive archive)
    {
        var files = new List<LocalFile>();
        foreach (var (file, sha256, published) in manifest.LatestRun())
        {
            if (Archived(manifest, archive, file) is { } path)
                files.Add(new LocalFile(file, path, published));
            else
                _errors.Add($"{file.Url}: version {sha256} is missing from the archive.");
        }

        if (files.Count == 0)
            _errors.Add("Nothing downloaded yet: run once without --offline.");

        view.ReadArchive(files.Count);
        return files;
    }

    private (List<ParsedFile> Parsed, List<SlowFile> Slow) Parse(IReadOnlyList<LocalFile> files, IStageProgress progress)
    {
        var parsed = new List<ParsedFile>();
        var slow = new List<SlowFile>();

        foreach (var (file, path, published, fetchError) in files)
        {
            // The academic calendar is a big sheet and certainly not a schedule: not worth loading.
            if (file.Kind == ScheduleKind.Calendar)
            {
                progress.Advance();
                continue;
            }

            progress.Show(file.Title);

            var fileStarted = Stopwatch.GetTimestamp();
            var sha256 = Path.GetFileNameWithoutExtension(path); // The archive names files by their hash.
            try
            {
                // The parser is chosen by the file's layout, not by the link text.
                var sheet = Sheet.Load(path);
                switch (Layouts.Detect(sheet))
                {
                    case Layout.Classes:
                        var timetable = TimetableSheet.Parse(sheet);
                        parsed.Add(new ParsedFile(file, sha256, published, timetable, null, Plausibility.Check(timetable), null, fetchError));
                        break;

                    case Layout.Session:
                        var schedule = AssessmentSheet.Parse(sheet);
                        parsed.Add(new ParsedFile(file, sha256, published, null, schedule, Plausibility.Check(schedule), null, fetchError));
                        break;

                    // A link that does not say what it is («Подгруппы по кандидатскому») and is not a schedule: fine.
                    case Layout.Unknown when file.Kind == ScheduleKind.Unknown:
                        break;

                    // A link that promises a schedule, but the file is not one we know: most likely the layout changed.
                    default:
                        throw new InvalidDataException(
                            $"Unexpected layout: the link says {file.Kind}, but the file is neither a class schedule nor a session schedule.");
                }
            }
            catch (Exception ex)
            {
                // One broken file must not stop the others: anything a parser throws is this file's error.
                // Keep the file in the report too, so a broken one is visible there and not only in the log.
                var error = ex is InvalidDataException or IOException or ExcelReaderException
                    ? ex.Message
                    : $"{ex.GetType().Name}: {ex.Message}"; // Unexpected: most likely a parser bug, worth the type.
                parsed.Add(new ParsedFile(file, sha256, published, null, null, [], error, fetchError));
            }

            if (Stopwatch.GetElapsedTime(fileStarted) is var took && took > SlowParse)
                slow.Add(new SlowFile(file, took));

            progress.Advance();
        }

        _errors.AddRange(parsed.Where(p => p.Error is not null).Select(p => $"{p.File.Url}: {p.Error}"));

        // Parsed but implausible data is an error too: most likely the layout changed in a way the parser did not notice.
        _errors.AddRange(parsed.SelectMany(p => p.Problems.Select(problem => $"{p.File.Url}: implausible data: {problem}")));

        return (parsed, slow);
    }

    /// <summary>A schedule file, where its content is on disk and when that version appeared on the site.</summary>
    /// <param name="FetchError">Why this run could not download it, when the archived version stands in.</param>
    private sealed record LocalFile(ScheduleFile File, string Path, DateTimeOffset Published, string? FetchError = null);
}
