namespace Paraplan.Parsers.Vsu.Discovery;

/// <summary>Finds faculties on the site and collects links to their schedule files, and to the master's ones.</summary>
/// <remarks>
/// A file linked from several pages is kept once, under the first page that links it.
/// Pages are requested one at a time: there are only a few, and the university site should not be overloaded.
/// An error on one page does not stop the others; it ends up in <see cref="CrawlResult.Errors"/>.
/// </remarks>
public sealed class Crawler(HttpClient http)
{
    /// <param name="onStep">Called right after each page is loaded, to show progress while the crawl runs.</param>
    public async Task<CrawlResult> CrawlAsync(Action<CrawlStep>? onStep = null, CancellationToken cancellationToken = default)
    {
        var errors = new List<CrawlError>();

        var found = await LoadAsync(Site.ScheduleIndex, null, IndexPage.Parse, errors, onStep, cancellationToken) ?? [];
        List<Faculty> faculties = [.. found, Faculty.Masters];

        var files = new List<ScheduleFile>();
        var seen = new HashSet<Uri>();
        foreach (var faculty in faculties)
        {
            var links = await LoadAsync(
                faculty.SchedulePage, faculty, html => FacultyPage.Parse(faculty, html), errors, onStep, cancellationToken);
            files.AddRange((links ?? []).Where(file => seen.Add(file.Url)));
        }

        return new CrawlResult(faculties, files, errors);
    }

    /// <summary>Downloads and parses one page; on failure records the error and returns null.</summary>
    private async Task<IReadOnlyList<T>?> LoadAsync<T>(
        Uri page,
        Faculty? faculty,
        Func<string, IReadOnlyList<T>> parse,
        List<CrawlError> errors,
        Action<CrawlStep>? onStep,
        CancellationToken cancellationToken)
    {
        try
        {
            var found = parse(await http.GetStringAsync(page, cancellationToken));
            onStep?.Invoke(new CrawlStep(page, faculty, found.Count, Error: null));
            return found;
        }
        catch (Exception ex) when (ex is LayoutChangedException || Http.IsRequestFailure(ex, cancellationToken))
        {
            // The error goes with its page, so its message must not name the page again.
            var message = ex is LayoutChangedException layout ? layout.Reason : ex.Message;
            errors.Add(new CrawlError(page, message));
            onStep?.Invoke(new CrawlStep(page, faculty, Found: 0, message));
            return null;
        }
    }
}

/// <param name="Faculties">Faculties from the faculty list, then <see cref="Faculty.Masters"/>.</param>
public sealed record CrawlResult(
    IReadOnlyList<Faculty> Faculties,
    IReadOnlyList<ScheduleFile> Files,
    IReadOnlyList<CrawlError> Errors);

public sealed record CrawlError(Uri Page, string Message);

/// <summary>One page of the crawl, loaded or failed.</summary>
/// <param name="Faculty">The faculty whose page it is; null for the faculty list.</param>
/// <param name="Found">Faculties found on the list, or schedule files found on a faculty page.</param>
/// <param name="Error">Why the page failed; null on success.</param>
public sealed record CrawlStep(Uri Page, Faculty? Faculty, int Found, string? Error);
