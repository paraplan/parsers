using System.Text;
using Spectre.Console;
using Spectre.Console.Rendering;
using static Paraplan.Parsers.Terminal.Theme;

namespace Paraplan.Parsers.Terminal;

/// <summary>One parser's run, as a command that runs several parsers saw it.</summary>
/// <param name="Exit">The run's exit code.</param>
/// <param name="Result">What the run produced; null when it did not finish.</param>
public sealed record ParserOutcome(Brand Brand, int Exit, TimeSpan Elapsed, RunResult? Result)
{
    public bool Ok => Exit == 0;
}

/// <summary>The end of <c>paraplan all</c>: what each parser produced, and what they add up to.</summary>
/// <remarks>
/// <code>
/// ╭─✓ 2 parsers done in 941 ms──────────────────────────────────────────────────────────────╮
/// │ ✓ VSU    284 groups · 2274 group days · 925 session entries                      523 ms │
/// │ ✓ VSTU   98 groups · 9430 group days · 29598 classes                             418 ms │
/// │                                                                                         │
/// │ Σ Total  382 groups · 11704 group days · 36569 classes · 0 errors · 83 warnings  941 ms │
/// │ ████████████████████████████████████████████████████████████████████████                │
/// │ ■ VSU 523 ms                       ■ VSTU 418 ms                                        │
/// ╰─────────────────────────────────────────────────────────────────────────────────────────╯
/// </code>
/// </remarks>
public static class RunsOverview
{
    private const string TotalName = "Total";

    /// <summary>Shows the overview on the process's own console.</summary>
    public static void Show(IReadOnlyList<ParserOutcome> runs, OutputMode mode) =>
        Write(runs, mode, RunView.CreateConsole(mode, Console.Out),
            mode == OutputMode.GitHubActions ? GitHubActions.FromEnvironment() : null);

    internal static void Write(IReadOnlyList<ParserOutcome> runs, OutputMode mode, IAnsiConsole console, GitHubActions? github)
    {
        if (runs.Count == 0)
            return;

        var overview = new Overview(runs);
        console.WriteLine();

        if (mode == OutputMode.Plain)
        {
            WritePlain(overview, console);
            return;
        }

        console.Write(Card(overview, console));
        github?.AppendSummary(JobSummary(overview));
    }

    /// <summary>
    /// <code>
    ///  ✓ VSU    284 groups · 2274 group days · 925 session entries · 523 ms
    ///  ✓ VSTU   98 groups · 9430 group days · 29598 classes · 418 ms
    ///  Σ Total  382 groups · 11704 group days · 36569 classes · 0 errors · 83 warnings · 941 ms
    /// </code>
    /// </summary>
    private static void WritePlain(Overview overview, IAnsiConsole console)
    {
        foreach (var run in overview.Runs)
            console.WriteLine($" {Mark(run)} {run.Brand.Name.PadRight(overview.NameWidth)} {Note(run)} {Dot} {Elapsed(run.Elapsed)}");
        console.WriteLine($" {Total} {TotalName.PadRight(overview.NameWidth)} {overview.Total} {Dot} {Elapsed(overview.Elapsed)}");
    }

