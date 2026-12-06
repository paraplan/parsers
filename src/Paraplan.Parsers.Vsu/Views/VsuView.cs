using Paraplan.Parsers.Terminal;
using Paraplan.Parsers.Vsu.Discovery;
using Paraplan.Parsers.Vsu.Merging;
using Spectre.Console;
using static Paraplan.Parsers.Terminal.Theme;

namespace Paraplan.Parsers.Vsu.Views;

/// <summary>
/// What a VSU run shows: <see cref="Pipeline"/> says what happened, this turns it into stages and their details.
/// How they look in a terminal, in GitHub Actions or in a plain log is up to <see cref="RunView"/>.
/// </summary>
internal sealed class VsuView(RunView run)
{
    /// <summary>At a terminal longer lists are cut: the JSON output and the logs have everything.</summary>
    private const int ListLimit = 12;

    private const int DecisionLimit = 6;

    public void Start(bool offline, DirectoryInfo data) =>
        run.Start(offline ? ["Archive", "Parse", "Merge"] : ["Discovery", "Fetch", "Parse", "Merge"], data.FullName);

    /// <inheritdoc cref="RunView.StageAsync{T}"/>
    public Task<T> StageAsync<T>(string name, Func<IStageProgress, Task<T>> work, int? total = null, string unit = "items") =>
        run.StageAsync(name, work, total, unit);

    public void Retry(string message) => run.Retry(message);

    public void Discovered(CrawlResult crawl)
    {
        run.Done(
            $"{crawl.Faculties.Count} schedule pages {Dot} {crawl.Files.Count} files",
            crawl.Errors.Count > 0 ? StageStatus.Failed : StageStatus.Ok);

        foreach (var error in crawl.Errors)
            run.Line($"{Paint(Failed, Error)} {run.Link(error.Page.ToString(), error.Page.AbsoluteUri)} {Paint(error.Message, Muted)}");
    }

    public void Fetched(IReadOnlyList<Faculty> pages, IReadOnlyList<FetchedFile> files)
    {
        var outcomes = files.GroupBy(f => f.Outcome).OrderBy(g => g.Key).Select(g => $"{g.Count()} {g.Key.ToString().ToLowerInvariant()}");
        var status = files.Any(f => f.Outcome == FetchOutcome.Failed) ? StageStatus.Failed
            : files.Any(f => f.Outcome == FetchOutcome.Kept) ? StageStatus.Warning
            : StageStatus.Ok;
        run.Done($"{files.Count} files: {string.Join($" {Dot} ", outcomes)}", status);

        var table = new Table().Border(TableBorder.Simple).BorderColor(Muted)
            .AddColumn("Page")
            .AddColumn(new TableColumn("Files").RightAligned())
            .AddColumn(new TableColumn("New").RightAligned())
            .AddColumn(new TableColumn("Changed").RightAligned())
            .AddColumn(new TableColumn("Unchanged").RightAligned())
            .AddColumn(new TableColumn("Kept").RightAligned())
            .AddColumn(new TableColumn("Failed").RightAligned());

        foreach (var page in pages)
        {
            var own = files.Where(f => f.File.Faculty == page).ToList();
            string Cell(FetchOutcome outcome, Color color) =>
                own.Count(f => f.Outcome == outcome) is var n and > 0 ? Paint(n.ToString(), color) : Paint(Dot, Muted);

            table.AddRow(
                Markup.Escape(page.Name),
                own.Count.ToString(),
                Cell(FetchOutcome.New, Success),
                Cell(FetchOutcome.Changed, VsuBrand.Brand.Color),
                Cell(FetchOutcome.Unchanged, Color.Default),
                Cell(FetchOutcome.Kept, Caution),
                Cell(FetchOutcome.Failed, Error));
        }

        run.Write(table);

        // What is worth a look: anything but «nothing changed».
        var notable = files.Where(f => f.Outcome != FetchOutcome.Unchanged).ToList();
        run.List(notable, f => $"{Marker(f.Outcome)} {Markup.Escape(f.File.Faculty.Name)} › {run.Link(f.File.Title, f.File.Url.AbsoluteUri)}", ListLimit);

        foreach (var (file, _, took) in files.Where(f => f.Elapsed > SlowDownload))
            run.Line($"{Paint(Slow, Caution)} {Markup.Escape(file.Title)} {Paint($"downloaded in {Elapsed(took)}", Muted)}");

        run.Blank();
    }

