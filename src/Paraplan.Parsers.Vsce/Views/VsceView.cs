using Paraplan.Parsers.Terminal;
using Paraplan.Parsers.Vsce.Fetching;
using Paraplan.Parsers.Vsce.Parsing;
using Spectre.Console;
using static Paraplan.Parsers.Terminal.Theme;

namespace Paraplan.Parsers.Vsce.Views;

/// <summary>
/// What a VSCE run shows: <see cref="Pipeline"/> says what happened, this turns it into stages and their details.
/// How they look in a terminal, in GitHub Actions or in a plain log is up to <see cref="RunView"/>.
/// </summary>
/// <remarks>Requests carry the API key, so their URLs are never shown: days are named by their date.</remarks>
internal sealed class VsceView(RunView run)
{
    /// <summary>At a terminal longer lists are cut: the JSON output and the logs have everything.</summary>
    private const int ListLimit = 12;

    /// <summary>Warnings can repeat day after day: even a log shows this many, the JSON has them all.</summary>
    private const int WarningLimit = 30;

    public void Start(bool offline, DirectoryInfo data) =>
        run.Start(offline ? ["Archive", "Parse"] : ["Days", "Parse"], data.FullName);

    /// <inheritdoc cref="RunView.StageAsync{T}"/>
    public Task<T> StageAsync<T>(string name, Func<IStageProgress, Task<T>> work, int? total = null, string unit = "items") =>
        run.StageAsync(name, work, total, unit);

    public void Retry(string message) => run.Retry(message);

    public void NoApiKey() => run.Step("Days", "no API key", StageStatus.Failed);

    public void ReadArchive(int responses) =>
        run.Step("Archive", $"{Count(responses, "day")} from the last run", responses > 0 ? StageStatus.Ok : StageStatus.Failed);

    /// <summary>Every day asked for is in, or the fetching stopped at a refusal.</summary>
    /// <param name="skipped">Days not asked for after a refusal that holds for every request.</param>
    public void Fetched(DateOnly first, DateOnly last, IReadOnlyList<Fetched> fetched, IReadOnlyList<FetchFailure> failures, int skipped)
    {
        var outcomes = new List<string>
        {
            $"{fetched.Count(f => f.Published)} with a schedule",
            $"{fetched.Count(f => !f.Published)} without",
        };
        if (failures.Count > 0)
            outcomes.Add($"{failures.Count} failed");
        if (skipped > 0)
            outcomes.Add($"{skipped} not asked for");

        run.Done(
            $"{Count(fetched.Count + failures.Count + skipped, "day")} {first:yyyy-MM-dd}–{last:yyyy-MM-dd}: {string.Join($" {Dot} ", outcomes)}",
            failures.Count > 0 ? StageStatus.Failed : StageStatus.Ok);

        foreach (var (day, message, archived) in failures)
        {
            var fallback = archived ? $"{Kept} the last run's response stands in" : "no earlier response";
            run.Line($"{Paint($"{Failed} {day}", Error)} {Paint($"{message} {Dot} {fallback}", Muted)}");
        }

        var notable = fetched.Where(f => f.Status != FetchStatus.Unchanged).ToList();
        run.List(notable, f => $"{Marker(f.Status)} {f.Date:yyyy-MM-dd ddd}{(f.Published ? "" : Paint(" no schedule", Muted))}", ListLimit);
        run.Blank();
    }

    public void Parsed(ParsedSchedule parsed, DateOnly? from)
    {
        var status = parsed.Problems.Count > 0 ? StageStatus.Failed
            : parsed.Warnings.Count > 0 ? StageStatus.Warning
            : StageStatus.Ok;
        var range = from is { } start ? $"from {start:yyyy-MM-dd}" : "past included";
        run.Done($"{Summary(parsed)} {Dot} {range}", status);

        // «2026-12-07 Mon ССО, ПТО»: which departments each day has, since they are published apart.
        run.List(
            parsed.Published,
            d => Paint($"{d.Date:yyyy-MM-dd ddd} {string.Join(", ", d.Areas)}{(d.Bells is { } bells ? $" {Dot} bells «{bells}»" : "")}", Muted),
            ListLimit);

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
                Classes: parsed.Days.Sum(d => d.Lessons.Count),
                Warnings: parsed.Warnings.Count)));

    /// <summary>«39 groups · 195 group days · 1 234 classes».</summary>
    private static string Summary(ParsedSchedule parsed) =>
        $"{Count(parsed.Groups.Count, "group")} {Dot} {Count(parsed.Days.Count, "group day")} {Dot} " +
        $"{Count(parsed.Days.Sum(d => d.Lessons.Count), "class", "classes")}";

    private static string Marker(FetchStatus status) => status switch
    {
        FetchStatus.New => Paint("+ new    ", Success),
        // Bold rather than the brand's bright green, which «+ new» in standard green would look like.
        FetchStatus.Changed => "[bold]~ changed[/]",
        _ => Paint("= same   ", Muted),
    };
}

/// <summary>A request that failed.</summary>
/// <param name="Archived">Whether the last run's response stands in for it.</param>
internal sealed record FetchFailure(string Day, string Message, bool Archived);
