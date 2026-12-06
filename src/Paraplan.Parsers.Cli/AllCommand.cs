using System.CommandLine;
using System.Diagnostics;
using Paraplan.Parsers.Terminal;

namespace Paraplan.Parsers.Cli;

/// <summary><c>paraplan all</c>: every parser in turn, then what each produced and what they add up to.</summary>
internal static class AllCommand
{
    public static Command Create()
    {
        // Only the switches every parser has, so they can be passed on to each.
        var switches = new RunSwitches("Parse what the last runs downloaded, without going online.");

        var command = new Command("all", "Runs every parser, one after another, and adds up their results.");
        foreach (var option in switches.All)
            command.Options.Add(option);

        command.SetAction(async (result, cancellationToken) =>
        {
            var flags = switches.Given(result);

            // Each parser's view records its result here as the run ends.
            using var recording = RunRecording.Start();
            var runs = new List<ParserOutcome>();
            foreach (var parser in Parsers.All)
            {
                var started = Stopwatch.GetTimestamp();
                var exit = await parser.Command.Parse(flags).InvokeAsync(cancellationToken: cancellationToken);
                runs.Add(new ParserOutcome(parser.Brand, exit, Stopwatch.GetElapsedTime(started), recording.ResultOf(parser.Brand)));

                // Ctrl+C stops the whole run, not just the parser it caught.
                if (exit == ParserCommand.Interrupted)
                    return exit;
            }

            RunsOverview.Show(runs, OutputModes.Detect(result.GetValue(switches.Plain)));
            return runs.Max(r => r.Exit);
        });

        return command;
    }
}
