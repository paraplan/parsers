using System.Text;
using Spectre.Console;
using Spectre.Console.Rendering;
using static Paraplan.Parsers.Terminal.Theme;

namespace Paraplan.Parsers.Terminal;

public enum StageStatus
{
    Ok,
    /// <summary>Done, but something needs a look: a file kept from an earlier run, an ambiguous choice.</summary>
    Warning,
    Failed,
}

/// <param name="Errors">Everything that went wrong, «where: what», in the order it happened. Any of them fails the run.</param>
/// <param name="Summary">What the run produced: «279 groups · 2388 group days · 620 session entries».</param>
/// <param name="Output">The file the parsed data was written to, if any.</param>
/// <param name="Totals">What the run produced in numbers every parser has; null when it produced nothing.</param>
public sealed record RunResult(
    IReadOnlyList<string> Errors, string Summary, TimeSpan Elapsed, FileInfo? Output = null, RunTotals? Totals = null);

/// <summary>What a run produced, in the numbers every parser has, so the runs of several parsers add up.</summary>
/// <param name="Classes">
/// Everything on the groups' schedules, the session included: credit tests, exams, consultations and defenses count
/// whether a parser keeps them among the classes or apart. The same event is counted once.
/// </param>
/// <param name="Warnings">Things a person should look at that do not fail the run: odd data, ambiguous choices.</param>
public sealed record RunTotals(int Groups, int GroupDays, int Classes, int Warnings)
{
    public static RunTotals Zero { get; } = new(0, 0, 0, 0);

    public static RunTotals operator +(RunTotals a, RunTotals b) =>
        new(a.Groups + b.Groups, a.GroupDays + b.GroupDays, a.Classes + b.Classes, a.Warnings + b.Warnings);
}

/// <summary>
/// Shows a run of a parser, the same way for every parser. A parser says what happens: a stage starts, moves on,
/// ends; this decides how it looks in each <see cref="OutputMode"/>.
/// </summary>
/// <remarks>
/// <para>
/// A run is a plan of stages («Discovery», «Fetch», «Parse», «Merge»). At a terminal the running stage shows
/// a spinner, a progress bar, its speed and the time left, with the stages still to come below; when it ends,
/// one line with its result stays, followed by whatever details the parser adds.
/// </para>
/// <para>
/// Errors are written once, at the end, as «ERROR where: what» lines on stderr everywhere but at a terminal:
/// the Source check collects them into its issue by that prefix.
/// </para>
/// </remarks>
public sealed class RunView
{
    private const int NameWidth = 10;
    private const int BarWidth = 24;
    private const int ItemWidth = 72;
    private const int ChartWidth = 72;
    private const int LogWidth = 1000;

    private static readonly TimeSpan LiveRefresh = TimeSpan.FromMilliseconds(100);

    /// <summary>How often a log gets a progress line while a long stage runs.</summary>
    private static readonly TimeSpan ProgressEvery = TimeSpan.FromSeconds(10);

    /// <summary>Runs at least this long notify the terminal, in case the person has switched to another window.</summary>
    private static readonly TimeSpan NotifyAfter = TimeSpan.FromSeconds(10);

    private readonly Brand _brand;
    private readonly IAnsiConsole _console;
    private readonly TextWriter _errors;
    private readonly GitHubActions? _github;
    private readonly TimeProvider _time;

    private readonly Lock _lock = new();
    private readonly List<Stage> _stages = [];
    private readonly List<string> _retries = [];
    private readonly List<string> _warnings = [];
    private IReadOnlyList<string> _plan = [];
    private string? _running;
    private int _runningRetries;
    private bool _groupOpen;

    internal RunView(Brand brand, OutputMode mode, IAnsiConsole console, TextWriter errors, GitHubActions? github, TimeProvider time)
    {
        _brand = brand;
        Mode = mode;
        _console = console;
        _errors = errors;
        _github = github;
        _time = time;
    }

    public OutputMode Mode { get; }

    public bool IsLive => Mode == OutputMode.Live;

    /// <summary>A view on the process's own console, stdout and stderr.</summary>
    public static RunView Create(Brand brand, OutputMode mode) =>
        new(brand, mode, CreateConsole(mode, Console.Out), Console.Error,
            mode == OutputMode.GitHubActions ? GitHubActions.FromEnvironment() : null, TimeProvider.System);