    public void ReadArchive(int files) =>
        run.Step("Archive", $"{files} files from the last run", files > 0 ? StageStatus.Ok : StageStatus.Failed);

    public void Parsed(IReadOnlyList<ParsedFile> files, IReadOnlyList<SlowFile> slow)
    {
        var failed = files.Count(f => f.Error is not null);
        var implausible = files.Count(f => f.Problems.Count > 0);
        run.Done(Summary(files), failed + implausible > 0 ? StageStatus.Failed : StageStatus.Ok);

        if (failed > 0)
            run.Line($"{Paint(Failed, Error)} {failed} files could not be parsed {Paint("(listed at the end)", Muted)}");
        if (implausible > 0)
            run.Line($"{Paint(Failed, Error)} {implausible} files parsed into implausible data {Paint("(listed at the end)", Muted)}");

        foreach (var (file, took) in slow)
            run.Line($"{Paint(Slow, Caution)} {Markup.Escape(file.Title)} {Paint($"parsed in {Elapsed(took)}", Muted)}");
    }

    public void Merged(MergedSchedule merged, DateOnly? from)
    {
        var ambiguous = merged.Decisions.Where(d => d.IsAmbiguous).ToList();
        run.Done($"{Summary(merged)} {Dot} {Range(from)}", ambiguous.Count > 0 ? StageStatus.Warning : StageStatus.Ok);

        foreach (var (group, decisions) in Grouped(merged.Decisions))
        {
            var (symbol, title, color) = Describe(group);
            run.Line($"{Paint($"{symbol} {title}", color)} {Paint($"({decisions.Count})", Muted)}");

            // Every ambiguous decision is shown: each one is a question for a person.
            var limit = group == DecisionGroup.Ambiguous ? decisions.Count : DecisionLimit;
            run.List(decisions, d => $"  {Paint(d.Text, Muted)}", limit);
        }

        foreach (var decision in ambiguous)
            run.Annotate(AnnotationLevel.Warning, decision.Text, "Ambiguous merge");
    }

    public void Finished(IReadOnlyList<string> errors, MergedSchedule merged, FileInfo? output, TimeSpan elapsed) =>
        run.Finish(new RunResult(
            errors,
            Summary(merged),
            elapsed,
            output,
            new RunTotals(
                merged.Groups.Count,
                merged.Days.Count,
                // The session is kept apart from the classes; an entry that repeats a class is already dropped by the merge.
                Classes: merged.Days.Sum(d => d.Lessons.Count) + merged.Sessions.Count,
                Warnings: merged.Decisions.Count(d => d.IsAmbiguous))));

    /// <summary>Single downloads slower than this are pointed out: usually trouble on the site.</summary>
    private static readonly TimeSpan SlowDownload = TimeSpan.FromSeconds(2);

    /// <summary>«48 class schedules · 6392 lessons · 43 session schedules · 620 entries».</summary>
    private static string Summary(IReadOnlyList<ParsedFile> files)
    {
        var timetables = files.Where(f => f.Timetable is not null).ToList();
        var sessions = files.Where(f => f.Assessments is not null).ToList();
        return $"{timetables.Count} class schedules {Dot} {timetables.Sum(f => f.Timetable!.Lessons.Count)} lessons {Dot} " +
               $"{sessions.Count} session schedules {Dot} {sessions.Sum(f => f.Assessments!.Assessments.Count)} entries";
    }

