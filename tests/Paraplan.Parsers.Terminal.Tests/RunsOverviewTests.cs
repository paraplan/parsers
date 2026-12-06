using System.Text.RegularExpressions;
using Spectre.Console;

namespace Paraplan.Parsers.Terminal.Tests;

/// <summary>The end of <c>paraplan all</c>: one parser done, one failed, one stopped before it finished.</summary>
public sealed partial class RunsOverviewTests : IDisposable
{
    private static readonly Brand First = new("first", "FIRST", "First University", "[ FIRST ]", Color.Blue, "1.0.0");
    private static readonly Brand Second = new("second", "SECOND", "Second University", "[ SECOND ]", Color.Aqua, "1.0.0");
    private static readonly Brand Third = new("third", "THIRD", "Third University", "[ THIRD ]", Color.Fuchsia, "1.0.0");

    private static readonly IReadOnlyList<ParserOutcome> Runs =
    [
        new(First, 0, TimeSpan.FromSeconds(14.3), new RunResult(
            [], "284 groups · 2274 group days · 925 session entries", TimeSpan.FromSeconds(14.2), Totals: new RunTotals(284, 2274, 6976, 2))),
        new(Second, 1, TimeSpan.FromSeconds(73), new RunResult(
            ["group/338: HTTP 502", "group/exam/338: HTTP 502"], "98 groups · 9430 group days · 29598 classes", TimeSpan.FromSeconds(72.9),
            Totals: new RunTotals(98, 9430, 29598, 79))),
        new(Third, 1, TimeSpan.FromSeconds(0.4), Result: null),
    ];

    private readonly StringWriter _out = new();
    private readonly TempDirectory _dir = new();

    [Fact]
    public async Task Plain_log()
    {
        RunsOverview.Write(Runs, OutputMode.Plain, RunView.CreateConsole(OutputMode.Plain, _out), github: null);

        await Verify(_out.ToString()).UseDirectory("Snapshots");
    }

    [Fact]
    public async Task GitHub_Actions_log_and_job_summary()
    {
        var summary = Path.Combine(_dir, "summary.md");
        RunsOverview.Write(Runs, OutputMode.GitHubActions, RunView.CreateConsole(OutputMode.GitHubActions, _out), new GitHubActions(summary));

        await Verify(new { Out = Ansi().Replace(_out.ToString(), ""), Summary = File.ReadAllText(summary) }).UseDirectory("Snapshots");
    }

    [Fact]
    public void A_run_that_did_not_finish_adds_nothing()
    {
        RunsOverview.Write([Runs[2]], OutputMode.Plain, RunView.CreateConsole(OutputMode.Plain, _out), github: null);

        Assert.Contains("0 groups · 0 group days · 0 classes · 0 errors · 0 warnings", _out.ToString());
    }

    [GeneratedRegex(@"\x1b\[([0-9;]*)m")]
    private static partial Regex Ansi();

    public void Dispose()
    {
        _out.Dispose();
        _dir.Dispose();
    }
}
