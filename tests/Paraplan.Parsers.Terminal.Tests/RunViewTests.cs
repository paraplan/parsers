using System.Text.RegularExpressions;
using Spectre.Console;

namespace Paraplan.Parsers.Terminal.Tests;

/// <summary>One made-up run, as each kind of log shows it. The terminal's live view is checked by hand.</summary>
public sealed partial class RunViewTests : IDisposable
{
    private static readonly Brand Brand = new("test", "TEST", "Test University", "[ TEST ]", Color.Blue, "1.2.3");

    private readonly ManualTime _time = new();
    private readonly StringWriter _out = new();
    private readonly StringWriter _errors = new();
    private readonly TempDirectory _dir = new();

    [Fact]
    public async Task Plain_log()
    {
        await Run(OutputMode.Plain, github: null);

        await Verify(new { Out = _out.ToString(), Errors = _errors.ToString() }).UseDirectory("Snapshots");
    }

    [Fact]
    public async Task GitHub_Actions_log_and_job_summary()
    {
        var summary = Path.Combine(_dir, "summary.md");
        await Run(OutputMode.GitHubActions, new GitHubActions(summary));

        var log = _out.ToString();
        await Verify(new { Out = Ansi().Replace(log, ""), Errors = _errors.ToString(), Summary = File.ReadAllText(summary) }).UseDirectory("Snapshots");
    }

    [Fact]
    public async Task GitHub_Actions_log_uses_the_terminal_palette_only()
    {
        Assert.SkipWhen(OutputModes.NoColor, "NO_COLOR is set");
        await Run(OutputMode.GitHubActions, github: null);

        // Codes of the 16 palette colors, bold and reset: never 256-color or RGB codes, which ignore the theme.
        var codes = Ansi().Matches(_out.ToString()).Select(m => m.Groups[1].Value).ToHashSet();
        Assert.NotEmpty(codes);
        Assert.All(codes, code => Assert.Matches(@"^(0|1|3[0-7]|9[0-7])(;(1|3[0-7]|9[0-7]))*$", code));
    }

    private async Task Run(OutputMode mode, GitHubActions? github)
    {
        var view = new RunView(Brand, mode, RunView.CreateConsole(mode, _out), _errors, github, _time);
        view.Start(["Fetch", "Parse"], "/data");

        await view.StageAsync("Fetch", progress =>
        {
            foreach (var file in new[] { "a.xlsx", "b.xlsx", "c.xlsx" })
            {
                progress.Show(file);
                _time.Advance(TimeSpan.FromSeconds(1.5));
                progress.Advance();
            }

            view.Retry("a.xlsx: 503, retrying in 1 s");
            return Task.FromResult(3);
        }, total: 3, unit: "files");
        view.Done("3 files: 1 new · 1 kept · 1 failed", StageStatus.Warning);
        view.List(["+ a.xlsx", "⟲ b.xlsx"], Markup.Escape, liveLimit: 1);
        view.Annotate(AnnotationLevel.Warning, "b.xlsx: kept from the last run", "Kept");

        await view.StageAsync("Parse", _ =>
        {
            _time.Advance(TimeSpan.FromMilliseconds(400));
            return Task.FromResult(0);
        });
        view.Done("2 class schedules · 40 lessons");

        view.Finish(new RunResult(
            ["https://example.org/files/c%20d.xlsx: 404 Not Found"],
            "12 groups · 40 group days",
            TimeSpan.FromSeconds(4.9),
            new FileInfo("/data/parsed.json")));
    }

    [Theory]
    [InlineData(OutputMode.Live, 12, "… and 67 more")]
    [InlineData(OutputMode.Plain, 30, "… and 49 more, see the JSON output")]
    public void Counts_the_rest_of_a_cut_list_from_all_its_items(OutputMode mode, int lines, string rest)
    {
        var view = new RunView(Brand, mode, RunView.CreateConsole(mode, _out), _errors, github: null, _time);
        var items = Enumerable.Range(1, 79).Select(i => $"item {i}").ToList();

        view.List(items, Markup.Escape, liveLimit: 12, logLimit: 30);

        var output = Ansi().Replace(_out.ToString(), "").Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(lines + 1, output.Length);
        Assert.Equal(rest, output[^1].Trim());
    }

    [Fact]
    public void A_log_lists_everything_unless_told_otherwise()
    {
        var view = new RunView(Brand, OutputMode.Plain, RunView.CreateConsole(OutputMode.Plain, _out), _errors, github: null, _time);

        view.List(Enumerable.Range(1, 20).Select(i => $"item {i}").ToList(), Markup.Escape, liveLimit: 12);

        Assert.Equal(20, _out.ToString().Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries).Length);
    }

    /// <summary>Select Graphic Rendition: colors and bold.</summary>
    [GeneratedRegex(@"\x1b\[([0-9;]*)m")]
    private static partial Regex Ansi();

    public void Dispose()
    {
        _out.Dispose();
        _errors.Dispose();
        _dir.Dispose();
    }

    // Two words in two lines, the way figlet writes a parser's name: a word, a gap of spaces, another word.
    private const string TwoWords = """
        ██╗  ██╗    ██████╗
        ███████║    ██╔═══╝
        """;

    [Fact]
    public void The_logo_is_whole_where_it_fits() =>
        Assert.Equal("██╗  ██╗    ██████╗" + Environment.NewLine + "███████║    ██╔═══╝", RunView.LogoFor(TwoWords, 19));

    [Fact]
    public void A_narrow_console_gets_the_first_word_of_the_logo() =>
        Assert.Equal("██╗  ██╗" + Environment.NewLine + "███████║", RunView.LogoFor(TwoWords, 18));

    [Fact]
    public void A_console_too_narrow_for_a_word_gets_no_logo() =>
        Assert.Null(RunView.LogoFor(TwoWords, 7));
}