    /// <summary>
    /// A console with exactly the abilities of <paramref name="mode"/>, not the ones Spectre guesses:
    /// the terminal's 16 colors only, and in logs no cursor movement and a fixed width.
    /// </summary>
    internal static IAnsiConsole CreateConsole(OutputMode mode, TextWriter output)
    {
        var colors = mode == OutputMode.Live || (mode == OutputMode.GitHubActions && !OutputModes.NoColor);
        var console = AnsiConsole.Create(new AnsiConsoleSettings
        {
            Ansi = colors ? AnsiSupport.Yes : AnsiSupport.No,
            ColorSystem = colors ? ColorSystemSupport.Standard : ColorSystemSupport.NoColors,
            Interactive = mode == OutputMode.Live ? InteractionSupport.Yes : InteractionSupport.No,
            Out = new AnsiConsoleOutput(output),
            // Spectre's CI enrichers would override the abilities above: on GitHub Actions it turns ANSI on
            // even in a plain log.
            Enrichment = new ProfileEnrichment { UseDefaultEnrichers = false },
        });

        // A log has no width of its own, and a line in it is better whole than wrapped: it is searched, not read
        // at a fixed width. Blocks that would stretch to the width (the time chart) set their own.
        if (mode != OutputMode.Live)
            console.Profile.Width = LogWidth;

        return console;
    }

    /// <summary>Shows the parser's logo and remembers the plan of the run.</summary>
    /// <param name="plan">Stage names in order, as <see cref="StageAsync{T}"/> and <see cref="Step"/> get them.</param>
    /// <param name="note">A line under the title, such as where the data is.</param>
    public void Start(IReadOnlyList<string> plan, string? note = null)
    {
        _plan = plan;
        var title = $"Paraplan {Dot} {_brand.Title} schedule parser {Dot} v{_brand.Version}";

        if (Mode == OutputMode.Plain)
        {
            _console.WriteLine(title);
            if (note is not null)
                _console.WriteLine(note);
            _console.WriteLine();
            return;
        }

        // Away from the command that started the run.
        _console.WriteLine();
        if (LogoFor(_brand.Logo, _console.Profile.Width) is { } logo)
            _console.Write(new Text(logo + Environment.NewLine, new Style(_brand.Color)));
        _console.MarkupLine(Paint(title, Muted));
        if (note is not null)
            _console.MarkupLine(Paint(note, Muted));
        _console.WriteLine();
    }

    /// <summary>
    /// The logo as wide as the console allows: whole; its first word alone, «VSCE» without «PARSER», where the whole
    /// one would wrap into a mess; or none, where even that would. The title line under it names the parser anyway.
    /// </summary>
    internal static string? LogoFor(string logo, int width)
    {
        var lines = logo.TrimEnd().Split('\n').Select(l => l.TrimEnd('\r', ' ')).ToArray();
        if (lines.Max(l => l.Length) <= width)
            return string.Join(Environment.NewLine, lines);

        // The first word ends where every line has a run of spaces after some letters: the gap between the words.
        const int gap = 3;
        var widest = lines.Max(l => l.Length);
        for (var column = 1; column + gap <= widest; column++)
        {
            if (lines.All(l => Blank(l, column, gap)) && lines.Any(l => l[..Math.Min(column, l.Length)].Trim().Length > 0))
            {
                var word = lines.Select(l => l[..Math.Min(column, l.Length)].TrimEnd()).ToArray();
                return word.Max(l => l.Length) <= width ? string.Join(Environment.NewLine, word) : null;
            }
        }

        return null;

        static bool Blank(string line, int from, int length) =>
            Enumerable.Range(from, length).All(i => i >= line.Length || line[i] == ' ');
    }

    /// <summary>Runs one stage of the plan, showing its progress while it goes.</summary>
    /// <remarks>
    /// The work runs on the thread pool, so a stage that never awaits still lets the progress move.
    /// Call <see cref="Done"/> when it returns, then add its details.
    /// </remarks>
    /// <param name="total">How many items the stage has; null when it learns that later, or never.</param>
    /// <param name="unit">What it counts: «files», «groups».</param>
    public async Task<T> StageAsync<T>(string name, Func<IStageProgress, Task<T>> work, int? total = null, string unit = "items")
    {
        CloseGroup();
        if (Mode == OutputMode.GitHubActions)
        {
            Raw(GitHubActions.Group(name));
            _groupOpen = true;
        }
        else if (Mode == OutputMode.Plain)
        {
            _console.WriteLine($"{Theme.Stage} {name}");
        }

        var progress = new StageProgress(name, total, unit, _time);
        var stage = new Stage(name);
        lock (_lock)
        {
            _running = name;
            _runningRetries = 0;
        }

        try
        {
            var running = Task.Run(() => work(progress));
            if (IsLive)
                await ShowLiveAsync(progress, running);
            else
                await ShowInLogAsync(progress, running);

            return await running;
        }
        catch
        {
            stage.Status = StageStatus.Failed;
            throw;
        }
        finally
        {
            stage.Elapsed = progress.Elapsed;
            lock (_lock)
            {
                _running = null;
                _stages.Add(stage);
            }
        }
    }