    /// <summary>«279 groups · 2388 group days · 6046 classes · 620 session entries».</summary>
    private static string Summary(MergedSchedule merged) =>
        $"{merged.Groups.Count} groups {Dot} {merged.Days.Count} group days {Dot} " +
        $"{merged.Days.Sum(d => d.Lessons.Count)} classes {Dot} {merged.Sessions.Count} session entries";

    private static string Range(DateOnly? from) => from is { } start ? $"from {start:yyyy-MM-dd}" : "past included";

    private static string Marker(FetchOutcome outcome) => outcome switch
    {
        FetchOutcome.New => Paint("+ new    ", Success),
        FetchOutcome.Changed => Paint("~ changed", VsuBrand.Brand.Color),
        FetchOutcome.Kept => Paint($"{Kept} kept   ", Caution),
        FetchOutcome.Failed => Paint($"{Failed} failed ", Error),
        _ => Paint("= same   ", Muted),
    };

    /// <summary>
    /// Decisions grouped by what they are, the ones a person must look at first.
    /// Identical files and counters go last: they are bookkeeping, nothing was really chosen.
    /// </summary>
    private static IEnumerable<(DecisionGroup Group, IReadOnlyList<Decision> Decisions)> Grouped(IEnumerable<Decision> decisions) =>
        decisions
            .GroupBy(GroupOf)
            .OrderBy(g => g.Key)
            .Select(g => (g.Key, (IReadOnlyList<Decision>)g.ToList()));

    private static DecisionGroup GroupOf(Decision decision) => decision switch
    {
        { IsAmbiguous: true } => DecisionGroup.Ambiguous,
        ArchivedVersion => DecisionGroup.Archived,
        Clash => DecisionGroup.Clashes,
        Rescheduled => DecisionGroup.Rescheduled,
        ForeignStudents => DecisionGroup.Foreign,
        SubgroupNamedGroup => DecisionGroup.Renamed,
        DayChoice { Reason: DayChoiceReason.Identical } => DecisionGroup.Identical,
        DayChoice => DecisionGroup.Chosen,
        _ => DecisionGroup.Counts,
    };

    private static (string Symbol, string Title, Color Color) Describe(DecisionGroup group) => group switch
    {
        DecisionGroup.Ambiguous => (Warning, "Ambiguous: the rules could not choose, a person should look", Caution),
        DecisionGroup.Archived => (Kept, "Archived versions used for files that failed to download", Caution),
        DecisionGroup.Clashes => ("⚡", "Session entries clashing with classes", Color.Default),
        DecisionGroup.Rescheduled => (Theme.Retry, "Moved by newer session schedules", VsuBrand.Brand.Color),
        DecisionGroup.Foreign => ("◐", "Foreign students given groups of their own", Color.Default),
        DecisionGroup.Renamed => ("↪", "Groups named like their subgroups, given the group's name", Color.Default),
        DecisionGroup.Chosen => (Theme.Stage, "Days taken from one file over another", Color.Default),
        DecisionGroup.Identical => ("=", "Identical files", Muted),
        _ => (Dot, "Bookkeeping", Muted),
    };
}

/// <summary>What became of one file in the fetch stage.</summary>
internal sealed record FetchedFile(ScheduleFile File, FetchOutcome Outcome, TimeSpan Elapsed);

internal enum FetchOutcome
{
    New,
    Changed,
    /// <summary>The server said 304, or the same content came again.</summary>
    Unchanged,
    /// <summary>The download failed; the version from an earlier run stands in.</summary>
    Kept,
    /// <summary>The download failed and there is no earlier version.</summary>
    Failed,
}

/// <summary>A file that took noticeably long to parse.</summary>
internal sealed record SlowFile(ScheduleFile File, TimeSpan Elapsed);

/// <summary>Kinds of decisions as a person reads them, most urgent first.</summary>
internal enum DecisionGroup
{
    Ambiguous,
    Archived,
    Clashes,
    Rescheduled,
    Foreign,
    Renamed,
    Chosen,
    Identical,
    Counts,
}