    private static Panel Card(Overview overview, IAnsiConsole console)
    {
        var grid = new Grid()
            .AddColumn(new GridColumn().NoWrap())
            .AddColumn()
            .AddColumn(new GridColumn().RightAligned().NoWrap());

        foreach (var run in overview.Runs)
        {
            grid.AddRow(
                new Markup($"{Paint(Mark(run), run.Ok ? Success : Error)} {Paint(run.Brand.Name, run.Brand.Color)}"),
                new Markup(Markup.Escape(Note(run))),
                new Markup(Paint(Elapsed(run.Elapsed), Muted)));
        }

        grid.AddEmptyRow();
        grid.AddRow(
            new Markup($"[bold]{Markup.Escape($"{Total} {TotalName}")}[/]"),
            new Markup($"[bold]{Markup.Escape(overview.Total)}[/]"),
            new Markup(Paint(Elapsed(overview.Elapsed), Muted)));

        var rows = new List<IRenderable> { grid };

        // Where the time went, by parser, so a slow one stands out.
        var timed = overview.Runs.Where(r => r.Elapsed > TimeSpan.Zero).ToList();
        if (timed.Count > 1)
        {
            var chart = new BreakdownChart()
                .Width(RunView.ChartWidthFor(console, [grid]))
                .UseValueFormatter(seconds => Elapsed(TimeSpan.FromSeconds(seconds)));
            foreach (var run in timed)
                chart.AddItem(run.Brand.Name, run.Elapsed.TotalSeconds, run.Brand.Color);
            rows.Add(chart);
        }

        var color = overview.Ok ? Success : Error;
        return new Panel(new Rows(rows))
            .Header($" {Paint(overview.Title, color)} ")
            .Border(BoxBorder.Rounded)
            .BorderColor(color)
            .Padding(1, 0, 1, 0);
    }

    /// <summary>The overview on the run's page in GitHub Actions, under each parser's own summary.</summary>
    private static string JobSummary(Overview overview)
    {
        var md = new StringBuilder();
        md.AppendLine($"### {overview.Title}");
        md.AppendLine();
        md.AppendLine("| | Parser | Result | Time |");
        md.AppendLine("|---|---|---|---:|");
        foreach (var run in overview.Runs)
            md.AppendLine($"| {Mark(run)} | {RunView.Cell(run.Brand.Name)} | {RunView.Cell(Note(run))} | {Elapsed(run.Elapsed)} |");
        md.AppendLine($"| {Total} | **{TotalName}** | **{RunView.Cell(overview.Total)}** | {Elapsed(overview.Elapsed)} |");
        md.AppendLine();
        return md.ToString();
    }

    private static string Mark(ParserOutcome run) => run.Ok ? Done : Failed;

    /// <summary>«98 groups · 9430 group days · 29598 classes», with errors or the exit code when the run failed.</summary>
    private static string Note(ParserOutcome run)
    {
        var parts = new List<string> { run.Result?.Summary ?? "did not finish" };
        var errors = run.Result?.Errors.Count ?? 0;
        if (errors > 0)
            parts.Add(Count(errors, "error"));
        else if (!run.Ok)
            parts.Add($"exit code {run.Exit}");

        return string.Join($" {Dot} ", parts);
    }

    /// <summary>The runs and what they add up to.</summary>
    private sealed class Overview(IReadOnlyList<ParserOutcome> runs)
    {
        public IReadOnlyList<ParserOutcome> Runs => runs;

        public bool Ok => runs.All(r => r.Ok);

        public TimeSpan Elapsed { get; } = runs.Aggregate(TimeSpan.Zero, (sum, r) => sum + r.Elapsed);

        public int NameWidth { get; } = Math.Max(runs.Max(r => r.Brand.Name.Length), TotalName.Length) + 1;

        /// <summary>«2 parsers done in 927 ms» or «1 of 2 parsers failed · 1.3 s».</summary>
        public string Title => Ok
            ? $"{Done} {Count(runs.Count, "parser")} done in {Theme.Elapsed(Elapsed)}"
            : $"{Failed} {runs.Count(r => !r.Ok)} of {Count(runs.Count, "parser")} failed {Dot} {Theme.Elapsed(Elapsed)}";

        /// <summary>«382 groups · 11704 group days · 36569 classes · 0 errors · 83 warnings».</summary>
        public string Total
        {
            get
            {
                var totals = runs.Select(r => r.Result?.Totals).OfType<RunTotals>().Aggregate(RunTotals.Zero, (sum, t) => sum + t);
                var errors = runs.Sum(r => r.Result?.Errors.Count ?? 0);
                return $"{Count(totals.Groups, "group")} {Dot} {Count(totals.GroupDays, "group day")} {Dot} " +
                       $"{Count(totals.Classes, "class", "classes")} {Dot} " +
                       $"{Count(errors, "error")} {Dot} {Count(totals.Warnings, "warning")}";
            }
        }
    }
}