    /// <summary>Ends the stage that just ran with one line: its result and how long it took.</summary>
    /// <param name="summary">«96 files: 3 new · 93 unchanged».</param>
    public void Done(string summary, StageStatus status = StageStatus.Ok)
    {
        var stage = _stages[^1];
        stage.Summary = summary;
        stage.Status = status;
        WriteStage(stage);
        WriteRetries();
    }

    /// <summary>A stage that takes no time worth showing, such as reading the archive: just its line.</summary>
    public void Step(string name, string summary, StageStatus status = StageStatus.Ok)
    {
        CloseGroup();
        var stage = new Stage(name) { Summary = summary, Status = status };
        _stages.Add(stage);
        WriteStage(stage);
    }

    /// <summary>A request failed for a moment and is being retried.</summary>
    public void Retry(string message)
    {
        lock (_lock)
        {
            _runningRetries++;

            // Lines printed under a live progress get mixed up with it: they wait for the stage's line.
            if (IsLive && _running is not null)
            {
                _retries.Add(message);
                return;
            }
        }

        WriteRetry(message);
    }

    /// <summary>A line of details under the stage that just ran, as Spectre markup.</summary>
    public void Line(string markup) => _console.MarkupLine($"   {markup}");

    /// <summary>A table or another block of details under the stage that just ran.</summary>
    public void Write(IRenderable details) => _console.Write(new Padder(details, new Padding(3, 0, 0, 0)));

    /// <summary>
    /// Lines of details, one per item. At a terminal only the first <paramref name="liveLimit"/> are shown, in a log
    /// the first <paramref name="logLimit"/> or all of them; then a count of the rest of <paramref name="items"/>.
    /// </summary>
    /// <param name="logLimit">
    /// How many a log shows; null for all. For lists that repeat a lot: the JSON output has everything.
    /// </param>
    public void List<T>(IReadOnlyList<T> items, Func<T, string> markup, int liveLimit, int? logLimit = null)
    {
        var shown = Math.Min(items.Count, IsLive ? liveLimit : logLimit ?? items.Count);
        foreach (var item in items.Take(shown))
            Line(markup(item));

        if (items.Count > shown)
        {
            // A log is cut only where it is asked to be, and then even the log does not have everything.
            var where = IsLive ? "" : ", see the JSON output";
            Line(Paint($"… and {items.Count - shown} more{where}", Muted));
        }
    }

    public void Blank() => _console.WriteLine();

    /// <summary>Markup for <paramref name="text"/> that opens <paramref name="url"/> where the terminal can; plain text elsewhere.</summary>
    public string Link(string text, string url) =>
        IsLive ? $"[link={Markup.Escape(url)}]{Markup.Escape(text)}[/]" : Markup.Escape(text);

    /// <summary>
    /// Points something out on the run's page in GitHub Actions, and lists warnings in its summary.
    /// Elsewhere it does nothing: the parser shows the same thing in its details.
    /// </summary>
    public void Annotate(AnnotationLevel level, string text, string? title = null)
    {
        if (Mode != OutputMode.GitHubActions)
            return;

        Raw(GitHubActions.Annotation(level, text, title));
        if (level != AnnotationLevel.Error)
            _warnings.Add(title is null ? text : $"{title}: {text}");
    }

    /// <summary>Ends the run: its errors, a summary of what it produced and where the time went.</summary>
    public void Finish(RunResult result)
    {
        RunRecording.Record(_brand, result);
        CloseGroup();
        WriteRetries();
        _console.WriteLine();

        if (IsLive)
        {
            WriteErrors(result.Errors);
            _console.Write(Card(result));
            Notify(result);
            return;
        }

        foreach (var error in result.Errors)
        {
            _errors.WriteLine($"ERROR {error}");
            if (Mode == OutputMode.GitHubActions)
                Raw(GitHubActions.Annotation(AnnotationLevel.Error, error));
        }

        if (Mode == OutputMode.GitHubActions)
        {
            _console.Write(Card(result));
            _github?.AppendSummary(JobSummary(result));
        }
        else
        {
            WritePlainSummary(result);
        }
    }

