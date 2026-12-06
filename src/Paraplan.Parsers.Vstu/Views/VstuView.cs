using Paraplan.Parsers.Terminal;
using Paraplan.Parsers.Vstu.Api;
using Paraplan.Parsers.Vstu.Fetching;
using Paraplan.Parsers.Vstu.Parsing;
using Spectre.Console;
using static Paraplan.Parsers.Terminal.Theme;

namespace Paraplan.Parsers.Vstu.Views;

/// <summary>
/// What a VSTU run shows: <see cref="Pipeline"/> says what happened, this turns it into stages and their details.
/// How they look in a terminal, in GitHub Actions or in a plain log is up to <see cref="RunView"/>.
/// </summary>
internal sealed class VstuView(RunView run)
{
    /// <summary>At a terminal longer lists are cut: the JSON output and the logs have everything.</summary>
    private const int ListLimit = 12;

    /// <summary>Warnings repeat week after week: even a log shows this many, the JSON has them all.</summary>
    private const int WarningLimit = 30;

    public void Start(bool offline, DirectoryInfo data) =>
        run.Start(offline ? ["Archive", "Parse"] : ["Lists", "Groups", "Parse"], data.FullName);

    /// <inheritdoc cref="RunView.StageAsync{T}"/>
    public Task<T> StageAsync<T>(string name, Func<IStageProgress, Task<T>> work, int? total = null, string unit = "items") =>
        run.StageAsync(name, work, total, unit);

    public void Retry(string message) => run.Retry(message);

    /// <summary>The week and the group lists are in.</summary>
    public void Listed(IReadOnlyDictionary<GroupList, int> lists, IReadOnlyList<Fetched> fetched, IReadOnlyList<FetchFailure> failures)
    {
        var counts = lists.Select(l => $"{l.Key} {l.Value}");
        run.Done(
            $"{Count(lists.Values.Sum(), "group")}: {string.Join($" {Dot} ", counts)}",
            failures.Count > 0 ? StageStatus.Failed : StageStatus.Ok);
        Details(fetched, failures);
    }

    /// <summary>Every group's schedule and session are in.</summary>
    public void Fetched(IReadOnlyList<Fetched> fetched, IReadOnlyList<FetchFailure> failures)
    {
        var outcomes = fetched.GroupBy(f => f.Status).OrderBy(g => g.Key)
            .Select(g => $"{g.Count()} {g.Key.ToString().ToLowerInvariant()}")
            .Concat(failures.Count > 0 ? [$"{failures.Count} failed"] : []);
        run.Done(
            $"{Count(fetched.Count + failures.Count, "response")}: {string.Join($" {Dot} ", outcomes)}",
            failures.Count > 0 ? StageStatus.Failed : StageStatus.Ok);
        Details(fetched, failures);
    }

    public void ReadArchive(int responses) =>
        run.Step("Archive", $"{Count(responses, "response")} from the last run", responses > 0 ? StageStatus.Ok : StageStatus.Failed);

    public void Parsed(ParsedSchedule parsed, DateOnly? from)
    {
        var status = parsed.Problems.Count > 0 ? StageStatus.Failed
            : parsed.Warnings.Count > 0 ? StageStatus.Warning
            : StageStatus.Ok;
        var range = from is { } start ? $"from {start:yyyy-MM-dd}" : "past included";
        run.Done($"{Summary(parsed)} {Dot} {range}", status);

        if (parsed.Week is { } week)
            run.Line(Paint($"Week {week.Number} of {WeekCycle.Length} on {week.Date:yyyy-MM-dd}", Muted));

        if (parsed.Problems.Count > 0)
            run.Line($"{Paint(Failed, Error)} {Count(parsed.Problems.Count, "problem")} in the data {Paint("(listed at the end)", Muted)}");

        if (parsed.Warnings.Count == 0)
            return;

        run.Line($"{Paint($"{Warning} Warnings", Caution)} {Paint($"({parsed.Warnings.Count})", Muted)}");
        run.List(parsed.Warnings, w => $"  {Paint(w, Muted)}", ListLimit, WarningLimit);

        // The run's page shows the first 10 of a step; the job summary lists them all.
        foreach (var warning in parsed.Warnings.Take(WarningLimit))
            run.Annotate(AnnotationLevel.Warning, warning, "Odd data");
    }

    public void Finished(IReadOnlyList<string> errors, ParsedSchedule? parsed, FileInfo? output, TimeSpan elapsed) =>
        run.Finish(new RunResult(
            errors,
            parsed is null ? "Nothing parsed" : Summary(parsed),
            elapsed,
            output,
            parsed is null ? null : new RunTotals(
                parsed.Groups.Count,
                parsed.Days.Count,
                // The session is among the classes already: the API gives exams in the same shape.
                Classes: parsed.Days.Sum(d => d.Lessons.Count),
                Warnings: parsed.Warnings.Count)));

    /// <summary>Requests that failed, then responses that are new or changed: the rest is as it was.</summary>
    private void Details(IReadOnlyList<Fetched> fetched, IReadOnlyList<FetchFailure> failures)
    {
        foreach (var (endpoint, message, archived) in failures)
        {
            var fallback = archived ? $"{Kept} the last run's response stands in" : "no earlier response";
            run.Line($"{Paint($"{Failed} {endpoint}", Error)} {Paint($"{message} {Dot} {fallback}", Muted)}");
        }

        var notable = fetched.Where(f => f.Status != FetchStatus.Unchanged).ToList();
        run.List(notable, f => $"{Marker(f.Status)} {run.Link(f.Endpoint, new Uri(Endpoints.Base, f.Endpoint).AbsoluteUri)}", ListLimit);
        run.Blank();
    }

    /// <summary>«812 groups · 11 040 group days · 9 316 classes».</summary>
    private static string Summary(ParsedSchedule parsed) =>
        $"{Count(parsed.Groups.Count, "group")} {Dot} {Count(parsed.Days.Count, "group day")} {Dot} " +
        $"{Count(parsed.Days.Sum(d => d.Lessons.Count), "class", "classes")}";

    private static string Marker(FetchStatus status) => status switch
    {
        FetchStatus.New => Paint("+ new    ", Success),
        FetchStatus.Changed => Paint("~ changed", VstuBrand.Brand.Color),
        _ => Paint("= same   ", Muted),
    };
}

/// <summary>A request that failed.</summary>
/// <param name="Archived">Whether the last run's response stands in for it.</param>
internal sealed record FetchFailure(string Endpoint, string Message, bool Archived);
