using System.CommandLine;
using Paraplan.Parsers.Common;

namespace Paraplan.Parsers.Terminal;

/// <summary>What a parser's run gets from its command line.</summary>
/// <param name="View">Shows the run; set up for the output mode already.</param>
/// <param name="Data">Where the archive and the manifest live.</param>
/// <param name="Offline">Parse what the last run downloaded, without going online.</param>
/// <param name="From">The first day of the output; null keeps the past.</param>
/// <param name="Output">Where to write the parsed data as JSON, if anywhere.</param>
/// <param name="Command">The whole command line, for options of the parser's own.</param>
public sealed record ParserRun(RunView View, DirectoryInfo Data, bool Offline, DateOnly? From, FileInfo? Output, ParseResult Command);

/// <summary>
/// The switches every parser has. <c>paraplan all</c> has them too and passes them on to each parser,
/// so they are defined here once.
/// </summary>
public sealed class RunSwitches
{
    /// <param name="offline">What <c>--offline</c> does, in the parser's terms.</param>
    public RunSwitches(string offline)
    {
        Offline = new Option<bool>("--offline") { Description = offline };
    }

    public Option<bool> Offline { get; }

    public Option<bool> IncludePast { get; } = new("--include-past")
    {
        Description = "Keep the past. By default the output starts yesterday, so today is never cut off.",
    };

    public Option<bool> Plain { get; } = new("--plain")
    {
        Description = "Plain text: no colors, no progress redrawn. The default when the output is not a terminal or NO_COLOR is set.",
    };

    public IReadOnlyList<Option<bool>> All => [Offline, IncludePast, Plain];

    /// <summary>The switches given on <paramref name="command"/>, as they are typed: «--offline».</summary>
    public string[] Given(ParseResult command) => [.. All.Where(command.GetValue).Select(o => o.Name)];
}

/// <summary>A parser's command: the options every parser has, and how its run starts and stops.</summary>
public static class ParserCommand
{
    /// <summary>The exit code of a run stopped by Ctrl+C, as shells report it.</summary>
    public const int Interrupted = 130;

    /// <param name="brand">The parser: its slug names the command and its folder under <c>raw/</c>.</param>
    /// <param name="description">What the command does, for <c>--help</c>.</param>
    /// <param name="sources">What the parser downloads, in its terms: «downloaded files», «fetched responses».</param>
    /// <param name="run">The run itself; its result is the exit code.</param>
    /// <param name="options">Options of the parser's own, read from <see cref="ParserRun.Command"/>.</param>
    public static Command Create(
        Brand brand,
        string description,
        string sources,
        Func<ParserRun, CancellationToken, Task<int>> run,
        params Option[] options)
    {
        var data = new Option<DirectoryInfo>("--data", "-d")
        {
            Description = $"Directory with {sources} and the manifest.",
            // Every parser in the repository keeps its downloads in a folder of its own under raw/.
            DefaultValueFactory = _ => new DirectoryInfo(Path.Combine(ParserInfo.RepositoryRoot(), "raw", brand.Slug)),
        };

        var switches = new RunSwitches($"Parse the {sources} of the last run, without going online.");

        var output = new Option<FileInfo?>("--output", "-o")
        {
            Description = "Write the parsed data to this JSON file.",
        };

        var command = new Command(brand.Slug, description) { data, switches.Offline, switches.IncludePast, output };
        foreach (var option in options)
            command.Options.Add(option);
        command.Options.Add(switches.Plain);

        command.SetAction(async (result, cancellationToken) =>
        {
            var view = RunView.Create(brand, OutputModes.Detect(result.GetValue(switches.Plain)));
            var settings = new ParserRun(
                view,
                result.GetValue(data)!,
                result.GetValue(switches.Offline),
                OutputPeriod.Start(result.GetValue(switches.IncludePast)),
                result.GetValue(output),
                result);

            try
            {
                return await run(settings, cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                // The parser saves its manifest on the way out, so what was downloaded is not fetched again.
                view.Interrupted($"{sources} and the manifest are kept");
                return Interrupted;
            }
        });

        return command;
    }
}