    /// <summary>The time chart's colors for the stages after the first, which has the brand's.</summary>
    private static readonly Color[] StageColors = [Color.Green, Color.Olive, Color.Fuchsia, Color.Teal];

    /// <summary>A standard terminal color and its bright twin: side by side in a chart they read as one.</summary>
    private static readonly (Color Standard, Color Bright)[] Twins =
    [
        (Color.Maroon, Color.Red), (Color.Green, Color.Lime), (Color.Olive, Color.Yellow),
        (Color.Navy, Color.Blue), (Color.Purple, Color.Fuchsia), (Color.Teal, Color.Aqua),
    ];

    private static bool SameHue(Color a, Color b) =>
        a == b || Twins.Any(t => (t.Standard == a && t.Bright == b) || (t.Standard == b && t.Bright == a));

    /// <summary>The run was stopped (Ctrl+C) before it ended.</summary>
    /// <param name="note">What was kept: «manifest saved».</param>
    public void Interrupted(string note)
    {
        CloseGroup();
        WriteRetries();
        _console.WriteLine();
        _console.MarkupLine($" {Paint($"{Theme.Warning} Interrupted", Caution)} {Paint($"{Dot} {note}", Muted)}");
    }

    private Task ShowLiveAsync(StageProgress progress, Task running) =>
        _console.Live(Render(progress))
            .AutoClear(true)
            .Overflow(VerticalOverflow.Ellipsis)
            .StartAsync(async context =>
            {
                while (!running.IsCompleted)
                {
                    context.UpdateTarget(Render(progress));
                    await Task.WhenAny(running, Task.Delay(LiveRefresh));
                }
            });

    /// <summary>Nothing is redrawn in a log: a long stage gets a progress line now and then, so it is seen to move.</summary>
    private async Task ShowInLogAsync(StageProgress progress, Task running)
    {
        while (!running.IsCompleted)
        {
            await Task.WhenAny(running, Task.Delay(ProgressEvery, _time));
            if (!running.IsCompleted && progress.Done > 0)
                Line(Paint(progress.Counts(), Muted));
        }
    }

    /// <summary>
    /// <code>
    ///  ⠹ Fetch      ━━━━━━━━━━━━━━━━━━━━━━━━ 61/96 files · 4.8 files/s · ≈ 7 s left 12.7 s ↻ 2
    ///    Педагогический › Расписание 1 курс
    ///  ○ Parse
    ///  ○ Merge
    /// </code>
    /// </summary>
    private IRenderable Render(StageProgress progress)
    {
        var spinner = Spinner.Known.Dots;
        var frame = spinner.Frames[(int)(progress.Elapsed / spinner.Interval) % spinner.Frames.Count];

        int retries;
        lock (_lock)
            retries = _runningRetries;

        var line = new StringBuilder($" {Paint(frame, _brand.Color)} [bold]{Markup.Escape(progress.Name.PadRight(NameWidth))}[/] ");
        if (progress.Total is { } total)
            line.Append(Bar(progress.Done, total)).Append(' ');
        line.Append(Markup.Escape(progress.Counts())).Append(' ').Append(Paint(Elapsed(progress.Elapsed), Muted));
        if (retries > 0)
            line.Append(' ').Append(Paint($"{Theme.Retry} {retries}", Caution));

        var rows = new List<IRenderable> { new Markup(line.ToString()) };
        if (progress.Item is { } item)
            rows.Add(new Markup($"   {Paint(Shorten(item, ItemWidth), Muted)}"));
        foreach (var next in PendingStages(progress.Name))
            rows.Add(new Markup($" {Paint($"{Theme.Pending} {next}", Muted)}"));

        return new Rows(rows);
    }

    private string Bar(int done, int total)
    {
        var filled = total <= 0 ? BarWidth : (int)Math.Round(BarWidth * Math.Min(done, total) / (double)total);
        var bar = new StringBuilder();
        if (filled > 0)
            bar.Append($"[{_brand.Color.ToMarkup()}]{new string('━', filled)}[/]");
        if (filled < BarWidth)
            bar.Append($"[{Muted.ToMarkup()}]{new string('━', BarWidth - filled)}[/]");
        return bar.ToString();
    }

    /// <summary>Stages of the plan that have not run yet.</summary>
    private IEnumerable<string> PendingStages(string running)
    {
        var started = _stages.Select(s => s.Name).Append(running).ToHashSet();
        return _plan.Where(name => !started.Contains(name));
    }

    private void WriteStage(Stage stage)
    {
        var (symbol, color) = Mark(stage.Status);
        var elapsed = stage.Elapsed > TimeSpan.Zero ? " " + Paint(Elapsed(stage.Elapsed), Muted) : "";
        _console.MarkupLine(
            $" {Paint(symbol, color)} [bold]{Markup.Escape(stage.Name.PadRight(NameWidth))}[/] {Markup.Escape(stage.Summary)}{elapsed}");
    }

    private void WriteRetries()
    {
        string[] retries;
        lock (_lock)
        {
            retries = [.. _retries];
            _retries.Clear();
        }

        foreach (var retry in retries)
            WriteRetry(retry);
    }

    private void WriteRetry(string message) =>
        Line($"{Paint(Theme.Retry, Caution)} {Paint(message, Muted)}");

    /// <summary>
    /// «https://…/file.xlsx: message» as the file name a person recognizes, a link to the file,
    /// and the message under it.
    /// </summary>
    private void WriteErrors(IReadOnlyList<string> errors)
    {
        if (errors.Count == 0)
            return;

        _console.MarkupLine($" {Paint($"{Failed} {Count(errors.Count, "error")}", Error)}");
        foreach (var error in errors)
        {
            var (where, url, what) = Split(error);
            Line($"{Paint(Bullet, Error)} {(url is null ? Markup.Escape(where) : Link(where, url))}");
            if (what is not null)
                Line($"  {Paint(what, Muted)}");
        }

        _console.WriteLine();
    }

    private static (string Where, string? Url, string? What) Split(string error)
    {
        // The URL has «https:» in it, so the first colon followed by a space ends it.
        var at = error.IndexOf(": ", StringComparison.Ordinal);
        if (at < 0)
            return (error, null, null);

        var where = error[..at];
        var what = error[(at + 2)..];
        if (!Uri.TryCreate(where, UriKind.Absolute, out var url))
            return (where, null, what);

        var name = Uri.UnescapeDataString(Path.GetFileName(url.AbsolutePath));
        return (name.Length > 0 ? name : url.ToString(), url.AbsoluteUri, what);
    }

    /// <summary>
    /// <code>
    /// ╭─ ✓ Done in 14.3 s ─────────────────────────────────────────╮
    /// │ 279 groups · 2388 group days · 620 session entries         │
    /// │ ████████████████████████▌▌▌▌▌▌▌▌▌▌▌▌▌▌▌▌▌▌▌▌▌▌▌██████████   │
    /// │ ■ Fetch 8.1 s  ■ Parse 4.2 s  ■ Merge 0.3 s                │
    /// │ → /…/parsed.json                                           │
    /// ╰────────────────────────────────────────────────────────────╯
    /// </code>
    /// </summary>
    private Panel Card(RunResult result)
    {
        var ok = result.Errors.Count == 0;
        var title = ok
            ? $"{Theme.Done} Done in {Elapsed(result.Elapsed)}"
            : $"{Failed} {Count(result.Errors.Count, "error")} {Dot} {Elapsed(result.Elapsed)}";

        var summary = new Markup(Markup.Escape(result.Summary));
        var written = result.Output is { } output
            ? new Markup($"{Paint(Arrow, _brand.Color)} {Link(output.FullName, new Uri(output.FullName).AbsoluteUri)}")
            : null;

        var rows = new List<IRenderable> { summary };

        // Where the time went, so a slow stage stands out.
        var timed = _stages.Where(s => s.Elapsed > TimeSpan.Zero).ToList();
        if (timed.Count > 1)
        {
            Color[] colors = [_brand.Color, .. StageColors.Where(c => !SameHue(c, _brand.Color))];
            var chart = new BreakdownChart()
                .Width(ChartWidthFor(_console, written is null ? [summary] : [summary, written]))
                .UseValueFormatter(seconds => Elapsed(TimeSpan.FromSeconds(seconds)));
            for (var i = 0; i < timed.Count; i++)
                chart.AddItem(timed[i].Name, timed[i].Elapsed.TotalSeconds, colors[i % colors.Length]);
            rows.Add(chart);
        }

        if (written is not null)
            rows.Add(written);

        var color = ok ? Success : Error;
        return new Panel(new Rows(rows))
            .Header($" {Paint(title, color)} ")
            .Border(BoxBorder.Rounded)
            .BorderColor(color)
            .Padding(1, 0, 1, 0);
    }

    /// <summary>
    /// How wide a time chart in a card is: as wide as the card's other <paramref name="content"/>, so it spans the card,
    /// but no narrower than <see cref="ChartWidth"/> and no wider than the console leaves room for.
    /// </summary>
    internal static int ChartWidthFor(IAnsiConsole console, IReadOnlyList<IRenderable> content)
    {
        var room = console.Profile.Width - 6;
        var options = RenderOptions.Create(console);
        var widest = content.Max(item => item.Measure(options, room).Max);
        return Math.Min(Math.Max(widest, ChartWidth), room);
    }

    private void WritePlainSummary(RunResult result)
    {
        var timed = _stages.Where(s => s.Elapsed > TimeSpan.Zero).Select(s => $"{s.Name} {Elapsed(s.Elapsed)}").ToList();
        _console.WriteLine(result.Summary);
        if (timed.Count > 0)
            _console.WriteLine($"Time: {string.Join($" {Dot} ", timed)}");
        if (result.Output is { } output)
            _console.WriteLine($"Parsed data written to {output.FullName}.");
        _console.WriteLine($"{Count(result.Errors.Count, "error")} {Dot} total {Elapsed(result.Elapsed)}.");
    }

    /// <summary>The run on its page in GitHub Actions: the result, a table of stages, errors and warnings.</summary>
    private string JobSummary(RunResult result)
    {
        var ok = result.Errors.Count == 0;
        var md = new StringBuilder();
        md.AppendLine($"### {(ok ? Theme.Done : Failed)} {_brand.Name} {Dot} {_brand.Title}");
        md.AppendLine();
        md.AppendLine($"{Cell(result.Summary)} {Dot} {Elapsed(result.Elapsed)}");
        md.AppendLine();
        md.AppendLine("| | Stage | Result | Time |");
        md.AppendLine("|---|---|---|---:|");
        foreach (var stage in _stages)
        {
            var time = stage.Elapsed > TimeSpan.Zero ? Elapsed(stage.Elapsed) : "";
            md.AppendLine($"| {Mark(stage.Status).Symbol} | {Cell(stage.Name)} | {Cell(stage.Summary)} | {time} |");
        }

        if (result.Errors.Count > 0)
        {
            md.AppendLine();
            md.AppendLine($"#### Errors ({result.Errors.Count})");
            md.AppendLine();
            md.AppendLine("```text");
            foreach (var error in result.Errors)
                md.AppendLine(error);
            md.AppendLine("```");
        }

        if (_warnings.Count > 0)
        {
            md.AppendLine();
            md.AppendLine($"<details><summary>Warnings ({_warnings.Count})</summary>");
            md.AppendLine();
            foreach (var warning in _warnings)
                md.AppendLine($"- {Cell(warning)}");
            md.AppendLine();
            md.AppendLine("</details>");
        }

        md.AppendLine();
        return md.ToString();
    }

    /// <summary>Text safe in a Markdown table cell or list item.</summary>
    internal static string Cell(string text) => text.Replace("|", "\\|").Replace("\r", " ").Replace("\n", " ");

    /// <summary>iTerm2 shows a notification for OSC 9, so a long run can be left in another window.</summary>
    private void Notify(RunResult result)
    {
        if (result.Elapsed < NotifyAfter || Environment.GetEnvironmentVariable("TERM_PROGRAM") != "iTerm.app")
            return;

        var text = result.Errors.Count == 0
            ? $"{_brand.Name}: done in {Elapsed(result.Elapsed)}"
            : $"{_brand.Name}: {Count(result.Errors.Count, "error")}";
        _console.Profile.Out.Writer.Write($"\u001b]9;{text}\u0007");
    }

    private void CloseGroup()
    {
        if (!_groupOpen)
            return;

        Raw(GitHubActions.EndGroup);
        _groupOpen = false;
    }

    /// <summary>A line exactly as given, past Spectre: workflow commands must start the line and carry no markup.</summary>
    private void Raw(string line) => _console.Profile.Out.Writer.WriteLine(line);

    private static (string Symbol, Color Color) Mark(StageStatus status) => status switch
    {
        StageStatus.Warning => (Theme.Warning, Caution),
        StageStatus.Failed => (Failed, Error),
        _ => (Theme.Done, Success),
    };

    private sealed class Stage(string name)
    {
        public string Name { get; } = name;
        public TimeSpan Elapsed { get; set; }
        public string Summary { get; set; } = "";
        public StageStatus Status { get; set; }
    }
}
